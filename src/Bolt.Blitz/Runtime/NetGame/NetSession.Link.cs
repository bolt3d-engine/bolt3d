namespace Bolt.Blitz.NetGame;

internal sealed partial class NetSession
{
    /// <summary>
    /// Pending: waiting for the first frame (a hello, or a rejoin on a joiner's migration listener). Held: a rejoin waits
    /// for this machine to become host. Established: a member of the game. Finishing: an orderly last frame is on its way.
    /// </summary>
    private enum LinkState { Pending, Held, Established, Finishing }

    /// <summary>
    /// One connection with its reader and writer threads. The reader parses frames and hands them to the session; its end
    /// (end of stream, I/O error, protocol violation, or the session asking to stop) is reported to the session once. The
    /// writer drains the outgoing queue, pings after <see cref="NetGameOptions.PingAfter"/> of quiet, and closes the
    /// connection after <see cref="NetGameOptions.SilenceTimeout"/> without a frame, or a pending one that has no hello
    /// after <see cref="NetGameOptions.ConnectTimeout"/>; a held rejoin is answered "not host" when its time is up. After an
    /// orderly last frame it waits up to
    /// <see cref="NetGameOptions.StopFlush"/> for the other side to close before closing itself.
    /// </summary>
    private sealed class Link
    {
        private readonly NetSession _session;
        private readonly INetConnection _connection;
        private readonly OutgoingQueue _queue = new();
        private readonly long _opened;
        private long _lastHeard, _lastSent, _heldUntil;
        private int _closed;
        private volatile LinkState _state;
        private Timer? _closeTimer;

        public Link(NetSession session, INetConnection connection, LinkState state, bool toHost, string name)
        {
            _session = session;
            _connection = connection;
            _state = state;
            ToHost = toHost;
            _opened = _lastHeard = _lastSent = Environment.TickCount64;
            Reader = NetThreads.Create(name + " read", ReadLoop);
            Writer = NetThreads.Create(name + " write", WriteLoop);
        }

        /// <summary>True on a joiner's connection to its host; false on the host's connection to a joiner.</summary>
        public bool ToHost { get; }

        public Thread Reader { get; }

        public Thread Writer { get; }

        /// <summary>The machine at the other end; 0 while a joiner has not been welcomed.</summary>
        public int Machine { get; set; }

        /// <summary>The host processed this machine's leaving (under the session's gate).</summary>
        public bool Left { get; set; }

        /// <summary>The connection ended because the other side broke the protocol (set by the reader before it reports the end).</summary>
        public bool Violated { get; private set; }

        /// <summary>The rejoin this link holds while <see cref="State"/> is <see cref="LinkState.Held"/> (under the session's gate).</summary>
        public Rejoin? HeldRejoin { get; set; }

        /// <summary>The conversation's state. Becoming established counts as hearing from the other side: a rejoin may have
        /// been held for longer than the silence timeout.</summary>
        public LinkState State
        {
            get => _state;
            set
            {
                if (value == LinkState.Established) Volatile.Write(ref _lastHeard, Environment.TickCount64);
                _state = value;
            }
        }

        public System.Net.IPAddress RemoteAddress => _connection.RemoteAddress;

        public void Start()
        {
            NetThreads.Start(Reader);
            NetThreads.Start(Writer);
        }

        /// <summary>Bytes waiting in the outgoing queue.</summary>
        public long QueuedBytes => _queue.Bytes;

        /// <summary>Queues an encoded frame; false when the outgoing queue is full (the other side is not taking data).</summary>
        public bool Send(byte[] frame) => _queue.TryAdd(frame);

        /// <summary>Queues frames that waited for this connection elsewhere (bounded there), ahead of anything sent later.</summary>
        public void Adopt(byte[][] frames) => _queue.AddHeld(frames);

        /// <summary>Holds a rejoin for up to <paramref name="time"/>; then the session is asked to answer it.</summary>
        public void Hold(Rejoin rejoin, TimeSpan time)
        {
            HeldRejoin = rejoin;
            Volatile.Write(ref _heldUntil, Environment.TickCount64 + (long)time.TotalMilliseconds);
            _state = LinkState.Held;
        }

        /// <summary>Queues the frame that ends the conversation; nothing is sent after it.</summary>
        public void SendLast(byte[] frame)
        {
            _state = LinkState.Finishing;
            _queue.AddLast(frame);
        }

        /// <summary>
        /// Gives up on a connection whose queue is full: drops what waits, queues <paramref name="frame"/> as the last, and
        /// closes after <see cref="NetGameOptions.StopFlush"/> at the latest, since the writer may be stuck in a write the
        /// other side never reads.
        /// </summary>
        public void Abandon(byte[] frame)
        {
            _state = LinkState.Finishing;
            if (!_queue.ReplaceWithLast(frame)) return;
            _closeTimer = new Timer(_ => Close(), null, _session._options.StopFlush, Timeout.InfiniteTimeSpan);
            if (Volatile.Read(ref _closed) != 0) _closeTimer.Dispose();   // Close ran before the timer existed
        }

        /// <summary>Ends the connection at once; both threads then finish. Idempotent.</summary>
        public void Close()
        {
            if (Interlocked.Exchange(ref _closed, 1) != 0) return;
            _closeTimer?.Dispose();
            _queue.Close();
            _connection.Dispose();
        }

        private void ReadLoop()
        {
            try
            {
                while (FrameCodec.Read(_connection.Stream) is { } frame)
                {
                    Volatile.Write(ref _lastHeard, Environment.TickCount64);
                    if (!_session.OnFrame(this, frame)) break;
                }
            }
            catch (NetProtocolException)
            {
                Violated = true;
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
                // A broken connection: this connection is over.
            }
            finally
            {
                Close();
                _session.OnLinkEnded(this);
            }
        }

        private void WriteLoop()
        {
            var ping = (long)_session._options.PingAfter.TotalMilliseconds;
            var silence = (long)_session._options.SilenceTimeout.TotalMilliseconds;
            var helloBy = _opened + (long)_session._options.ConnectTimeout.TotalMilliseconds;
            try
            {
                while (true)
                {
                    var now = Environment.TickCount64;
                    var state = _state;
                    // A held rejoiner waits for its answer in silence, so only the holding time applies to it.
                    var due = state == LinkState.Held ? Volatile.Read(ref _heldUntil) - now : Volatile.Read(ref _lastHeard) + silence - now;
                    if (state == LinkState.Established) due = Math.Min(due, _lastSent + ping - now);
                    else if (state == LinkState.Pending) due = Math.Min(due, helloBy - now);
                    switch (_queue.Take(TimeSpan.FromMilliseconds(Math.Max(1, due)), out var frame, out var last))
                    {
                        case TakeResult.Closed:
                            return;
                        case TakeResult.Frame:
                            Write(frame!);
                            if (last)
                            {
                                Reader.Join(_session._options.StopFlush);
                                return;
                            }
                            break;
                        default:
                            now = Environment.TickCount64;
                            state = _state;
                            if (state == LinkState.Held)
                            {
                                if (now >= Volatile.Read(ref _heldUntil)) _session.OnHoldExpired(this);
                                break;
                            }
                            if (now - Volatile.Read(ref _lastHeard) >= silence) return;
                            if (state == LinkState.Pending && now >= helloBy) return;   // no first frame in time
                            if (state == LinkState.Established && now - _lastSent >= ping) Write(PingFrame);
                            break;
                    }
                }
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
                // The connection broke; the reader reports it.
            }
            finally
            {
                Close();
            }
        }

        private void Write(byte[] frame)
        {
            _connection.Stream.Write(frame);
            _connection.Stream.Flush();
            _lastSent = Environment.TickCount64;
        }
    }
}

/// <summary>Creates the net game's threads (background, named with <see cref="NetLimits.ThreadPrefix"/>) and keeps the
/// set of those running, so tests can check that none is left.</summary>
/// <remarks>A net thread never takes the process down: an exception nothing expected ends the thread (for a connection's
/// reader or writer, its <c>finally</c> closes the connection as a protocol violation would). Debug builds keep such
/// exceptions for the tests, so a bug is not swallowed silently.</remarks>
internal static class NetThreads
{
    private static readonly object Lock = new();
    private static readonly HashSet<Thread> Running = [];
    private static readonly List<Exception> Unexpected = [];

    /// <summary>A thread not yet started; <see cref="Start"/> starts it.</summary>
    public static Thread Create(string name, Action body)
    {
        Thread? thread = null;
        thread = new Thread(() =>
        {
            try
            {
                body();
            }
            catch (Exception e)
            {
                Record(e);
            }
            finally
            {
                lock (Lock) Running.Remove(thread!);
            }
        })
        {
            IsBackground = true,
            Name = NetLimits.ThreadPrefix + name,
        };
        return thread;
    }

    public static void Start(Thread thread)
    {
        lock (Lock) Running.Add(thread);
        thread.Start();
    }

    /// <summary>The exceptions that ended net threads unexpectedly since the last call (always empty in release builds).</summary>
    public static Exception[] TakeUnexpected()
    {
        lock (Lock)
        {
            Exception[] taken = [.. Unexpected];
            Unexpected.Clear();
            return taken;
        }
    }

    [System.Diagnostics.Conditional("DEBUG")]
    private static void Record(Exception e)
    {
        lock (Lock) Unexpected.Add(e);
    }

    /// <summary>Names of the net threads still running.</summary>
    public static string[] LiveNames()
    {
        lock (Lock) return [.. Running.Select(t => t.Name ?? "")];
    }
}
