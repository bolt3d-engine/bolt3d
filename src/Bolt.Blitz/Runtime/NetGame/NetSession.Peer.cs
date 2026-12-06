using System.Net;
using System.Runtime.CompilerServices;
using System.Text;

namespace Bolt.Blitz.NetGame;

/// <summary>The joiner's side: the hello, taking the welcome, checking every frame the host sends, and noticing how the
/// host was lost (see NetSession.Migration.cs for what follows).</summary>
internal sealed partial class NetSession
{
    /// <summary>
    /// Joins the game named <paramref name="gameName"/> at the address and port. Null when the name is too long, nothing
    /// answers within <see cref="NetGameOptions.ConnectTimeout"/>, the answer breaks the protocol, or the host refuses
    /// (then <paramref name="refused"/> says why).
    /// </summary>
    public static NetSession? Join(string gameName, IPAddress address, int port, NetGameOptions options, INetTransport transport, out RefuseReason? refused)
    {
        refused = null;
        if (Encoding.Latin1.GetByteCount(gameName) > NetLimits.MaxNameBytes) return null;
        if (port is < 0 or > IPEndPoint.MaxPort) return null;
        // The listener a later host migration uses: rejoins reach it, and so do joins once this machine is host.
        var migration = transport.Listen(options.BindAddress, 0);
        INetConnection? connection = null;
        NetSession? session = null;
        var joined = false;
        try
        {
            connection = transport.Connect(address, port, options.ConnectTimeout);
            if (connection is null) return null;
            switch (Handshake(connection, new Hello(NetLimits.ProtocolVersion, gameName, migration?.Port ?? 0), options.ConnectTimeout))
            {
                case Refuse refuse:
                    refused = refuse.Reason;
                    return null;
                case Welcome welcome:
                    CheckWelcome(welcome);
                    session = new NetSession(gameName, welcome.GameId, isHost: false, options)
                    {
                        _transport = transport,
                        _hostAddress = address,
                        _hostPort = port,
                    };
                    session.TakeWelcome(welcome, connection, migration);
                    joined = true;
                    return session;
                default:
                    return null;
            }
        }
        catch (NetProtocolException)
        {
            return null;
        }
        finally
        {
            // Every way out but a finished join (a refusal, a violation, or an exception while taking the welcome or
            // starting the threads) leaves nothing open.
            if (!joined)
            {
                session?.Dispose();
                connection?.Dispose();
                migration?.Dispose();
            }
        }
    }

    /// <summary>Sends a hello or rejoin and reads the answer (skipping pings); null when it does not come in time or the
    /// connection breaks. A malformed answer throws <see cref="NetProtocolException"/>.</summary>
    private static Frame? Handshake(INetConnection connection, Frame request, TimeSpan timeout)
    {
        // 0 waiting, 1 answered, 2 timed out: the timer ends a read that would otherwise wait for ever.
        var state = new StrongBox<int>();
        using var timer = new Timer(_ =>
        {
            if (Interlocked.CompareExchange(ref state.Value, 2, 0) == 0) connection.Dispose();
        }, null, timeout, Timeout.InfiniteTimeSpan);
        try
        {
            connection.Stream.Write(FrameCodec.Write(request));
            connection.Stream.Flush();
            Frame? answer;
            do answer = FrameCodec.Read(connection.Stream); while (answer is Ping);
            return Interlocked.CompareExchange(ref state.Value, 1, 0) == 0 ? answer : null;
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException)
        {
            return null;
        }
    }

    /// <summary>The welcome must describe a consistent game with this machine in it and not its host (the host is always
    /// the lowest machine number: the first host is 1, and a successor is the lowest remaining machine).</summary>
    private static void CheckWelcome(Welcome welcome)
    {
        if (CheckLists(welcome.Machines, welcome.Players, welcome.Machine, ownPlayersListed: false) == welcome.Machine)
            throw new NetProtocolException("Welcome without the host");
    }

    /// <summary>
    /// Machine and player lists from a host: no machine twice, this machine listed, every player a real id (n above 0) in
    /// the block of a listed machine, listed once, within the limits; players of this machine only where
    /// <paramref name="ownPlayersListed"/>. Returns the host's number, the lowest listed.
    /// </summary>
    private static int CheckLists(MachineInfo[] machines, PlayerInfo[] players, int self, bool ownPlayersListed)
    {
        var numbers = new HashSet<int>();
        foreach (var machine in machines)
        {
            if (!numbers.Add(machine.Number)) throw new NetProtocolException("Machine listed twice");
        }
        if (!numbers.Contains(self)) throw new NetProtocolException("Lists without this machine");
        var ids = new HashSet<int>();
        var perMachine = new Dictionary<int, int>();
        foreach (var player in players)
        {
            var owner = NetLimits.MachineOf(player.Id);
            if (!numbers.Contains(owner) || (owner == self && !ownPlayersListed) || NetLimits.NumberOf(player.Id) == 0 || !ids.Add(player.Id))
                throw new NetProtocolException("Lists with a foreign or repeated player");
            perMachine[owner] = perMachine.GetValueOrDefault(owner) + 1;
            if (perMachine[owner] > NetLimits.MaxLivePlayersPerMachine) throw new NetProtocolException("Too many players");
        }
        return numbers.Min();
    }

    /// <summary>Fills both tables from a checked welcome (its players pending as 100s) and starts the host connection.</summary>
    private void TakeWelcome(Welcome welcome, INetConnection connection, INetListener? migration)
    {
        _self = welcome.Machine;
        _secret = welcome.Secret;
        _listener = migration;
        _port = migration?.Port ?? 0;
        foreach (var machine in welcome.Machines)
        {
            _machines[machine.Number] = new MachineEntry(machine);
            _nextMachine = Math.Max(_nextMachine, machine.Number + 1);
        }
        _host = _machines.Keys.First();
        foreach (var player in welcome.Players)
        {
            _players[player.Id] = player.Name;
            var owner = _machines[NetLimits.MachineOf(player.Id)];
            owner.Players.Add(player.Id);
            owner.LastN = Math.Max(owner.LastN, NetLimits.NumberOf(player.Id));
            _known[player.Id] = new ProgramPlayer(player.Name, Local: false);
            _pending.Add(player.Id);
        }
        lock (_gate)
        {
            var link = new Link(this, connection, LinkState.Established, toHost: true, NextLinkName("host")) { Machine = _host };
            _machines[_host].Link = link;
            _hostLink = link;
            StartLink(link);
            if (migration is not null)
            {
                var accept = NetThreads.Create($"accept {migration.Port}", AcceptLoop);
                _threads.Add(accept);
                NetThreads.Start(accept);
            }
        }
    }

    /// <summary>A frame from the host. Throws <see cref="NetProtocolException"/> on a violation; false stops reading.</summary>
    private bool PeerOnFrame(Link link, Frame frame)
    {
        lock (_gate)
        {
            // The host sends nothing after these, so closing now loses nothing. A host that leaves is replaced; a machine the
            // host removed is out of the game.
            if (frame is Goodbye)
            {
                if (!_closing && !_lost && link == _hostLink) StartMigration(probe: false);
                return false;
            }
            if (frame is Removed)
            {
                if (!_closing) LoseHost();
                return false;
            }
            if (_closing || _lost) return true;
            switch (frame)
            {
                case Ping:
                    return true;
                case PlayerCreated created:
                {
                    var owner = NetLimits.MachineOf(created.Id);
                    if (owner == _self || NetLimits.NumberOf(created.Id) == 0 || !_machines.TryGetValue(owner, out var machine)
                        || _players.ContainsKey(created.Id) || machine.Players.Count >= NetLimits.MaxLivePlayersPerMachine)
                        throw new NetProtocolException("Bad player announced");
                    machine.Players.Add(created.Id);
                    machine.LastN = Math.Max(machine.LastN, NetLimits.NumberOf(created.Id));
                    _players[created.Id] = created.Name;
                    Deliver(InboxRecord.Created(created.Id, created.Name));
                    return true;
                }
                case PlayerDeleted deleted:
                {
                    var owner = NetLimits.MachineOf(deleted.Id);
                    if (owner == _self || !_machines.TryGetValue(owner, out var machine) || !machine.Players.Remove(deleted.Id))
                        throw new NetProtocolException("Bad player deleted");
                    _players.Remove(deleted.Id);
                    Deliver(InboxRecord.Deleted(deleted.Id));
                    return true;
                }
                case MachineJoined joined:
                    if (_machines.ContainsKey(joined.Machine.Number) || _machines.Count >= NetLimits.MaxMachines)
                        throw new NetProtocolException("Bad machine joined");
                    _machines[joined.Machine.Number] = new MachineEntry(joined.Machine);
                    _nextMachine = Math.Max(_nextMachine, joined.Machine.Number + 1);
                    return true;
                case MachineLeft left:
                {
                    if (left.Number == _self || left.Number == _host || !_machines.Remove(left.Number, out var machine))
                        throw new NetProtocolException("Bad machine left");
                    foreach (var id in machine.Players)
                    {
                        _players.Remove(id);
                        Deliver(InboxRecord.Deleted(id));
                    }
                    return true;
                }
                case Message message:
                {
                    // The sender may be any live player (even a local one: Receive drops those, as multiplay.cpp does).
                    if (!_players.ContainsKey(message.From)) throw new NetProtocolException("Message from an unknown player");
                    if (message.To != 0 && NetLimits.MachineOf(message.To) != _self) throw new NetProtocolException("Message for another machine");
                    var own = _machines[_self].Players;
                    if (own.Count == 0 || (message.To != 0 && !own.Contains(message.To))) return true;   // nobody here to get it
                    Deliver(InboxRecord.Of(message), message.Reliable);
                    return true;
                }
                default:
                    throw new NetProtocolException("Frame a host may not send");
            }
        }
    }

    /// <summary>
    /// This machine is out of the game: message 200, after what already waits. So it is when the host removed it, broke the
    /// protocol, or still lives while this machine lost it (cut off alone), and when a migration fails. Held rejoins are
    /// refused and the migration listener closes. Caller holds <see cref="_gate"/>.
    /// </summary>
    private void LoseHost()
    {
        if (_lost) return;
        _phase = MigrationPhase.None;
        _hostLink = null;
        _held?.Close();
        _held = null;
        _rejoinConnection?.Dispose();
        _rejoinConnection = null;
        AnswerHeld();
        _listener?.Dispose();
        QueueLost();
    }

    /// <summary>The connection to the host ended without a goodbye: a broken protocol loses the game; a closed or silent
    /// connection is probed (the host may be gone, or only this machine cut off).</summary>
    private void PeerLinkEnded(Link link)
    {
        lock (_gate)
        {
            _links.Remove(link);
            if (_closing || _lost || link != _hostLink) return;
            if (link.Violated) LoseHost();
            else StartMigration(probe: true);
        }
    }
}
