using System.Text;

namespace Bolt.Blitz.NetGame;

/// <summary>A message as <c>RecvNetMsg</c> hands it out: type, sender, addressee (0 for everyone) and data.</summary>
internal readonly record struct NetMessage(int Type, int From, int To, byte[] Data);

/// <summary>
/// One machine's part in a net game, as Blitz3D's multiplay.cpp shows it to the program, over Bolt's own protocol: the
/// host holds a connection to every joiner and relays between them.
/// <para>Threads: per connection one reader and one writer (the writer also pings), and a watchdog timer that keeps the
/// connection's time bounds even while its writer is stuck in a write (see <see cref="Link"/>); one accept thread
/// on the host's listener and on a joiner's migration listener; while the host is being replaced, one migration thread
/// (see NetSession.Migration.cs). All are background threads named with <see cref="NetLimits.ThreadPrefix"/>.</para>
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
    private static readonly byte[] RemovedFrame = FrameCodec.Write(new Removed());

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

    /// <summary>Answers searches while this machine is host (null when it is not, or no UDP port could be bound).</summary>
    private SearchAnswerer? _answerer;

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

    /// <summary>The UDP port this machine answers searches on; 0 when there is no answerer.</summary>
    public int SearchPort
    {
        get { lock (_gate) return _answerer?.Port ?? 0; }
    }

    public byte[] GameId => (byte[])_gameId.Clone();

    public string GameName { get; }

    /// <summary>Players this machine knows from the network, its own included (for search answers).</summary>
    public int PlayerCount { get { lock (_gate) return _players.Count; } }

    /// <summary>True once message 200 was queued (the host was lost, or this machine fell too far behind): sends and
    /// player creation fail from then on.</summary>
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
        if (id == 0) return NetLimits.AllPlayersName;
        lock (_program) return _known.TryGetValue(id, out var p) ? p.Name : NetLimits.UnknownPlayerName;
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
            else Spread(FrameCodec.Write(message), _self, reliable);
            return !_lost;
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
            EndConversations();
            links = [.. _links];
        }
        // The side that closes first keeps the TIME_WAIT; waiting for the others to close keeps the host's port free.
        var deadline = Environment.TickCount64 + (long)_options.StopFlush.TotalMilliseconds;
        foreach (var link in links) JoinStarted(link.Reader, TimeSpan.FromMilliseconds(Math.Max(0, deadline - Environment.TickCount64)));
        foreach (var link in links) link.Close();
        Thread[] threads;
        lock (_gate) threads = [.. _threads];
        foreach (var thread in threads) JoinStarted(thread, TimeSpan.FromMilliseconds(NetLimits.ThreadJoinMilliseconds));
        SearchAnswerer? answerer;
        lock (_gate)
        {
            answerer = _answerer;
            _answerer = null;
        }
        answerer?.Dispose();   // its socket closed already (EndConversations); this waits for its thread
    }

    /// <summary>Waits for a thread up to <paramref name="timeout"/>; one that never started (its start failed) is skipped,
    /// since joining it would throw.</summary>
    private static void JoinStarted(Thread thread, TimeSpan timeout)
    {
        if ((thread.ThreadState & ThreadState.Unstarted) == 0) thread.Join(timeout);
    }

    /// <summary>Test hook: records waiting in the inbox.</summary>
    internal int InboxRecords => _inbox.Count;

    /// <summary>Test hook: bytes waiting in the host's outgoing queue to <paramref name="machine"/> (0 without one).</summary>
    internal long QueuedBytes(int machine)
    {
        lock (_gate) return _machines.TryGetValue(machine, out var entry) && entry.Link is { } link ? link.QueuedBytes : 0;
    }

    /// <summary>Test hook: ends every connection of this machine at once, without a goodbye, as a broken network would.</summary>
    internal void TestCutConnections()
    {
        Link[] links;
        lock (_gate) links = [.. _links];
        foreach (var link in links) link.Close();
    }

    /// <summary>
    /// Queues an encoded frame for every other machine this one talks to: the host's joiners except
    /// <paramref name="exceptMachine"/> (and, in a new host's rejoin window, the machines not back yet), or a joiner's host.
    /// While a joiner's host is being replaced the frame waits for the new host. Caller holds <see cref="_gate"/>.
    /// </summary>
    private void Spread(byte[] frame, int exceptMachine, bool reliable = true)
    {
        if (!_isHost && _held is { } held)
        {
            if (!held.TryAdd(frame) && reliable) LoseHost();   // the same bound as a connection's queue
            return;
        }
        // A removal on the way (SendTo) changes link states, never the list, so the loop needs no copy.
        foreach (var link in _links)
        {
            if (link.State == LinkState.Established && link.Machine != exceptMachine) SendTo(link, frame, reliable);
        }
        if (_phase != MigrationPhase.Window) return;
        // A drop on the way (HoldFor) may lose a later machine of this list too; HoldFor then skips it.
        foreach (var machine in Awaiting())
        {
            if (machine.Info.Number != exceptMachine) HoldFor(machine, frame, reliable);
        }
    }

    /// <summary>
    /// Queues an encoded frame on one connection. A full queue drops an unreliable frame; a reliable one that does not fit
    /// means the other side is not taking data: the host removes that machine; a joiner closes its host connection and
    /// takes the path of a connection that closed or went silent (the probe tells a host that is gone, then the game
    /// migrates, from this machine being cut off, then 200). A message that did not fit waits for the new host. Caller
    /// holds <see cref="_gate"/>.
    /// </summary>
    private void SendTo(Link link, byte[] frame, bool reliable)
    {
        if (link.Send(frame) || !reliable) return;
        if (link.ToHost)
        {
            link.Close();
            if (link != _hostLink || _closing || _lost) return;
            // The snapshot taken now already holds the effect of a player frame; only a message still has to go out.
            StartMigration(probe: true);
            if (FrameCodec.Parse(frame.AsSpan(4)) is Message) _held?.TryAdd(frame);
        }
        else
        {
            link.Abandon(RemovedFrame);
            MachineLeaves(link);
        }
    }

    /// <summary>
    /// Hands a record to the program. A full inbox drops an unreliable message; a reliable message or a system record that
    /// does not fit means this machine fell too far behind: it leaves the game and the program reads 200 after what already
    /// waits. Nothing is delivered after 200. Caller holds <see cref="_gate"/>.
    /// </summary>
    private void Deliver(InboxRecord record, bool reliable = true)
    {
        if (_lost || _inbox.TryAdd(record) || !reliable) return;
        // A joiner says goodbye to its host; a host ends the game for everyone, as Dispose would (without waiting).
        EndConversations();
        QueueLost();
    }

    /// <summary>Queues 200 as the program's last record, then sets <see cref="Lost"/>: in that order, because a reader of
    /// <see cref="Lost"/> may drain at once and must find the 200. Caller holds <see cref="_gate"/>.</summary>
    private void QueueLost()
    {
        _inbox.End(InboxRecord.Lost);
        _lost = true;
    }

    /// <summary>
    /// The part of leaving that does not wait: goodbye on every established connection, pending ones closed, no more
    /// accepting. The threads finish as the other sides answer; <see cref="Dispose"/> waits for them. Caller holds
    /// <see cref="_gate"/>.
    /// </summary>
    private void EndConversations()
    {
        _closing = true;
        foreach (var link in _links)
        {
            if (link.State == LinkState.Established) link.SendLast(GoodbyeFrame);
            else if (link.State is LinkState.Pending or LinkState.Held) link.Close();
        }
        _listener?.Dispose();
        _answerer?.Close();   // no longer host: no more answers to searches
        // A migration on the way stops: nothing waits for a new host any more, and the migration thread wakes.
        _held?.Close();
        _rejoinConnection?.Dispose();
        Monitor.PulseAll(_gate);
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
        /// <summary>Its number, address, port and secret hash; a new host corrects the address (see NetSession.Migration.cs).</summary>
        public MachineInfo Info { get; set; } = info;

        /// <summary>On the host, the connection to this joiner.</summary>
        public Link? Link { get; set; }

        /// <summary>Live players of the machine.</summary>
        public SortedSet<int> Players { get; } = [];

        /// <summary>The highest n of a player id of this machine seen so far (so a host refuses a reused id).</summary>
        public int LastN { get; set; }

        /// <summary>On a new host in its rejoin window, the frames waiting for this machine until it rejoins; null when it
        /// has rejoined or is not expected to.</summary>
        public OutgoingQueue? Held { get; set; }
    }
}
