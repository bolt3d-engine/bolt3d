namespace Bolt.Blitz.NetGame;

internal sealed partial class NetSession
{
    private enum LinkState { Pending, Established, Finishing }

    /// <summary>
    /// One connection with its reader and writer threads. The reader parses frames and hands them to the session; its end
    /// (end of stream, I/O error, protocol violation, or the session asking to stop) is reported to the session once. The
    /// writer drains the outgoing queue, pings after <see cref="NetGameOptions.PingAfter"/> of quiet, and closes the
    /// connection after <see cref="NetGameOptions.SilenceTimeout"/> without a frame. After an orderly last frame it waits
    /// up to <see cref="NetGameOptions.StopFlush"/> for the other side to close before closing itself.
    /// </summary>
    private sealed class Link
    {
        private readonly NetSession _session;
        private readonly INetConnection _connection;
        private readonly OutgoingQueue _queue = new();
        private long _lastHeard, _lastSent;
        private int _closed;
        private volatile LinkState _state;

        public Link(NetSession session, INetConnection connection, LinkState state, bool toHost, string name)
        {
            _session = session;
            _connection = connection;
            _state = state;
            ToHost = toHost;
            _lastHeard = _lastSent = Environment.TickCount64;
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

        public LinkState State
        {
            get => _state;
            set => _state = value;
        }

        public System.Net.IPAddress RemoteAddress => _connection.RemoteAddress;

        public void Start()
        {
            NetThreads.Start(Reader);
            NetThreads.Start(Writer);
        }

        public bool Send(byte[] frame) => _queue.TryAdd(frame);

        /// <summary>Queues the frame that ends the conversation; nothing is sent after it.</summary>
        public void SendLast(byte[] frame)
        {
            _state = LinkState.Finishing;
            _queue.AddLast(frame);
        }

        /// <summary>Ends the connection at once; both threads then finish. Idempotent.</summary>
        public void Close()
        {
            if (Interlocked.Exchange(ref _closed, 1) != 0) return;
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
            catch (Exception e) when (e is NetProtocolException or IOException or ObjectDisposedException)
            {
                // A violation or a broken connection: either way this connection is over.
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
            try
            {
                while (true)
                {
                    var now = Environment.TickCount64;
                    var due = Volatile.Read(ref _lastHeard) + silence - now;
                    if (_state == LinkState.Established) due = Math.Min(due, _lastSent + ping - now);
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
                            if (now - Volatile.Read(ref _lastHeard) >= silence) return;
                            if (_state == LinkState.Established && now - _lastSent >= ping) Write(PingFrame);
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
internal static class NetThreads
{
    private static readonly object Lock = new();
    private static readonly HashSet<Thread> Running = [];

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

    /// <summary>Names of the net threads still running.</summary>
    public static string[] LiveNames()
    {
        lock (Lock) return [.. Running.Select(t => t.Name ?? "")];
    }
}
