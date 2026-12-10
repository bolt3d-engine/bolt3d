namespace Bolt.Blitz.NetGame;

internal sealed partial class NetSession
{
    /// <summary>
    /// Pending: waiting for the first frame (a hello, or a rejoin on a joiner's migration listener). Held: a rejoin waits
    /// for this machine to become host. Established: a member of the game. Finishing: an orderly last frame is on its way.
    /// </summary>
    private enum LinkState { Pending, Held, Established, Finishing }

    /// <summary>
    /// One connection with its reader and writer threads and a watchdog timer. The reader parses frames and hands them to
    /// the session; its end (end of stream, I/O error, protocol violation, or the session asking to stop) is reported to the
    /// session once. The writer drains the outgoing queue in chunks and pings after <see cref="NetGameOptions.PingAfter"/>
    /// of quiet; after an orderly last frame it waits for the other side to close.
    /// <para>The watchdog keeps every time bound, so none depends on the writer making progress (it may be stuck in a write
    /// the other side never reads). It closes the connection when nothing was heard for
    /// <see cref="NetGameOptions.SilenceTimeout"/> (not while a rejoin is held), when a pending one has no first frame after
    /// <see cref="NetGameOptions.ConnectTimeout"/>, when a write has made no progress for
    /// <see cref="NetGameOptions.SilenceTimeout"/>, and <see cref="NetGameOptions.StopFlush"/> after a last frame was
    /// queued. It also asks the session to answer a held rejoin whose time is up. Closing ends both threads.</para>
    /// </summary>
    private sealed class Link
    {
        private readonly NetSession _session;
        private readonly INetConnection _connection;
        private readonly OutgoingQueue _queue = new();
        private readonly long _opened;
        private long _lastHeard, _lastSent, _heldUntil;

        /// <summary>When the write on the way last made progress (0 when the writer is not writing).</summary>
        private long _writeProgress;

        /// <summary>When the connection closes at the latest because a last frame was queued (0: no last frame yet).</summary>
        private long _finishBy;

        private int _closed, _watching;
        private volatile LinkState _state;
        private Timer? _watchdog;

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
            var period = WatchPeriod(_session._options);
            // Both sides fence (Close's exchange of _closed, this exchange), so either Close sees the timer or this sees Close.
            var watchdog = new Timer(_ => Watch(), null, period, period);
            Interlocked.Exchange(ref _watchdog, watchdog);
            if (Volatile.Read(ref _closed) != 0) watchdog.Dispose();   // Close ran before the timer existed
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

        /// <summary>Queues the frame that ends the conversation; nothing is sent after it. The connection closes
        /// <see cref="NetGameOptions.StopFlush"/> later at the latest, whether or not the writer got the frame out.</summary>
        public void SendLast(byte[] frame)
        {
            _state = LinkState.Finishing;
            if (_queue.AddLast(frame)) FinishSoon();
        }

        /// <summary>
        /// Gives up on a connection whose queue is full: drops what waits, queues <paramref name="frame"/> as the last, and
        /// closes after <see cref="NetGameOptions.StopFlush"/> at the latest, since the writer may be stuck in a write the
        /// other side never reads.
        /// </summary>
        public void Abandon(byte[] frame)
        {
            _state = LinkState.Finishing;
            if (_queue.ReplaceWithLast(frame)) FinishSoon();
        }

        /// <summary>Ends the connection at once; both threads then finish. Idempotent.</summary>
        public void Close()
        {
            if (Interlocked.Exchange(ref _closed, 1) != 0) return;
            Volatile.Read(ref _watchdog)?.Dispose();
            _queue.Close();
            _connection.Dispose();
        }

        /// <summary>Sets the time by which the watchdog closes the connection after a last frame was queued.</summary>
        private void FinishSoon() =>
            Interlocked.CompareExchange(ref _finishBy, Environment.TickCount64 + (long)_session._options.StopFlush.TotalMilliseconds, 0);

        /// <summary>How often the watchdog looks: a fraction of the shortest bound it keeps, within fixed limits.</summary>
        private static TimeSpan WatchPeriod(NetGameOptions options)
        {
            var shortest = new[] { options.SilenceTimeout, options.ConnectTimeout, options.StopFlush, options.RejoinAnswerTimeout }.Min();
            var milliseconds = (long)shortest.TotalMilliseconds / NetLimits.WatchSteps;
            return TimeSpan.FromMilliseconds(Math.Clamp(milliseconds, NetLimits.WatchMinMilliseconds, NetLimits.WatchMaxMilliseconds));
        }

        /// <summary>
        /// The watchdog, on a timer thread: closes the connection when one of its bounds has passed, and asks the session to
        /// answer a held rejoin whose time is up. Takes no lock but the session's gate for that answer, so it never waits on
        /// the writer. An exception nobody expected closes the connection and is recorded, as on a net thread.
        /// </summary>
        private void Watch()
        {
            if (Interlocked.Exchange(ref _watching, 1) != 0) return;   // the previous look is still busy
            try
            {
                if (Volatile.Read(ref _closed) != 0) return;
                var options = _session._options;
                var silence = (long)options.SilenceTimeout.TotalMilliseconds;
                var now = Environment.TickCount64;
                var state = _state;
                var finishBy = Volatile.Read(ref _finishBy);
                var writing = Volatile.Read(ref _writeProgress);
                if ((finishBy != 0 && now >= finishBy)
                    || (writing != 0 && now - writing >= silence)
                    || (state == LinkState.Pending && now - _opened >= (long)options.ConnectTimeout.TotalMilliseconds)
                    || (state != LinkState.Held && now - Volatile.Read(ref _lastHeard) >= silence))
                {
                    Close();
                    return;
                }
                if (state == LinkState.Held && now >= Volatile.Read(ref _heldUntil)) _session.OnHoldExpired(this);
            }
            catch (Exception e)
            {
                NetThreads.Record(e);
                Close();
            }
            finally
            {
                Volatile.Write(ref _watching, 0);
            }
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

        /// <summary>Writes what the queue gives and pings an established connection that has sent nothing for a while. The
        /// watchdog keeps the time bounds; this thread only writes.</summary>
        private void WriteLoop()
        {
            var ping = (long)_session._options.PingAfter.TotalMilliseconds;
            try
            {
                while (true)
                {
                    var due = _state == LinkState.Established ? _lastSent + ping - Environment.TickCount64 : ping;
                    switch (_queue.Take(TimeSpan.FromMilliseconds(Math.Max(1, due)), out var frame, out var last))
                    {
                        case TakeResult.Closed:
                            return;
                        case TakeResult.Frame:
                            Write(frame!);
                            if (last)
                            {
                                // The other side closes once it has read the last frame; the watchdog bounds the wait.
                                Reader.Join(_session._options.StopFlush);
                                return;
                            }
                            break;
                        default:
                            if (_state == LinkState.Established && Environment.TickCount64 - _lastSent >= ping) Write(PingFrame);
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

        /// <summary>Writes a frame in chunks of <see cref="NetLimits.WriteChunkBytes"/>, noting the time before each, so the
        /// watchdog can tell a slow reader (each chunk goes out in time) from one that stopped reading.</summary>
        private void Write(byte[] frame)
        {
            try
            {
                for (var at = 0; at < frame.Length; at += NetLimits.WriteChunkBytes)
                {
                    Volatile.Write(ref _writeProgress, Environment.TickCount64);
                    _connection.Stream.Write(frame, at, Math.Min(NetLimits.WriteChunkBytes, frame.Length - at));
                }
                Volatile.Write(ref _writeProgress, Environment.TickCount64);
                _connection.Stream.Flush();
            }
            finally
            {
                Volatile.Write(ref _writeProgress, 0);
            }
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

    /// <summary>Keeps an exception that ended a net thread or a connection's watchdog unexpectedly (debug builds only).</summary>
    [System.Diagnostics.Conditional("DEBUG")]
    public static void Record(Exception e)
    {
        lock (Lock) Unexpected.Add(e);
    }

    /// <summary>Names of the net threads still running.</summary>
    public static string[] LiveNames()
    {
        lock (Lock) return [.. Running.Select(t => t.Name ?? "")];
    }
}
