using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace Bolt.Blitz.NetGame;

/// <summary>A game a search found: where its host answered from, its TCP game port, its player count and its id.</summary>
internal readonly record struct FoundGame(IPAddress Address, int Port, int Players, byte[] GameId);

/// <summary>The kind byte of a search datagram.</summary>
internal enum SearchKind : byte { Query = 1, Answer = 2 }

/// <summary>
/// Finding hosted games of a name on the local network over UDP (not behind the transport seam). A query is mark,
/// version, kind, name and zero padding to the size of an answer; an answer is mark, version, kind, name, game id, TCP
/// port and player count. Datagrams come from anyone: both are parsed with full checks and anything else is ignored.
/// </summary>
internal static class GameSearch
{
    /// <summary>A host answers at most this many queries a second, so the search cannot be used to flood a third party.</summary>
    public const int MaxAnswersPerSecond = 20;

    /// <summary>Game id, TCP port and players: the tail of an answer, and the length of a query's zero padding.</summary>
    private const int TailBytes = NetLimits.GameIdBytes + 2 + 2;

    /// <summary>Mark, version, kind and the name's length byte.</summary>
    private const int HeadBytes = 4 + 2 + 1 + 1;

    /// <summary>Most players an answer may claim: every machine full.</summary>
    private const int MaxPlayers = NetLimits.MaxMachines * NetLimits.MaxLivePlayersPerMachine;

    /// <summary>
    /// Sends the query to the targets (<see cref="NetGameOptions.SearchTargets"/>, or the broadcast address of every up IPv4
    /// interface plus loopback on <see cref="NetLimits.PortCount"/> ports from <see cref="NetGameOptions.Port"/>) and
    /// collects answers for <see cref="NetGameOptions.SearchTime"/>, however many arrive. One entry per game id (the
    /// loopback address when one answered, else the first), at most <see cref="NetLimits.MaxFoundGames"/>, ordered by
    /// address bytes then port.
    /// </summary>
    public static IReadOnlyList<FoundGame> Find(string gameName, NetGameOptions options)
    {
        if (!TryQuery(gameName, out var query)) return [];
        var broadcast = options.SearchTargets is null;
        var targets = broadcast ? BroadcastTargets(options) : [.. options.SearchTargets!];
        var found = new List<FoundGame>();
        using (var socket = OpenSocket(options.BindAddress, broadcast))
        {
            if (socket is null) return [];
            SendAll(socket, query, targets);
            Collect(socket, gameName, options.SearchTime, null, answer =>
            {
                var index = found.FindIndex(f => f.GameId.AsSpan().SequenceEqual(answer.GameId));
                if (index < 0)
                {
                    if (found.Count < NetLimits.MaxFoundGames) found.Add(answer);
                }
                else if (!IPAddress.IsLoopback(found[index].Address) && IPAddress.IsLoopback(answer.Address)) found[index] = answer;
                return false;
            });
        }
        found.Sort(static (a, b) =>
        {
            var x = a.Address.GetAddressBytes();
            var y = b.Address.GetAddressBytes();
            var order = x.Length != y.Length ? x.Length.CompareTo(y.Length) : x.AsSpan().SequenceCompareTo(y);
            return order != 0 ? order : a.Port.CompareTo(b.Port);
        });
        return found;
    }

    /// <summary>
    /// Sends the query to one address (on <paramref name="port"/> when given, else <see cref="NetLimits.PortCount"/> ports
    /// from <see cref="NetGameOptions.Port"/>); the first answer from that address wins. Null when none arrives in
    /// <see cref="NetGameOptions.SearchTime"/>.
    /// </summary>
    public static FoundGame? Ask(string gameName, IPAddress address, int? port, NetGameOptions options)
    {
        if (!TryQuery(gameName, out var query)) return null;
        address = Plain(address);
        IPEndPoint[] targets = port is { } only
            ? only is > 0 and <= IPEndPoint.MaxPort ? [new IPEndPoint(address, only)] : []
            : [.. Ports(options.Port).Select(p => new IPEndPoint(address, p))];
        if (targets.Length == 0) return null;
        using var socket = OpenSocket(options.BindAddress, broadcast: false);
        if (socket is null) return null;
        SendAll(socket, query, targets);
        FoundGame? first = null;
        Collect(socket, gameName, options.SearchTime, address, answer =>
        {
            first = answer;
            return true;
        });
        return first;
    }

    /// <summary>
    /// Splits a join address: <c>1.2.3.4</c>, <c>1.2.3.4:47701</c>, <c>name</c>, <c>name:47701</c>, <c>[::1]:47701</c>,
    /// <c>[::1]</c> or a bare IPv6 address; surrounding whitespace is ignored. False for an empty host, whitespace inside,
    /// and a port that is not 1 to 65535.
    /// </summary>
    public static bool TryParseAddress(string text, out string host, out int? port)
    {
        host = "";
        port = null;
        text = text.Trim();
        if (text.Any(char.IsWhiteSpace)) return false;
        string portText;
        if (text.StartsWith('['))
        {
            var close = text.IndexOf(']');
            if (close < 0) return false;
            host = text[1..close];
            var rest = text[(close + 1)..];
            if (rest.Length == 0) return host.Length > 0;
            if (rest[0] != ':') return false;
            portText = rest[1..];
        }
        else if (text.Count(c => c == ':') > 1)
        {
            // A bare IPv6 address carries no port.
            if (!IPAddress.TryParse(text, out _)) return false;
            host = text;
            return true;
        }
        else
        {
            var colon = text.IndexOf(':');
            if (colon < 0)
            {
                host = text;
                return host.Length > 0;
            }
            host = text[..colon];
            portText = text[(colon + 1)..];
        }
        if (host.Length == 0 || !int.TryParse(portText, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            || value is < 1 or > IPEndPoint.MaxPort)
        {
            host = "";
            return false;
        }
        port = value;
        return true;
    }

    /// <summary>The directed broadcast address of an IPv4 network: the address with every bit outside the mask set.</summary>
    internal static IPAddress BroadcastOf(IPAddress address, IPAddress mask)
    {
        var bytes = address.GetAddressBytes();
        var maskBytes = mask.GetAddressBytes();
        for (var i = 0; i < bytes.Length; i++) bytes[i] |= (byte)~maskBytes[i];
        return new IPAddress(bytes);
    }

    /// <summary>A query for <paramref name="gameName"/> (tests send other versions).</summary>
    internal static byte[] Query(string gameName, ushort version = NetLimits.ProtocolVersion) =>
        Encode(SearchKind.Query, gameName, version, new byte[TailBytes]);

    /// <summary>An answer as a host sends it (tests send malformed ones).</summary>
    internal static byte[] Answer(string gameName, byte[] gameId, int port, int players, ushort version = NetLimits.ProtocolVersion)
    {
        var tail = new byte[TailBytes];
        gameId.AsSpan(0, NetLimits.GameIdBytes).CopyTo(tail);
        BinaryPrimitives.WriteUInt16LittleEndian(tail.AsSpan(NetLimits.GameIdBytes), (ushort)port);
        BinaryPrimitives.WriteUInt16LittleEndian(tail.AsSpan(NetLimits.GameIdBytes + 2), (ushort)Math.Min(players, ushort.MaxValue));
        return Encode(SearchKind.Answer, gameName, version, tail);
    }

    /// <summary>
    /// The name a datagram of <paramref name="kind"/> and this protocol version carries, and its 12-byte tail; false for
    /// anything else (wrong length, mark, version or kind, a name longer than the limit).
    /// </summary>
    internal static bool TryParse(ReadOnlySpan<byte> datagram, SearchKind kind, out string gameName, out ReadOnlySpan<byte> tail)
    {
        gameName = "";
        tail = default;
        if (datagram.Length < HeadBytes + TailBytes) return false;
        if (BinaryPrimitives.ReadUInt32LittleEndian(datagram) != NetLimits.Mark) return false;
        if (BinaryPrimitives.ReadUInt16LittleEndian(datagram[4..]) != NetLimits.ProtocolVersion) return false;
        if (datagram[6] != (byte)kind) return false;
        var length = datagram[7];
        if (length > NetLimits.MaxNameBytes || datagram.Length != HeadBytes + length + TailBytes) return false;
        gameName = Encoding.Latin1.GetString(datagram.Slice(HeadBytes, length));
        tail = datagram[(HeadBytes + length)..];
        return true;
    }

    /// <summary>A UDP socket bound to <paramref name="bind"/> on <paramref name="port"/>; null when the port is taken or
    /// the address cannot be bound.</summary>
    internal static Socket? OpenSocket(IPAddress bind, bool broadcast, int port = 0)
    {
        var socket = new Socket(bind.AddressFamily, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            if (OperatingSystem.IsWindows())
            {
                // Otherwise an ICMP "port unreachable" for an earlier send fails the next receive with a reset.
                const int SioUdpConnReset = unchecked((int)0x9800000C);
                socket.IOControl(SioUdpConnReset, [0, 0, 0, 0], null);
            }
            socket.EnableBroadcast = broadcast;
            socket.Bind(new IPEndPoint(bind, port));
            return socket;
        }
        catch (SocketException)
        {
            socket.Dispose();
            return null;
        }
    }

    /// <summary>The ports a search or answerer tries from <paramref name="first"/>: none for 0.</summary>
    internal static IEnumerable<int> Ports(int first) =>
        first is < 1 or > IPEndPoint.MaxPort ? [] : Enumerable.Range(first, Math.Min(NetLimits.PortCount, IPEndPoint.MaxPort - first + 1));

    /// <summary>IPv4-mapped addresses as IPv4, so they compare, sort and print as the plain address.</summary>
    internal static IPAddress Plain(IPAddress address) => address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;

    private static bool TryQuery(string gameName, out byte[] query)
    {
        query = [];
        if (Encoding.Latin1.GetByteCount(gameName) > NetLimits.MaxNameBytes) return false;
        query = Query(gameName);
        return true;
    }

    private static byte[] Encode(SearchKind kind, string gameName, ushort version, byte[] tail)
    {
        var name = Encoding.Latin1.GetBytes(gameName);
        var datagram = new byte[HeadBytes + name.Length + tail.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(datagram, NetLimits.Mark);
        BinaryPrimitives.WriteUInt16LittleEndian(datagram.AsSpan(4), version);
        datagram[6] = (byte)kind;
        datagram[7] = checked((byte)name.Length);
        name.CopyTo(datagram, HeadBytes);
        tail.CopyTo(datagram, HeadBytes + name.Length);
        return datagram;
    }

    /// <summary>Every target of a search without <see cref="NetGameOptions.SearchTargets"/>: the directed broadcast address
    /// of every IPv4 interface a search uses (<see cref="Searchable"/>), and loopback, on each port.</summary>
    private static List<IPEndPoint> BroadcastTargets(NetGameOptions options)
    {
        var addresses = new List<IPAddress> { IPAddress.Loopback };
        NetworkInterface[] interfaces;
        try
        {
            interfaces = NetworkInterface.GetAllNetworkInterfaces();
        }
        catch (Exception e) when (e is NetworkInformationException or PlatformNotSupportedException or SocketException)
        {
            interfaces = [];   // interfaces could not be listed: loopback only
        }
        foreach (var nic in interfaces)
        {
            try
            {
                if (!Searchable(nic.OperationalStatus, nic.NetworkInterfaceType)) continue;
                foreach (var unicast in nic.GetIPProperties().UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(unicast.Address)) continue;
                    if (unicast.IPv4Mask is not { } mask || mask.Equals(IPAddress.Any)) continue;
                    addresses.Add(BroadcastOf(unicast.Address, mask));
                }
            }
            catch (Exception e) when (e is NetworkInformationException or PlatformNotSupportedException or SocketException)
            {
                // This interface could not be read; the others still count.
            }
        }
        return [.. addresses.Distinct().SelectMany(a => Ports(options.Port).Select(p => new IPEndPoint(a, p)))];
    }

    /// <summary>Whether a search broadcasts on an interface: one that is up, or whose state is unknown (some Linux and
    /// macOS interfaces report that while working), and not a loopback or tunnel interface.</summary>
    internal static bool Searchable(OperationalStatus status, NetworkInterfaceType type) =>
        status is OperationalStatus.Up or OperationalStatus.Unknown && type is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel);

    private static void SendAll(Socket socket, byte[] datagram, IEnumerable<IPEndPoint> targets)
    {
        foreach (var target in targets)
        {
            if (target.AddressFamily != socket.AddressFamily) continue;
            try
            {
                socket.SendTo(datagram, target);
            }
            catch (SocketException)
            {
                // An unreachable network or a refused broadcast: the other targets still count.
            }
        }
    }

    /// <summary>
    /// Receives until <paramref name="time"/> has passed or <paramref name="take"/> returns true, handing it every valid
    /// answer for <paramref name="gameName"/> (from <paramref name="from"/> only, when given). The deadline is fixed at the
    /// start, so a flood of datagrams cannot extend it.
    /// </summary>
    private static void Collect(Socket socket, string gameName, TimeSpan time, IPAddress? from, Func<FoundGame, bool> take)
    {
        var buffer = new byte[NetLimits.SearchBufferBytes];
        var clock = Stopwatch.StartNew();
        EndPoint sender = new IPEndPoint(socket.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, 0);
        while (true)
        {
            var left = time - clock.Elapsed;
            if (left <= TimeSpan.Zero) return;
            if (!socket.Poll(left, SelectMode.SelectRead)) return;
            int count;
            try
            {
                count = socket.ReceiveFrom(buffer, ref sender);
            }
            catch (SocketException)
            {
                continue;   // a datagram larger than the buffer, or a reset: not an answer
            }
            if (sender is not IPEndPoint endpoint || !TryReadAnswer(buffer.AsSpan(0, count), gameName, Plain(endpoint.Address), out var answer)) continue;
            if (from is not null && !answer.Address.Equals(from)) continue;
            if (take(answer)) return;
        }
    }

    private static bool TryReadAnswer(ReadOnlySpan<byte> datagram, string gameName, IPAddress address, out FoundGame answer)
    {
        answer = default;
        if (!TryParse(datagram, SearchKind.Answer, out var name, out var tail) || !FrameCodec.SameName(name, gameName)) return false;
        var port = BinaryPrimitives.ReadUInt16LittleEndian(tail[NetLimits.GameIdBytes..]);
        var players = BinaryPrimitives.ReadUInt16LittleEndian(tail[(NetLimits.GameIdBytes + 2)..]);
        if (port == 0 || players > MaxPlayers) return false;
        answer = new FoundGame(address, port, players, tail[..NetLimits.GameIdBytes].ToArray());
        return true;
    }
}

/// <summary>
/// Answers searches for a hosting <see cref="NetSession"/>: a UDP socket and one thread (named with
/// <see cref="NetLimits.ThreadPrefix"/>) that answers each valid query for the session's game name and this protocol
/// version with the game id, the session's TCP port and its player count, at most
/// <see cref="GameSearch.MaxAnswersPerSecond"/> a second. Everything else is ignored. <see cref="Close"/> only closes the
/// socket (callable under the session's lock); <see cref="Dispose"/> also joins the thread.
/// </summary>
internal sealed class SearchAnswerer : IDisposable
{
    /// <summary>The length of the window <see cref="GameSearch.MaxAnswersPerSecond"/> counts over.</summary>
    private const long SecondMilliseconds = 1000;

    /// <summary>How long one wait for a datagram lasts before the closed flag is looked at again.</summary>
    private const int PollMicroseconds = 50_000;

    private readonly NetSession _session;
    private readonly Socket _socket;
    private readonly Thread _thread;
    private volatile bool _closed;

    private SearchAnswerer(NetSession session, Socket socket)
    {
        _session = session;
        _socket = socket;
        Port = ((IPEndPoint)socket.LocalEndPoint!).Port;
        _thread = NetThreads.Create($"search {Port}", AnswerLoop);
    }

    /// <summary>The UDP port it answers on.</summary>
    public int Port { get; }

    /// <summary>
    /// Answers on <paramref name="preferredPort"/>, or when that is taken the first free of the
    /// <see cref="NetLimits.PortCount"/> ports from <see cref="NetGameOptions.Port"/>; port 0 (system-chosen) when that is 0.
    /// Null when none binds: the game still runs, it is just not found by searches.
    /// </summary>
    public static SearchAnswerer? Start(NetSession session, IPAddress bind, int preferredPort, NetGameOptions options)
    {
        IEnumerable<int> ports = options.Port == 0 ? [0] : GameSearch.Ports(preferredPort).Take(1).Concat(GameSearch.Ports(options.Port)).Distinct();
        foreach (var port in ports)
        {
            if (GameSearch.OpenSocket(bind, options.SearchTargets is null, port) is not { } socket) continue;
            var answerer = new SearchAnswerer(session, socket);
            NetThreads.Start(answerer._thread);
            return answerer;
        }
        return null;
    }

    /// <summary>Closes the socket, which ends the thread soon; does not wait.</summary>
    public void Close()
    {
        _closed = true;
        _socket.Dispose();
    }

    /// <summary>Closes the socket and waits for the thread (never call under the session's lock: the thread takes it).</summary>
    public void Dispose()
    {
        Close();
        if (Thread.CurrentThread != _thread && (_thread.ThreadState & System.Threading.ThreadState.Unstarted) == 0)
            _thread.Join(NetLimits.ThreadJoinMilliseconds);
    }

    private void AnswerLoop()
    {
        var buffer = new byte[NetLimits.SearchBufferBytes];
        var gameId = _session.GameId;
        EndPoint sender = new IPEndPoint(_socket.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, 0);
        long secondStarted = 0;
        var answered = 0;
        while (!_closed)
        {
            int count;
            try
            {
                // Closing a socket does not reliably wake a blocked receive on every OS, so wait in short slices.
                if (!_socket.Poll(PollMicroseconds, SelectMode.SelectRead)) continue;
                count = _socket.ReceiveFrom(buffer, ref sender);
            }
            catch (SocketException e) when (!_closed && e.SocketErrorCode is SocketError.MessageSize or SocketError.ConnectionReset)
            {
                continue;   // a datagram larger than the buffer, or a reset from an earlier answer: the next may be fine
            }
            catch (Exception e) when (e is SocketException or ObjectDisposedException)
            {
                if (_closed) return;
                Thread.Sleep(PollMicroseconds / 1000);   // a failing socket: retry, but never spin
                continue;
            }
            if (!GameSearch.TryParse(buffer.AsSpan(0, count), SearchKind.Query, out var name, out var padding)) continue;
            if (padding.ContainsAnyExcept((byte)0) || !FrameCodec.SameName(name, _session.GameName)) continue;
            var now = Environment.TickCount64;
            if (now - secondStarted >= SecondMilliseconds)
            {
                secondStarted = now;
                answered = 0;
            }
            if (answered >= GameSearch.MaxAnswersPerSecond) continue;
            answered++;
            var answer = GameSearch.Answer(_session.GameName, gameId, _session.Port, _session.PlayerCount);
            try
            {
                _socket.SendTo(answer, sender);
            }
            catch (Exception e) when (e is SocketException or ObjectDisposedException)
            {
                if (_closed) return;
            }
        }
    }
}
