using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Bolt.Blitz.NetGame;

/// <summary>The host's side: listening, welcoming joiners, relaying, and checking every frame a joiner sends.</summary>
internal sealed partial class NetSession
{
    /// <summary>
    /// Hosts a game named <paramref name="gameName"/> on <see cref="NetGameOptions.Port"/> or one of the next ports
    /// (only the system-chosen one when it is 0). Null when the name is too long or no port can be bound.
    /// </summary>
    public static NetSession? Host(string gameName, NetGameOptions options, INetTransport transport)
    {
        if (Encoding.Latin1.GetByteCount(gameName) > NetLimits.MaxNameBytes) return null;
        if (options.Port is < 0 or > IPEndPoint.MaxPort) return null;
        INetListener? listener = null;
        var last = options.Port == 0 ? 0 : Math.Min(options.Port + NetLimits.PortCount - 1, IPEndPoint.MaxPort);
        for (var port = options.Port; listener is null && port <= last; port++) listener = transport.Listen(options.BindAddress, port);
        if (listener is null) return null;

        var session = new NetSession(gameName, RandomNumberGenerator.GetBytes(NetLimits.GameIdBytes), isHost: true, options);
        session._self = 1;
        session._secret = RandomNumberGenerator.GetBytes(NetLimits.SecretBytes);
        session._machines[1] = new MachineEntry(new MachineInfo(1, AddressBytes(options.BindAddress), listener.Port, SHA256.HashData(session._secret)));
        session._listener = listener;
        session._port = listener.Port;
        lock (session._gate)
        {
            var accept = NetThreads.Create($"accept {listener.Port}", session.AcceptLoop);
            session._threads.Add(accept);
            NetThreads.Start(accept);
        }
        return session;
    }

    /// <summary>The bytes of an address as the machine list carries them (IPv4-mapped addresses as IPv4).</summary>
    private static byte[] AddressBytes(IPAddress address) =>
        (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).GetAddressBytes();

    /// <summary>
    /// Accepts connections until the listener closes. At most <see cref="NetLimits.MaxPendingConnections"/> may be open
    /// without having been welcomed: waiting for their hello (each for <see cref="NetGameOptions.ConnectTimeout"/> at most)
    /// or refused and finishing (each for <see cref="NetGameOptions.StopFlush"/> at most). Further ones are closed at once.
    /// </summary>
    private void AcceptLoop()
    {
        try
        {
            while (_listener!.Accept() is { } connection)
            {
                lock (_gate)
                {
                    if (_closing)
                    {
                        connection.Dispose();
                        return;
                    }
                    if (_links.Count(l => l.Machine == 0) >= NetLimits.MaxPendingConnections)
                    {
                        connection.Dispose();
                        continue;
                    }
                    StartLink(new Link(this, connection, LinkState.Pending, toHost: false, NextLinkName("joiner")));
                }
            }
        }
        finally
        {
            // Normally closed already; after an unexpected exception it must not stay bound with nobody accepting.
            _listener!.Dispose();
        }
    }

    /// <summary>A frame from a joiner. Throws <see cref="NetProtocolException"/> on a violation; false stops reading.</summary>
    private bool HostOnFrame(Link link, Frame frame)
    {
        lock (_gate)
        {
            // Leaving, or this conversation is over: read on until the other side closes, and ignore what comes.
            if (_closing || link.State == LinkState.Finishing) return true;
            if (link.State == LinkState.Pending)
            {
                if (frame is not Hello hello) throw new NetProtocolException("Expected a hello");
                Welcome(link, hello);
                return true;
            }
            var machine = _machines[link.Machine];
            switch (frame)
            {
                case Ping:
                    return true;
                case Goodbye:
                    link.SendLast(GoodbyeFrame);   // the answer tells the joiner its goodbye was read
                    MachineLeaves(link);
                    return true;
                case PlayerCreated created:
                    var n = NetLimits.NumberOf(created.Id);
                    if (NetLimits.MachineOf(created.Id) != link.Machine || n <= machine.LastN)
                        throw new NetProtocolException("Player id outside the machine's block or reused");
                    if (machine.Players.Count >= NetLimits.MaxLivePlayersPerMachine)
                        throw new NetProtocolException("Too many players");
                    machine.LastN = n;
                    machine.Players.Add(created.Id);
                    _players[created.Id] = created.Name;
                    Deliver(InboxRecord.Created(created.Id, created.Name));
                    Spread(FrameCodec.Write(created), link.Machine);
                    return true;
                case PlayerDeleted deleted:
                    if (!machine.Players.Remove(deleted.Id)) throw new NetProtocolException("Deleted a player the machine does not have");
                    _players.Remove(deleted.Id);
                    Deliver(InboxRecord.Deleted(deleted.Id));
                    Spread(FrameCodec.Write(deleted), link.Machine);
                    return true;
                case Message message:
                    if (!machine.Players.Contains(message.From)) throw new NetProtocolException("Message from a player the machine does not have");
                    Relay(message, link.Machine);
                    return true;
                default:
                    throw new NetProtocolException("Frame a joiner may not send");
            }
        }
    }

    /// <summary>Answers a hello: a refusal (then the conversation ends) or a welcome and a place in the game. Caller holds <see cref="_gate"/>.</summary>
    private void Welcome(Link link, Hello hello)
    {
        RefuseReason? refuse =
            hello.Version != NetLimits.ProtocolVersion ? RefuseReason.VersionDiffers
            : hello.GameName != GameName ? RefuseReason.NameDiffers
            : _machines.Count >= NetLimits.MaxMachines || _nextMachine > NetLimits.MaxMachineNumber ? RefuseReason.GameFull
            : null;
        if (refuse is { } reason)
        {
            link.SendLast(FrameCodec.Write(new Refuse(reason)));
            return;
        }
        var number = _nextMachine++;
        var secret = RandomNumberGenerator.GetBytes(NetLimits.SecretBytes);
        var info = new MachineInfo(number, AddressBytes(link.RemoteAddress), hello.MigrationPort, SHA256.HashData(secret));
        _machines[number] = new MachineEntry(info) { Link = link };
        link.Machine = number;
        var welcome = new Welcome(number, secret, _gameId,
            [.. _machines.Values.Select(m => m.Info)],
            [.. _players.OrderBy(p => p.Key).Select(p => new PlayerInfo(p.Key, p.Value))]);
        link.Send(FrameCodec.Write(welcome));
        link.State = LinkState.Established;
        Spread(FrameCodec.Write(new MachineJoined(info)), number);
    }

    /// <summary>
    /// Hands a message on: to everyone but the sending machine for <c>to</c> 0, else to the machine that owns <c>to</c>;
    /// this machine keeps a copy when it is addressed and has a local player. Caller holds <see cref="_gate"/>.
    /// </summary>
    private void Relay(Message message, int fromMachine)
    {
        if (message.To == 0)
        {
            if (fromMachine != _self && _machines[_self].Players.Count > 0) Deliver(InboxRecord.Of(message), message.Reliable);
            Spread(FrameCodec.Write(message), fromMachine, message.Reliable);
            return;
        }
        if (!_players.ContainsKey(message.To)) return;   // deleted meanwhile
        var owner = NetLimits.MachineOf(message.To);
        if (owner == fromMachine) return;
        if (owner == _self) Deliver(InboxRecord.Of(message), message.Reliable);
        else if (_machines.TryGetValue(owner, out var machine) && machine.Link is { State: LinkState.Established } link)
            SendTo(link, FrameCodec.Write(message), message.Reliable);
    }

    /// <summary>A joiner left or was lost: 101 here for its players, and the others are told. Caller holds <see cref="_gate"/>.</summary>
    private void MachineLeaves(Link link)
    {
        if (link.Left || link.Machine == 0) return;
        link.Left = true;
        if (!_machines.Remove(link.Machine, out var machine)) return;
        foreach (var id in machine.Players)
        {
            _players.Remove(id);
            Deliver(InboxRecord.Deleted(id));
        }
        Spread(FrameCodec.Write(new MachineLeft(link.Machine)), link.Machine);
    }

    private void HostLinkEnded(Link link)
    {
        lock (_gate)
        {
            _links.Remove(link);
            if (!_closing) MachineLeaves(link);
        }
    }
}
