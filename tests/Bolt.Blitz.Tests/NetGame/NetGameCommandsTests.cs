using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Bolt.Blitz.NetGame;
using static Bolt.Blitz.NetGameCommands;
using static Bolt.Blitz.Tests.NetGame.NetTestKit;

namespace Bolt.Blitz.Tests.NetGame;

/// <summary>
/// The 14 net game commands on <see cref="BlitzRuntime"/>s of one process, called as compiled code calls them, over TCP on
/// loopback. Every runtime's net game binds loopback on system-chosen ports and searches only the targets a test gives.
/// </summary>
[Collection(NetSessionsCollection.Name)]
public sealed class NetGameCommandsTests : IDisposable
{
    private readonly List<BlitzRuntime> _runtimes = [];

    /// <summary>A runtime whose net game uses the kit's options, searching nothing unless <paramref name="change"/> says.</summary>
    private BlitzRuntime Runtime(Action<NetGameOptions>? change = null, string input = "")
    {
        var host = new TestHost(input);
        var runtime = new BlitzRuntime(host, RunOptions(o =>
        {
            o.Start = NetGameStart.Search;
            o.SearchTargets = [];
            change?.Invoke(o);
        }, host));
        _runtimes.Add(runtime);
        return runtime;
    }

    public void Dispose()
    {
        foreach (var runtime in _runtimes) runtime.Dispose();
        AssertNoNetThreads();
    }

    private static NetSession SessionOf(BlitzRuntime runtime) => runtime.State<NetGameState>().Session ?? throw new InvalidOperationException("no game");

    private static TestHost HostOf(BlitzRuntime runtime) => (TestHost)runtime.Host;

    /// <summary>Where the game of <paramref name="runtime"/> answers searches.</summary>
    private static IPEndPoint SearchPoint(BlitzRuntime runtime) => new(IPAddress.Loopback, SessionOf(runtime).SearchPort);

    private static string At(int port) => "127.0.0.1:" + port;

    /// <summary>A runtime hosting <paramref name="name"/>.</summary>
    private BlitzRuntime Hosting(string name = "game")
    {
        var runtime = Runtime();
        Assert.Equal(2, HostNetGame(runtime, name));
        return runtime;
    }

    /// <summary>Calls RecvNetMsg until a message of <paramref name="type"/> (fails after 5 s); the messages read, as "type from to data".</summary>
    private static List<string> Until(BlitzRuntime runtime, int type)
    {
        var seen = new List<string>();
        NetTestKit.Until(() =>
        {
            while (RecvNetMsg(runtime) == 1)
            {
                seen.Add($"{NetMsgType(runtime)} {NetMsgFrom(runtime)} {NetMsgTo(runtime)} {NetMsgData(runtime)}");
                if (NetMsgType(runtime) == type) return true;
            }
            return false;
        }, what: $"message {type} (seen: {string.Join(" | ", seen)})");
        return seen;
    }

    private static void AssertNoMessage(BlitzRuntime runtime)
    {
        Assert.Equal(0, NetMsgType(runtime));
        Assert.Equal(-1, NetMsgFrom(runtime));
        Assert.Equal(0, NetMsgTo(runtime));
        Assert.Equal("", NetMsgData(runtime));
    }

    private static void AssertRaises(string message, Action command) =>
        Assert.Equal(message, Assert.Throws<BlitzRuntimeException>(command).Message);

    [Fact]
    public void Commands_before_a_game_raise_not_started()
    {
        var r = Runtime();
        const string NotStarted = "Multiplayer game not started";
        AssertRaises(NotStarted, () => CreateNetPlayer(r, "a"));
        AssertRaises(NotStarted, () => DeleteNetPlayer(r, 1));
        AssertRaises(NotStarted, () => SendNetMsg(r, 1, "a", 1));
        AssertRaises(NotStarted, () => RecvNetMsg(r));
        AssertNoMessage(r);
        Assert.Equal("<unknown>", NetPlayerName(r, 5));
        Assert.Equal("<all>", NetPlayerName(r, 0));
        Assert.Equal(0, NetPlayerLocal(r, 5));
        StopNetGame(r);   // nothing to stop: does nothing
        Assert.Null(r.State<NetGameState>().Session);
        AssertNoNetThreads();
    }

    [Fact]
    public void Starting_twice_raises_already_started()
    {
        const string Already = "Multiplayer game already started";
        var host = Hosting();
        var port = SessionOf(host).Port;
        void AllThreeRaise(BlitzRuntime r)
        {
            AssertRaises(Already, () => HostNetGame(r, "game"));
            AssertRaises(Already, () => JoinNetGame(r, "game", At(port)));
            AssertRaises(Already, () => StartNetGame(r));
        }
        AllThreeRaise(host);

        // A joiner cut off alone reads 200; the game stays started until StopNetGame.
        var joiner = Runtime();
        Assert.Equal(1, JoinNetGame(joiner, "game", At(port)));
        var me = CreateNetPlayer(joiner, "j");
        SessionOf(joiner).TestCutConnections();
        Assert.Equal("200 -1 0 ", Until(joiner, 200)[^1]);
        AllThreeRaise(joiner);
        Assert.Equal(0, SendNetMsg(joiner, 1, "x", me));
        Assert.Equal(0, RecvNetMsg(joiner));
        StopNetGame(joiner);
        Assert.Equal(1, JoinNetGame(joiner, "game", At(port)));
    }

    [Fact]
    public void Host_returns_2_join_returns_1_failure_returns_0()
    {
        var host = Hosting();
        var port = SessionOf(host).Port;
        Assert.Equal(1, JoinNetGame(Runtime(), "game", At(port)));

        var wrongName = Runtime();
        Assert.Equal(0, JoinNetGame(wrongName, "other", At(port)));
        Assert.Null(wrongName.State<NetGameState>().Session);
        Assert.Contains(HostOf(wrongName).DebugLines, line => line.Contains(nameof(RefuseReason.NameDiffers)));

        var nobody = Runtime();
        Assert.Equal(0, JoinNetGame(nobody, "game", At(LoopbackFreePort())));
        Assert.Equal(0, JoinNetGame(nobody, "game", "a:b"));
        Assert.Equal(0, JoinNetGame(nobody, "game", "127.0.0.1:0"));
        Assert.Null(nobody.State<NetGameState>().Session);

        // A failed start leaves nothing started: the same runtime may host.
        Assert.Equal(2, HostNetGame(nobody, "game2"));
    }

    [Fact]
    public void A_refusal_is_logged_only_in_debug_mode()
    {
        var host = Hosting();
        var release = Runtime();
        release.Debug = false;
        Assert.Equal(0, JoinNetGame(release, "other", At(SessionOf(host).Port)));
        Assert.Empty(HostOf(release).DebugLines);
    }

    [Fact]
    public void JoinNetGame_with_a_port_in_the_address_and_without()
    {
        var host = Hosting();
        var hostSession = SessionOf(host);
        Assert.NotEqual(hostSession.Port, hostSession.SearchPort);

        // Without a port: the address is asked on the ports from Port (here the host's search port), which answers with
        // its game port. Trying the game ports instead would find nothing there.
        var asking = Runtime(o => o.Port = hostSession.SearchPort);
        Assert.Equal(1, JoinNetGame(asking, "game", "127.0.0.1"));
        Assert.Equal(hostSession.GameId, SessionOf(asking).GameId);

        // With a port: straight to it, no search (which would take the 5 s search time).
        var straight = Runtime(o => o.SearchTime = TimeSpan.FromSeconds(5));
        var clock = Stopwatch.StartNew();
        Assert.Equal(1, JoinNetGame(straight, "game", " " + At(hostSession.Port) + " "));
        Assert.True(clock.ElapsedMilliseconds < 2500, $"took {clock.ElapsedMilliseconds} ms");

        // A host name is resolved.
        Assert.Equal(1, JoinNetGame(Runtime(), "game", "localhost:" + hostSession.Port));
    }

    [Fact]
    public void JoinNetGame_without_a_port_tries_the_game_ports_when_no_search_answers()
    {
        // Every search port of the range is taken by a silent socket, so the host has no answerer and Ask hears nothing.
        var (first, silent) = SilentUdpRange();
        try
        {
            var host = Runtime(o => o.Port = first);
            Assert.Equal(2, HostNetGame(host, "game"));
            Assert.Equal(0, SessionOf(host).SearchPort);
            var joiner = Runtime(o => o.Port = first);
            Assert.Equal(1, JoinNetGame(joiner, "game", "127.0.0.1"));
            Assert.Equal(SessionOf(host).GameId, SessionOf(joiner).GameId);
        }
        finally
        {
            foreach (var socket in silent) socket.Dispose();
        }
    }

    [Fact]
    public void JoinNetGame_with_an_empty_address_finds_the_game()
    {
        var host = Hosting();
        var joiner = Runtime(o => o.SearchTargets = [SearchPoint(host)]);
        Assert.Equal(1, JoinNetGame(joiner, "game", ""));
        Assert.Equal(SessionOf(host).GameId, SessionOf(joiner).GameId);

        var lonely = Runtime();
        Assert.Equal(0, JoinNetGame(lonely, "game", ""));
        Assert.Equal(0, JoinNetGame(lonely, "game", "  "));
        Assert.Null(lonely.State<NetGameState>().Session);

        // Only games of that name count.
        var other = Runtime(o => o.SearchTargets = [SearchPoint(host)]);
        Assert.Equal(0, JoinNetGame(other, "other", ""));
    }

    [Fact]
    public void StartNetGame_hosts_when_none_joins_when_one()
    {
        var first = Runtime();
        SystemCommands.AppTitle(first, "Tanks");
        Assert.Equal(2, StartNetGame(first));
        Assert.Equal("Tanks", SessionOf(first).GameName);

        var second = Runtime(o => o.SearchTargets = [SearchPoint(first)]);
        SystemCommands.AppTitle(second, "Tanks");
        Assert.Equal(1, StartNetGame(second));
        Assert.Equal(SessionOf(first).GameId, SessionOf(second).GameId);

        // Another name finds none and hosts its own game.
        var third = Runtime(o => o.SearchTargets = [SearchPoint(first)]);
        SystemCommands.AppTitle(third, "Planes");
        Assert.Equal(2, StartNetGame(third));
        Assert.NotEqual(SessionOf(first).GameId, SessionOf(third).GameId);

        // No AppTitle (a blank one counts as none) and no program file: the default name.
        var untitled = Runtime();
        SystemCommands.AppTitle(untitled, "  ");
        Assert.Equal(2, StartNetGame(untitled));
        Assert.Equal(NetLimits.DefaultGameName, SessionOf(untitled).GameName);
        Assert.Equal("Bolt", NetLimits.DefaultGameName);
    }

    [Fact]
    public void StartNetGame_with_several_games_asks_and_joins_the_chosen()
    {
        var a = Hosting("Tanks");
        var b = Hosting("Tanks");
        CreateNetPlayer(a, "pa");
        var targets = new List<IPEndPoint> { SearchPoint(a), SearchPoint(b) };
        var (low, high) = SessionOf(a).Port < SessionOf(b).Port ? (a, b) : (b, a);
        string Line(int n, BlitzRuntime r) => $"{n}: 127.0.0.1:{SessionOf(r).Port} ({(r == a ? "1 player" : "0 players")})";

        var chooser = Runtime(o => o.SearchTargets = targets, input: "2");
        SystemCommands.AppTitle(chooser, "Tanks");
        Assert.Equal(1, StartNetGame(chooser));
        Assert.Equal(SessionOf(high).GameId, SessionOf(chooser).GameId);
        Assert.Equal($"Network games named \"Tanks\":\n{Line(1, low)}\n{Line(2, high)}\nGame number: 2\n", HostOf(chooser).Output.ToString());

        var refuser = Runtime(o => o.SearchTargets = targets, input: "x\n\n3\n0\n 1 ");
        SystemCommands.AppTitle(refuser, "Tanks");
        for (var i = 0; i < 4; i++) Assert.Equal(0, StartNetGame(refuser));
        Assert.Null(refuser.State<NetGameState>().Session);
        Assert.Equal(1, StartNetGame(refuser));   // " 1 " trimmed
        Assert.Equal(SessionOf(low).GameId, SessionOf(refuser).GameId);
    }

    [Fact]
    public void Several_games_at_different_addresses_are_listed_without_ports()
    {
        var games = new List<FoundGame>
        {
            new(IPAddress.Parse("192.168.1.20"), 47700, 2, [1]),
            new(IPAddress.Parse("192.168.1.37"), 47700, 1, [2]),
        };
        var host = new TestHost("");
        Assert.Throws<BlitzRuntimeException>(() => Choose(host, "Tanks", games));   // the script has no answer
        Assert.Equal("Network games named \"Tanks\":\n1: 192.168.1.20 (2 players)\n2: 192.168.1.37 (1 player)\nGame number: ",
            host.Output.ToString());
    }

    [Fact]
    public void StartNetGame_follows_the_options_Host_and_Join()
    {
        // Host: no search, even with a long search time and a game of that name to find.
        var existing = Hosting("Tanks");
        var host = Runtime(o =>
        {
            o.Start = NetGameStart.Host;
            o.SearchTime = TimeSpan.FromSeconds(5);
            o.SearchTargets = [SearchPoint(existing)];
        });
        SystemCommands.AppTitle(host, "Tanks");
        var clock = Stopwatch.StartNew();
        Assert.Equal(2, StartNetGame(host));
        Assert.True(clock.ElapsedMilliseconds < 2500, $"took {clock.ElapsedMilliseconds} ms");

        var joiner = Runtime(o =>
        {
            o.Start = NetGameStart.Join;
            o.JoinAddress = At(SessionOf(host).Port);
        });
        SystemCommands.AppTitle(joiner, "Tanks");
        Assert.Equal(1, StartNetGame(joiner));
        Assert.Equal(SessionOf(host).GameId, SessionOf(joiner).GameId);

        var wrong = Runtime(o =>
        {
            o.Start = NetGameStart.Join;
            o.JoinAddress = "a:b";
        });
        Assert.Equal(0, StartNetGame(wrong));
    }

    [Fact]
    public void The_whole_message_path_through_commands()
    {
        var a = Hosting();
        var b = Runtime();
        Assert.Equal(1, JoinNetGame(b, "game", At(SessionOf(a).Port)));
        var anna = CreateNetPlayer(a, "anna");
        var bob = CreateNetPlayer(b, "bob");
        Assert.NotEqual(0, anna);
        Assert.NotEqual(0, bob);
        Assert.Equal(1, NetPlayerLocal(a, anna));
        Assert.Equal("anna", NetPlayerName(a, anna));

        Assert.Equal($"100 {anna} 0 ", Until(b, 100)[^1]);
        Assert.Equal("anna", NetPlayerName(b, anna));
        Assert.Equal(0, NetPlayerLocal(b, anna));
        Assert.Equal(1, NetPlayerLocal(b, bob));
        Assert.Equal("<all>", NetPlayerName(b, 0));
        Assert.Equal("<unknown>", NetPlayerName(b, 12345));
        Assert.Equal($"100 {bob} 0 ", Until(a, 100)[^1]);

        Assert.Equal(1, SendNetMsg(a, 7, "hello", anna));   // to 0, reliable 1 by default
        Assert.Equal(1, SendNetMsg(a, 200, "typed", anna, bob, 0));
        Assert.Equal(0, SendNetMsg(a, 7, "x", bob));        // bob is not local to a
        Until(b, 7);
        Assert.Equal(7, NetMsgType(b));
        Assert.Equal(anna, NetMsgFrom(b));
        Assert.Equal(0, NetMsgTo(b));
        Assert.Equal("hello", NetMsgData(b));
        Assert.Equal($"-56 {anna} {bob} typed", Until(b, -56)[^1]);

        // Nothing waiting: 0, and the current message is reset.
        Assert.Equal(0, RecvNetMsg(b));
        AssertNoMessage(b);

        DeleteNetPlayer(a, anna);
        Assert.Equal($"101 {anna} 0 ", Until(b, 101)[^1]);
        Assert.Equal("<unknown>", NetPlayerName(b, anna));
    }

    [Fact]
    public void Odd_strings_round_trip()
    {
        var a = Hosting();
        var b = Runtime();
        Assert.Equal(1, JoinNetGame(b, "game", At(SessionOf(a).Port)));
        var nameless = CreateNetPlayer(a, "");
        Assert.NotEqual(0, nameless);
        CreateNetPlayer(b, "b");
        Until(b, 100);
        Assert.Equal("", NetPlayerName(b, nameless));

        string Through(string data)
        {
            Assert.Equal(1, SendNetMsg(a, 1, data, nameless));
            Until(b, 1);
            return NetMsgData(b);
        }
        Assert.Equal("", Through(""));
        Assert.Equal("a\0b", Through("a\0b"));
        Assert.Equal("?xÿ", Through("Жxÿ"));
    }

    [Fact]
    public void StopNetGame_then_HostNetGame_again_works_and_the_run_end_stops_the_game()
    {
        var r = Hosting();
        var first = SessionOf(r).Port;
        StopNetGame(r);
        Assert.Null(r.State<NetGameState>().Session);
        Assert.Equal(2, HostNetGame(r, "game"));
        var second = SessionOf(r).Port;
        CreateNetPlayer(r, "p");

        var joiner = Runtime();
        Assert.Equal(1, JoinNetGame(joiner, "game", At(second)));
        joiner.Dispose();
        r.Dispose();
        AssertNoNetThreads();
        foreach (var port in new[] { first, second })
        {
            var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();   // throws if the port is still taken
            listener.Stop();
        }
    }

    /// <summary>A port free on loopback just now.</summary>
    private static int LoopbackFreePort()
    {
        using var probe = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        probe.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)probe.LocalEndPoint!).Port;
    }

    /// <summary>A first port whose TCP port is free and whose <see cref="NetLimits.PortCount"/> UDP ports are held by sockets
    /// that never answer.</summary>
    private static (int First, List<Socket> Sockets) SilentUdpRange()
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            var first = LoopbackFreePort();
            if (first + NetLimits.PortCount - 1 > IPEndPoint.MaxPort) continue;
            var sockets = new List<Socket>();
            try
            {
                for (var port = first; port < first + NetLimits.PortCount; port++)
                {
                    var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                    sockets.Add(socket);
                    socket.Bind(new IPEndPoint(IPAddress.Loopback, port));
                }
                return (first, sockets);
            }
            catch (SocketException)
            {
                foreach (var socket in sockets) socket.Dispose();
            }
        }
        throw new InvalidOperationException("no free range of UDP ports");
    }
}
