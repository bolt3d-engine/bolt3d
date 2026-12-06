using System.Text;

namespace Bolt.Blitz.NetGame;

/// <summary>A message as <c>RecvNetMsg</c> hands it out: type, sender, addressee (0 for everyone) and data.</summary>
internal readonly record struct NetMessage(int Type, int From, int To, byte[] Data);

/// <summary>
/// One machine's part in a net game, as Blitz3D's multiplay.cpp shows it to the program, over Bolt's own protocol: the
/// host holds a connection to every joiner and relays between them.
/// <para>Threads: per connection one reader and one writer (the writer also pings and notices silence); on the host one
/// accept thread. All are background threads named with <see cref="NetLimits.ThreadPrefix"/>.</para>
/// <para>Two player tables: the network table (<see cref="_players"/>, <see cref="_machines"/>), changed by reader threads
/// as frames arrive and by the local player commands, under <see cref="_gate"/>; and the program table
/// (<see cref="_known"/>, <see cref="_pending"/>), changed only by <see cref="CreatePlayer"/>, <see cref="DeletePlayer"/> and
/// <see cref="Receive"/>, under <see cref="_program"/>. Lock order: <see cref="_program"/>, then <see cref="_gate"/>, then the
/// leaf locks of <see cref="Inbox"/> and <see cref="OutgoingQueue"/>. No lock is held while joining a thread or
/// waiting on the network.</para>
/// </summary>
internal sealed partial class NetSession : IDisposable
{
    /// <summary>System message types, and the sender of messages that have none.</summary>
    public const int NewPlayer = 100, PlayerLeft = 101, NowHost = 102, SessionLost = 200, UnknownPlayer = -1;

    private static readonly byte[] GoodbyeFrame = FrameCodec.Write(new Goodbye());
    private static readonly byte[] PingFrame = FrameCodec.Write(new Ping());

    private readonly NetGameOptions _options;
    private readonly byte[] _gameId;

    /// <summary>Guards the network table, the links, the machine counters and the flags below it.</summary>
    private readonly object _gate = new();
    private readonly Dictionary<int, string> _players = [];
    private readonly SortedDictionary<int, MachineEntry> _machines = [];
    private readonly List<Link> _links = [];
    private readonly List<Thread> _threads = [];
    private int _self, _nextMachine = 2, _linkCount;
    private byte[] _secret = [];
    private bool _closing;
    private volatile bool _lost, _isHost;

    /// <summary>Guards the program table.</summary>
    private readonly object _program = new();
    private readonly Dictionary<int, ProgramPlayer> _known = [];
    private readonly List<int> _pending = [];

    private readonly Inbox _inbox = new();
    private INetListener? _listener;
    private int _port, _disposed;

    private NetSession(string gameName, byte[] gameId, bool isHost, NetGameOptions options)
    {
        GameName = gameName;
        _gameId = gameId;
        _isHost = isHost;
        _options = options;
    }

    public bool IsHost => _isHost;

    /// <summary>The host's game port; a joiner's migration listener port (0 if it could not listen).</summary>
    public int Port => _port;

    public byte[] GameId => (byte[])_gameId.Clone();

    public string GameName { get; }

    /// <summary>Players this machine knows from the network, its own included (for search answers).</summary>
    public int PlayerCount { get { lock (_gate) return _players.Count; } }

    /// <summary>True once message 200 was queued: sends and player creation fail from then on.</summary>
    public bool Lost => _lost;

    /// <summary>Creates a local player and announces it; its id, or 0 when the name is too long or a limit is reached.</summary>
    public int CreatePlayer(string name)
    {
        if (Encoding.Latin1.GetByteCount(name) > NetLimits.MaxNameBytes) return 0;
        lock (_program)
        {
            int id;
            lock (_gate)
            {
                if (_lost || _closing) return 0;
                var self = _machines[_self];
                if (self.Players.Count >= NetLimits.MaxLivePlayersPerMachine || self.LastN >= NetLimits.MaxPlayersEverPerMachine) return 0;
                id = NetLimits.PlayerId(_self, ++self.LastN);
                self.Players.Add(id);
                _players[id] = name;
                Spread(FrameCodec.Write(new PlayerCreated(id, name)), _self);
            }
            _known[id] = new ProgramPlayer(name, Local: true);
            return id;
        }
    }

    /// <summary>A local player leaves the game; a remote one is only forgotten here; an unknown id does nothing.</summary>
    public void DeletePlayer(int id)
    {
        lock (_program)
        {
            if (!_known.Remove(id, out var player)) return;
            _pending.Remove(id);
            if (!player.Local) return;
            lock (_gate)
            {
                if (!_machines[_self].Players.Remove(id)) return;
                _players.Remove(id);
                if (!_lost && !_closing) Spread(FrameCodec.Write(new PlayerDeleted(id)), _self);
            }
        }
    }

    /// <summary><c>&lt;all&gt;</c> for 0, the name from the program table, else <c>&lt;unknown&gt;</c>.</summary>
    public string PlayerName(int id)
    {
        if (id == 0) return "<all>";
        lock (_program) return _known.TryGetValue(id, out var p) ? p.Name : "<unknown>";
    }

    public bool PlayerLocal(int id)
    {
        lock (_program) return _known.TryGetValue(id, out var p) && p.Local;
    }

    /// <summary>
    /// Queues a message; false when the session is lost, <paramref name="from"/> is not local, <paramref name="to"/> is
    /// neither 0 nor known to the network, or the data is too long. A message to a local player is accepted and not sent.
    /// </summary>
    public bool Send(int type, byte[] data, int from, int to, bool reliable)
    {
        if (data.Length > NetLimits.MaxDataBytes) return false;
        lock (_gate)
        {
            if (_lost || _closing) return false;
            if (!_machines[_self].Players.Contains(from)) return false;
            if (to != 0 && !_players.ContainsKey(to)) return false;
            if (to != 0 && NetLimits.MachineOf(to) == _self) return true;
            var message = new Message(from, to, (sbyte)type, reliable, data);
            if (_isHost) Relay(message, _self);
            else Spread(FrameCodec.Write(message), _self);
            return true;
        }
    }

    /// <summary>
    /// The loop of multiplay.cpp's <c>bbRecvNetMsg</c>: pending new players first, then the inbox in arrival order; a
    /// created record enters the program table and the pending list, a deleted one leaves it, type 0 and messages from
    /// local players are skipped. False when nothing is waiting.
    /// </summary>
    public bool Receive(out NetMessage message)
    {
        lock (_program)
        {
            while (true)
            {
                if (_pending.Count > 0)
                {
                    var id = _pending[0];
                    _pending.RemoveAt(0);
                    message = new NetMessage(NewPlayer, id, 0, []);
                    return true;
                }
                if (!_inbox.TryTake(out var record))
                {
                    message = new NetMessage(0, UnknownPlayer, 0, []);
                    return false;
                }
                switch (record.Kind)
                {
                    case InboxKind.Created:
                        if (_known.ContainsKey(record.From)) continue;
                        _known[record.From] = new ProgramPlayer(record.Name, Local: false);
                        _pending.Add(record.From);
                        continue;
                    case InboxKind.Deleted:
                        if (!_known.Remove(record.From)) continue;
                        _pending.Remove(record.From);
                        message = new NetMessage(PlayerLeft, record.From, 0, []);
                        return true;
                    case InboxKind.NowHost:
                        message = new NetMessage(NowHost, UnknownPlayer, 0, []);
                        return true;
                    case InboxKind.Lost:
                        message = new NetMessage(SessionLost, UnknownPlayer, 0, []);
                        return true;
                    default:
                        if (_known.TryGetValue(record.From, out var sender) && sender.Local) continue;
                        if (record.Type == 0) continue;
                        message = new NetMessage(record.Type, record.From, record.To, record.Data);
                        return true;
                }
            }
        }
    }

    /// <summary>
    /// Leaves the game: says goodbye on every connection, waits up to <see cref="NetGameOptions.StopFlush"/> for the
    /// other sides to close, then closes everything and joins the threads. Idempotent.
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        Link[] links;
        lock (_gate)
        {
            _closing = true;
            links = [.. _links];
            foreach (var link in links)
            {
                if (link.State == LinkState.Established) link.SendLast(GoodbyeFrame);
                else if (link.State == LinkState.Pending) link.Close();
            }
        }
        _listener?.Dispose();
        // The side that closes first keeps the TIME_WAIT; waiting for the others to close keeps the host's port free.
        var deadline = Environment.TickCount64 + (long)_options.StopFlush.TotalMilliseconds;
        foreach (var link in links) link.Reader.Join(TimeSpan.FromMilliseconds(Math.Max(0, deadline - Environment.TickCount64)));
        foreach (var link in links) link.Close();
        Thread[] threads;
        lock (_gate) threads = [.. _threads];
        foreach (var thread in threads) thread.Join(NetLimits.ThreadJoinMilliseconds);
    }

    /// <summary>Test hook: ends every connection of this machine at once, without a goodbye, as a broken network would.</summary>
    internal void TestCutConnections()
    {
        Link[] links;
        lock (_gate) links = [.. _links];
        foreach (var link in links) link.Close();
    }

    /// <summary>Queues an encoded frame for every other machine this one talks to: the host's joiners except
    /// <paramref name="exceptMachine"/>, or a joiner's host. Caller holds <see cref="_gate"/>.</summary>
    private void Spread(byte[] frame, int exceptMachine)
    {
        foreach (var link in _links)
        {
            if (link.State == LinkState.Established && link.Machine != exceptMachine) link.Send(frame);
        }
    }

    /// <summary>Starts a link's threads and tracks them for <see cref="Dispose"/>. Caller holds <see cref="_gate"/>.</summary>
    private void StartLink(Link link)
    {
        _links.Add(link);
        _threads.RemoveAll(t => !t.IsAlive);
        link.Start();
        _threads.Add(link.Reader);
        _threads.Add(link.Writer);
    }

    private string NextLinkName(string role) => $"{role} {++_linkCount}";

    private bool OnFrame(Link link, Frame frame) => link.ToHost ? PeerOnFrame(link, frame) : HostOnFrame(link, frame);

    private void OnLinkEnded(Link link)
    {
        if (link.ToHost) PeerLinkEnded(link);
        else HostLinkEnded(link);
    }

    private readonly record struct ProgramPlayer(string Name, bool Local);

    /// <summary>A machine of the game as this machine knows it.</summary>
    private sealed class MachineEntry(MachineInfo info)
    {
        public MachineInfo Info { get; } = info;

        /// <summary>On the host, the connection to this joiner.</summary>
        public Link? Link { get; set; }

        /// <summary>Live players of the machine.</summary>
        public SortedSet<int> Players { get; } = [];

        /// <summary>The n of the last player id the machine created (only tracked for this machine and, on the host, joiners).</summary>
        public int LastN { get; set; }
    }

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
