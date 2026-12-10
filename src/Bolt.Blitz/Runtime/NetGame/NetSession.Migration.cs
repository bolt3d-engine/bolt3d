using System.Net;
using System.Security.Cryptography;

namespace Bolt.Blitz.NetGame;

/// <summary>
/// Host migration. A joiner that loses its host by a goodbye, or by a connection that closed or went silent while a new
/// connection to the host fails within <see cref="NetGameOptions.HostProbeTimeout"/>, migrates: 101 for the old host's
/// players, then the lowest remaining machine (the successor) becomes host with 102 and the others rejoin it. A removal, a
/// broken protocol, or a probe that reaches the host gives 200 instead.
/// <para>Phases (<see cref="_phase"/>, under <see cref="_gate"/>): None; Probing (the migration thread tries the old
/// host); Rejoining (the migration thread connects to the successor and waits for its answer); Window (this machine is the
/// new host and accepts rejoins until <see cref="NetGameOptions.RejoinWindow"/> has passed, the migration thread waiting
/// for that moment). From the moment the host is lost until the new host has the machine back, what this machine's
/// program sends waits in <see cref="_held"/>, after the snapshot of its players that its rejoin carries.</para>
/// </summary>
internal sealed partial class NetSession
{
    private enum MigrationPhase { None, Probing, Rejoining, Window }

    // All under _gate, set before any thread starts or changed under it.
    private INetTransport _transport = null!;
    private IPAddress _hostAddress = IPAddress.Loopback;
    private int _hostPort, _host = 1;
    private Link? _hostLink;
    private MigrationPhase _phase;

    /// <summary>What this machine sent since it lost its host, for the new host; null when not migrating.</summary>
    private OutgoingQueue? _held;

    /// <summary>This machine's players when it lost its host: what its rejoin (or, on the successor, its answers) carries.</summary>
    private PlayerInfo[] _snapshot = [];

    private INetConnection? _rejoinConnection;

    /// <summary>The new host's answer to every rejoin in its window: the machines and players as they were when it took over
    /// (later changes reach each rejoiner through its held frames). Each answer gives the machines' current addresses.</summary>
    private MachineInfo[] _answerMachines = [];
    private PlayerInfo[] _answerPlayers = [];

    private long _windowEnds;

    /// <summary>Links holding a rejoin until this machine knows whether it is host, in arrival order.</summary>
    private readonly List<Link> _heldRejoins = [];

    /// <summary>Test hook: rejoins held now.</summary>
    internal int HeldRejoins { get { lock (_gate) return _heldRejoins.Count; } }

    /// <summary>Test hook: the address this machine's list gives for machine <paramref name="number"/> (null if not listed).</summary>
    internal IPAddress? MachineAddress(int number)
    {
        lock (_gate) return _machines.TryGetValue(number, out var machine) ? new IPAddress(machine.Info.Address) : null;
    }

    /// <summary>Test hook: closes the game's listener at once, so new connections (a probe among them) fail, as if the
    /// process were gone.</summary>
    internal void TestCloseListener()
    {
        lock (_gate) _listener?.Dispose();
    }

    /// <summary>Test hook: ends only the connection to the host, without a goodbye.</summary>
    internal void TestCutHost()
    {
        Link? link;
        lock (_gate) link = _hostLink;
        link?.Close();
    }

    /// <summary>
    /// The host is lost by a goodbye (<paramref name="probe"/> false) or a connection that ended: snapshot this machine's
    /// players, hold what it sends from now on, and start the migration thread (which probes first when asked). Caller
    /// holds <see cref="_gate"/>.
    /// </summary>
    private void StartMigration(bool probe)
    {
        _hostLink = null;
        _snapshot = [.. _machines[_self].Players.Select(id => new PlayerInfo(id, _players[id]))];
        _held = new OutgoingQueue();
        _phase = MigrationPhase.Probing;
        if (!probe) Decide();
        if (_lost || _closing) return;
        var thread = NetThreads.Create(NextLinkName("migrate"), MigrateLoop);
        _threads.RemoveAll(t => !t.IsAlive);
        _threads.Add(thread);
        NetThreads.Start(thread);
    }

    /// <summary>The migration thread: the probe, then waiting out the rejoin window (new host) or rejoining (the others).</summary>
    private void MigrateLoop()
    {
        MigrationPhase phase;
        IPAddress address;
        int port;
        lock (_gate)
        {
            phase = _phase;
            address = _hostAddress;
            port = _hostPort;
        }
        if (phase == MigrationPhase.Probing)
        {
            // A plain connection to where the host was reached, closed at once: the host's accept side sees one more pending connection.
            var probe = _transport.Connect(address, port, _options.HostProbeTimeout);
            probe?.Dispose();
            lock (_gate)
            {
                if (_closing || _lost || _phase != MigrationPhase.Probing) return;
                if (probe is not null)
                {
                    LoseHost();   // the host lives: only this machine was cut off
                    return;
                }
                Decide();
                phase = _phase;
            }
        }
        if (phase == MigrationPhase.Window) WaitOutWindow();
        else if (phase == MigrationPhase.Rejoining) Rejoin();
    }

    /// <summary>
    /// The host is gone: 101 for its players, then the lowest remaining machine is the successor. This machine becomes host
    /// or rejoins it; held rejoins are answered either way. Caller holds <see cref="_gate"/>.
    /// </summary>
    private void Decide()
    {
        RemoveMachine(_host);
        if (_lost || _closing) return;
        _host = _machines.Keys.First();   // this machine is listed, so there is one
        if (_host != _self)
        {
            _phase = MigrationPhase.Rejoining;
            AnswerHeld();
        }
        else if (_listener is null) LoseHost();   // it could not listen, so it cannot be host
        else BecomeHost();
    }

    /// <summary>
    /// This machine is the new host: 102; numbering goes on after the highest machine it knows; it answers searches; every
    /// other machine is expected back within the window; what it sent since the loss goes out as a host sends it. Caller holds <see cref="_gate"/>.
    /// </summary>
    private void BecomeHost()
    {
        _isHost = true;
        Deliver(InboxRecord.NowHost);
        if (_lost || _closing) return;
        _nextMachine = Math.Max(_nextMachine, _machines.Keys.Last() + 1);
        // Later joiners on the local network find the game here, at this machine's listener port.
        _answerer ??= SearchAnswerer.Start(this, _options.BindAddress, _options.Port, _options);
        // The list's loopback entries meant "on the old host's machine"; from now on loopback means "on this machine", so they
        // become the address this machine reached the old host at (itself loopback when they share a machine).
        foreach (var machine in _machines.Values)
        {
            machine.Info = machine.Info with { Address = AddressBytes(ResolveListed(machine.Info.Address, _hostAddress)) };
        }
        _answerMachines = [.. _machines.Values.Select(m => m.Info)];
        _answerPlayers =
        [
            .. _players.Where(p => NetLimits.MachineOf(p.Key) != _self).Select(p => new PlayerInfo(p.Key, p.Value)).Concat(_snapshot)
                .OrderBy(p => p.Id),
        ];
        foreach (var machine in _machines.Values)
        {
            if (machine.Info.Number == _self) continue;
            machine.Link = null;
            machine.Held = new OutgoingQueue();
        }
        _phase = MigrationPhase.Window;
        _windowEnds = Environment.TickCount64 + (long)_options.RejoinWindow.TotalMilliseconds;

        // The answers carry the snapshot of this machine's players; what it did since follows in order, as a rejoiner's would.
        var held = _held!;
        _held = null;
        foreach (var frame in held.TakeAll())
        {
            if (FrameCodec.Parse(frame.AsSpan(4)) is Message message) Relay(message, _self);
            else Spread(frame, _self);
        }
        AnswerHeld();
    }

    /// <summary>The migration thread on a new host: when the window has passed, machines not back are lost to it.</summary>
    private void WaitOutWindow()
    {
        lock (_gate)
        {
            while (!_closing)
            {
                var left = _windowEnds - Environment.TickCount64;
                if (left <= 0) break;
                Monitor.Wait(_gate, TimeSpan.FromMilliseconds(left));
            }
            if (_closing || _phase != MigrationPhase.Window) return;
            _phase = MigrationPhase.None;
            _answerMachines = [];
            _answerPlayers = [];
            foreach (var machine in Awaiting()) DropMachine(machine.Info.Number);
        }
    }

    /// <summary>The machines a new host still expects back. Caller holds <see cref="_gate"/>.</summary>
    private List<MachineEntry> Awaiting() => [.. _machines.Values.Where(m => m.Held is not null)];

    /// <summary>Keeps a frame for a machine that has not rejoined yet; a reliable one that does not fit loses that machine,
    /// as a full connection would. A machine already lost (by a drop nested in the same spread) needs nothing. Caller holds
    /// <see cref="_gate"/>.</summary>
    private void HoldFor(MachineEntry machine, byte[] frame, bool reliable)
    {
        if (machine.Held is { } held && !held.TryAdd(frame) && reliable) DropMachine(machine.Info.Number);
    }

    /// <summary>
    /// A rejoin as the first frame on this machine's listener. Another version is refused at once. A host answers it. A
    /// machine that is not host holds it while it may still become host (it has not lost its host, or is probing), else it
    /// is not host. Before holding it checks what it can, as a host would: a machine of its list other than itself and the
    /// host, not already held (else <c>UnknownMachine</c>), the secret's hash (else <c>BadSecret</c>), the players (else the
    /// connection closes). So only members hold places: at most one each, each up to
    /// <see cref="NetGameOptions.RejoinAnswerTimeout"/>, and never more than <see cref="NetLimits.MaxMachines"/>. Caller
    /// holds <see cref="_gate"/>.
    /// </summary>
    private void OnRejoin(Link link, Rejoin rejoin)
    {
        if (rejoin.Version != NetLimits.ProtocolVersion)
        {
            link.SendLast(RefuseFrame(RefuseReason.VersionDiffers));
            return;
        }
        if (_isHost)
        {
            TakeRejoin(link, rejoin);
            return;
        }
        if (_lost || _phase == MigrationPhase.Rejoining || _heldRejoins.Count >= NetLimits.MaxMachines)
        {
            link.SendLast(RefuseFrame(RefuseReason.NotHost));
            return;
        }
        _machines.TryGetValue(rejoin.Machine, out var machine);
        RefuseReason? refuse =
            machine is null || rejoin.Machine == _self || rejoin.Machine == _host || _heldRejoins.Any(l => l.HeldRejoin?.Machine == rejoin.Machine)
                ? RefuseReason.UnknownMachine
            : !SecretMatches(rejoin, machine) ? RefuseReason.BadSecret
            : null;
        if (refuse is { } reason)
        {
            link.SendLast(RefuseFrame(reason));
            return;
        }
        CheckRejoinPlayers(rejoin, machine!);
        link.Hold(rejoin, _options.RejoinAnswerTimeout);
        _heldRejoins.Add(link);
    }

    private static bool SecretMatches(Rejoin rejoin, MachineEntry machine) =>
        CryptographicOperations.FixedTimeEquals(SHA256.HashData(rejoin.Secret), machine.Info.SecretHash);

    /// <summary>The holding time of a rejoin ran out: this machine is not host. Called by the link's watchdog timer.</summary>
    private void OnHoldExpired(Link link)
    {
        lock (_gate)
        {
            if (link.State != LinkState.Held) return;
            _heldRejoins.Remove(link);
            link.HeldRejoin = null;
            link.SendLast(RefuseFrame(RefuseReason.NotHost));
        }
    }

    /// <summary>Answers the held rejoins in arrival order: as host, or "not host". Caller holds <see cref="_gate"/>.</summary>
    private void AnswerHeld()
    {
        Link[] held = [.. _heldRejoins];
        _heldRejoins.Clear();
        foreach (var link in held)
        {
            if (_closing) return;   // leaving (the inbox overflowed on the way) closed them all
            if (link.State != LinkState.Held || link.HeldRejoin is not { } rejoin) continue;
            link.HeldRejoin = null;
            if (!_isHost)
            {
                link.SendLast(RefuseFrame(RefuseReason.NotHost));
                continue;
            }
            try
            {
                TakeRejoin(link, rejoin);
            }
            catch (NetProtocolException)
            {
                link.Close();   // as the link's own reader would on this violation; its end is reported as usual
            }
        }
    }

    /// <summary>
    /// A host checks a rejoin: version, a machine of its list it still expects back (else <c>UnknownMachine</c>), the secret
    /// matching that machine's hash (else <c>BadSecret</c>); players outside the machine's block, repeated, reused or too
    /// many break the protocol. Accepted: the answer, then the frames held for the machine; the list records the address
    /// the machine rejoined from; the machine's players are reconciled with its own list (100s and 101s here and for the
    /// others). Caller holds <see cref="_gate"/>.
    /// </summary>
    private void TakeRejoin(Link link, Rejoin rejoin)
    {
        _machines.TryGetValue(rejoin.Machine, out var expected);
        RefuseReason? refuse =
            rejoin.Version != NetLimits.ProtocolVersion ? RefuseReason.VersionDiffers
            : expected?.Held is null ? RefuseReason.UnknownMachine
            : !SecretMatches(rejoin, expected) ? RefuseReason.BadSecret
            : null;
        if (refuse is { } reason)
        {
            link.SendLast(RefuseFrame(reason));
            return;
        }
        var machine = expected!;
        CheckRejoinPlayers(rejoin, machine);

        var number = rejoin.Machine;
        link.Machine = number;
        machine.Link = link;
        machine.Info = machine.Info with { Address = AddressBytes(link.RemoteAddress) };
        // The machines as they were at take-over (held frames carry the changes since), with the addresses known now.
        MachineInfo[] machines = [.. _answerMachines.Select(m => _machines.TryGetValue(m.Number, out var now) ? now.Info : m)];
        link.Send(FrameCodec.Write(new RejoinAccepted(machines, _answerPlayers)));
        link.Adopt(machine.Held!.TakeAll());
        machine.Held = null;
        link.State = LinkState.Established;

        var listed = rejoin.Players.Select(p => p.Id).ToHashSet();
        foreach (var id in machine.Players.Where(id => !listed.Contains(id)).ToList())
        {
            machine.Players.Remove(id);
            _players.Remove(id);
            Deliver(InboxRecord.Deleted(id));
            Spread(FrameCodec.Write(new PlayerDeleted(id)), number);
        }
        foreach (var player in rejoin.Players.OrderBy(p => p.Id))
        {
            if (!machine.Players.Add(player.Id)) continue;
            machine.LastN = Math.Max(machine.LastN, NetLimits.NumberOf(player.Id));
            _players[player.Id] = player.Name;
            Deliver(InboxRecord.Created(player.Id, player.Name));
            Spread(FrameCodec.Write(new PlayerCreated(player.Id, player.Name)), number);
        }
    }

    private static void CheckRejoinPlayers(Rejoin rejoin, MachineEntry machine)
    {
        if (rejoin.Players.Length > NetLimits.MaxLivePlayersPerMachine) throw new NetProtocolException("Too many players");
        var ids = new HashSet<int>();
        foreach (var player in rejoin.Players)
        {
            var n = NetLimits.NumberOf(player.Id);
            if (NetLimits.MachineOf(player.Id) != rejoin.Machine || n == 0 || !ids.Add(player.Id)
                || (n <= machine.LastN && !machine.Players.Contains(player.Id)))
                throw new NetProtocolException("Rejoin with a player outside the machine's block, repeated or reused");
        }
    }

    /// <summary>
    /// The migration thread on a machine that is not the successor: connects to it within
    /// <see cref="NetGameOptions.ConnectTimeout"/>, sends the rejoin and waits up to
    /// <see cref="NetGameOptions.RejoinAnswerTimeout"/>. Accepted: the lists are reconciled and the connection becomes the
    /// host link, carrying the held frames first. Anything else: 200.
    /// </summary>
    private void Rejoin()
    {
        Rejoin request;
        IPAddress address;
        int port, successor;
        lock (_gate)
        {
            if (_closing || _lost || _phase != MigrationPhase.Rejoining) return;
            successor = _host;
            var info = _machines[successor].Info;   // nothing changes the list while no host is connected
            address = ResolveListed(info.Address, _hostAddress);
            port = info.Port;
            request = new Rejoin(NetLimits.ProtocolVersion, _self, _secret, _snapshot);
        }
        var connection = _transport.Connect(address, port, _options.ConnectTimeout);
        lock (_gate)
        {
            if (_closing || _lost)
            {
                connection?.Dispose();
                return;
            }
            if (connection is null)
            {
                LoseHost();
                return;
            }
            _rejoinConnection = connection;
        }
        Frame? answer;
        try
        {
            answer = Handshake(connection, request, _options.RejoinAnswerTimeout);
        }
        catch (NetProtocolException)
        {
            answer = null;
        }
        lock (_gate)
        {
            _rejoinConnection = null;
            if (_closing || _lost)
            {
                connection.Dispose();
                return;
            }
            try
            {
                if (answer is not RejoinAccepted accepted) throw new NetProtocolException("Rejoin not accepted");
                if (CheckLists(accepted.Machines, accepted.Players, _self, ownPlayersListed: true) != successor)
                    throw new NetProtocolException("Answer from a machine that is not the host of its lists");
                Reconcile(accepted);
            }
            catch (NetProtocolException)
            {
                connection.Dispose();
                LoseHost();
                return;
            }
            if (_closing || _lost)
            {
                connection.Dispose();
                return;
            }
            var link = new Link(this, connection, LinkState.Established, toHost: true, NextLinkName("host")) { Machine = successor };
            link.Adopt(_held!.TakeAll());
            _held = null;
            _phase = MigrationPhase.None;
            _hostLink = link;
            _hostAddress = address;
            _hostPort = port;
            _machines[successor].Link = link;
            StartLink(link);
        }
    }

    /// <summary>Where a listed machine is: its address in the list, or <paramref name="host"/> (the address this machine
    /// reached the host that keeps the list at) when the list gives loopback or no address, since loopback in a host's
    /// list means "on the host's own machine". IPv4-mapped addresses count as IPv4.</summary>
    internal static IPAddress ResolveListed(byte[] address, IPAddress host)
    {
        var listed = new IPAddress(address);
        if (listed.IsIPv4MappedToIPv6) listed = listed.MapToIPv4();
        return IPAddress.IsLoopback(listed) || listed.Equals(IPAddress.Any) || listed.Equals(IPAddress.IPv6Any) ? host : listed;
    }

    /// <summary>
    /// Takes the new host's lists (already checked): machines and players this machine has but the host does not leave (101),
    /// those the host has and this machine lacks arrive (100). This machine's own players are its own business and stay.
    /// The host's addresses replace this machine's. Caller holds <see cref="_gate"/>.
    /// </summary>
    private void Reconcile(RejoinAccepted accepted)
    {
        var machines = accepted.Machines.Select(m => m.Number).ToHashSet();
        var players = accepted.Players.Where(p => NetLimits.MachineOf(p.Id) != _self).ToDictionary(p => p.Id, p => p.Name);
        foreach (var number in _machines.Keys.Where(n => n != _self && !machines.Contains(n)).ToList()) RemoveMachine(number);
        foreach (var id in _players.Keys.Where(id => NetLimits.MachineOf(id) != _self && !players.ContainsKey(id)).ToList())
        {
            _players.Remove(id);
            _machines[NetLimits.MachineOf(id)].Players.Remove(id);
            Deliver(InboxRecord.Deleted(id));
        }
        foreach (var info in accepted.Machines)
        {
            if (_machines.TryGetValue(info.Number, out var known)) known.Info = info;
            else _machines[info.Number] = new MachineEntry(info);
            _nextMachine = Math.Max(_nextMachine, info.Number + 1);
        }
        foreach (var (id, name) in players.OrderBy(p => p.Key))
        {
            var owner = _machines[NetLimits.MachineOf(id)];
            owner.LastN = Math.Max(owner.LastN, NetLimits.NumberOf(id));
            if (!_players.TryAdd(id, name)) continue;
            owner.Players.Add(id);
            Deliver(InboxRecord.Created(id, name));
        }
    }

    /// <summary>Takes a machine out of the list; 101 for each of its players. Null when it was not listed. Caller holds
    /// <see cref="_gate"/>.</summary>
    private MachineEntry? RemoveMachine(int number)
    {
        if (!_machines.Remove(number, out var machine)) return null;
        foreach (var id in machine.Players)
        {
            _players.Remove(id);
            Deliver(InboxRecord.Deleted(id));
        }
        return machine;
    }

    private static byte[] RefuseFrame(RefuseReason reason) => FrameCodec.Write(new Refuse(reason));
}
