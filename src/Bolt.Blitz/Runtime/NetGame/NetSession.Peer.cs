using System.Net;
using System.Runtime.CompilerServices;
using System.Text;

namespace Bolt.Blitz.NetGame;

/// <summary>The joiner's side: the hello, taking the welcome, and checking every frame the host sends.</summary>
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
        // The listener a later host migration would use; nothing accepts on it yet.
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
                    session = new NetSession(gameName, welcome.GameId, isHost: false, options);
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

    /// <summary>Sends the hello and reads the answer; null when it does not come in time or the connection breaks.</summary>
    private static Frame? Handshake(INetConnection connection, Hello hello, TimeSpan timeout)
    {
        // 0 waiting, 1 answered, 2 timed out: the timer ends a read that would otherwise wait for ever.
        var state = new StrongBox<int>();
        using var timer = new Timer(_ =>
        {
            if (Interlocked.CompareExchange(ref state.Value, 2, 0) == 0) connection.Dispose();
        }, null, timeout, Timeout.InfiniteTimeSpan);
        try
        {
            connection.Stream.Write(FrameCodec.Write(hello));
            connection.Stream.Flush();
            var answer = FrameCodec.Read(connection.Stream);
            return Interlocked.CompareExchange(ref state.Value, 1, 0) == 0 ? answer : null;
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException)
        {
            return null;
        }
    }

    /// <summary>The welcome must describe a consistent game: this machine new and not the host, the host present, every
    /// player a real id (n above 0) in the block of a listed machine other than this one, within the limits.</summary>
    private static void CheckWelcome(Welcome welcome)
    {
        var numbers = new HashSet<int>();
        foreach (var machine in welcome.Machines)
        {
            if (!numbers.Add(machine.Number)) throw new NetProtocolException("Machine listed twice");
        }
        if (welcome.Machine == 1 || !numbers.Contains(1) || !numbers.Contains(welcome.Machine))
            throw new NetProtocolException("Welcome without the host or this machine");
        var ids = new HashSet<int>();
        var perMachine = new Dictionary<int, int>();
        foreach (var player in welcome.Players)
        {
            var owner = NetLimits.MachineOf(player.Id);
            if (!numbers.Contains(owner) || owner == welcome.Machine || NetLimits.NumberOf(player.Id) == 0 || !ids.Add(player.Id))
                throw new NetProtocolException("Welcome with a foreign or repeated player");
            perMachine[owner] = perMachine.GetValueOrDefault(owner) + 1;
            if (perMachine[owner] > NetLimits.MaxLivePlayersPerMachine) throw new NetProtocolException("Too many players");
        }
    }

    /// <summary>Fills both tables from a checked welcome (its players pending as 100s) and starts the host connection.</summary>
    private void TakeWelcome(Welcome welcome, INetConnection connection, INetListener? migration)
    {
        _self = welcome.Machine;
        _secret = welcome.Secret;
        _listener = migration;
        _port = migration?.Port ?? 0;
        foreach (var machine in welcome.Machines) _machines[machine.Number] = new MachineEntry(machine);
        foreach (var player in welcome.Players)
        {
            _players[player.Id] = player.Name;
            _machines[NetLimits.MachineOf(player.Id)].Players.Add(player.Id);
            _known[player.Id] = new ProgramPlayer(player.Name, Local: false);
            _pending.Add(player.Id);
        }
        lock (_gate)
        {
            var link = new Link(this, connection, LinkState.Established, toHost: true, NextLinkName("host")) { Machine = 1 };
            _machines[1].Link = link;
            StartLink(link);
        }
    }

    /// <summary>A frame from the host. Throws <see cref="NetProtocolException"/> on a violation; false stops reading.</summary>
    private bool PeerOnFrame(Link link, Frame frame)
    {
        lock (_gate)
        {
            if (frame is Goodbye or Removed)
            {
                // The host sends nothing after these, so closing now loses nothing.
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
                    return true;
                case MachineLeft left:
                {
                    if (left.Number == _self || left.Number == 1 || !_machines.Remove(left.Number, out var machine))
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

    /// <summary>The host is gone: message 200, after what already waits (host migration replaces this for a host that
    /// left or died). Caller holds <see cref="_gate"/>.</summary>
    private void LoseHost()
    {
        if (_lost) return;
        _inbox.End(InboxRecord.Lost);   // first: a reader of Lost may drain at once and must find the 200
        _lost = true;
    }

    private void PeerLinkEnded(Link link)
    {
        lock (_gate)
        {
            _links.Remove(link);
            if (!_closing) LoseHost();
        }
    }
}
