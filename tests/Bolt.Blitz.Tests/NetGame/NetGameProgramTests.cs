using System.Net;
using System.Net.Sockets;
using Bolt.Blitz.Tests.Conformance;
using static Bolt.Blitz.NetGameCommands;
using static Bolt.Blitz.Tests.NetGame.NetTestKit;

namespace Bolt.Blitz.Tests.NetGame;

/// <summary>
/// The net game commands from compiled Blitz programs. Programs share static slots, so these tests are in
/// <see cref="BlitzProgramsCollection"/>, not <see cref="NetSessionsCollection"/>: that collection runs with nothing in
/// parallel (DisableParallelization), so no other test's net threads exist while these run and the kit's process-wide
/// <see cref="AssertNoNetThreads"/> holds here too. Only one program runs at a time per process, so the other machine of
/// a game is a runtime driven by the test through the same commands.
/// </summary>
[Collection(BlitzProgramsCollection.Name)]
public sealed class NetGameProgramTests : IDisposable
{
    private readonly List<BlitzRuntime> _runtimes = [];

    public NetGameProgramTests() => AssertNoNetThreads();

    public void Dispose()
    {
        foreach (var runtime in _runtimes) runtime.Dispose();
        AssertNoNetThreads();
    }

    /// <summary>A host whose Delay waits for real, so the other machine's messages arrive meanwhile.</summary>
    private static TestHost RealTimeHost()
    {
        var host = new TestHost();
        host.Delayed += milliseconds => Thread.Sleep(Math.Max(0, milliseconds));
        return host;
    }

    /// <summary>A runtime driven by the test, with the kit's options changed by <paramref name="change"/>.</summary>
    private BlitzRuntime Runtime(Action<NetGameOptions>? change = null)
    {
        var host = new TestHost();
        var runtime = new BlitzRuntime(host, RunOptions(change, host));
        _runtimes.Add(runtime);
        return runtime;
    }

    /// <summary>Runs <paramref name="source"/> as <paramref name="file"/> on <paramref name="host"/>; what it printed.</summary>
    private static string RunProgram(string file, string source, TestHost host, Action<NetGameOptions>? change = null)
    {
        BlitzProgram.LoadFromText(file, source, RunOptions(change, host)).Run();
        return host.Output.ToString();
    }

    [Fact]
    public void A_program_without_net_commands_creates_no_state()
    {
        var host = new TestHost();
        BlitzRuntime? seen = null;
        host.Delayed += _ => seen = Volatile.Read(ref ProgramState.Runtime);
        Assert.Equal("1\n", RunProgram("plain.bb", "Print 1\nDelay 1\n", host));
        Assert.NotNull(seen);
        Assert.False(seen.HasState<NetGameState>());
        AssertNoNetThreads();

        // A program that does use one does have it (the check above can fail).
        var other = new TestHost();
        BlitzRuntime? used = null;
        other.Delayed += _ => used = Volatile.Read(ref ProgramState.Runtime);
        Assert.Equal("0\n", RunProgram("plain.bb", "Print NetMsgType()\nDelay 1\n", other));
        Assert.True(used!.HasState<NetGameState>());
    }

    [Fact]
    public void StartNetGame_without_AppTitle_uses_the_program_file_name()
    {
        var tanks = Runtime();
        Assert.Equal(2, HostNetGame(tanks, "tanks"));
        var searchPoint = new IPEndPoint(IPAddress.Loopback, tanks.State<NetGameState>().Session!.SearchPort);
        void Search(NetGameOptions o)
        {
            o.Start = NetGameStart.Search;
            o.SearchTargets = [searchPoint];
        }
        const string Program = "Print StartNetGame()\n";
        Assert.Equal("1\n", RunProgram("tanks.bb", Program, new TestHost(), Search));
        Assert.Equal("1\n", RunProgram(Path.Combine("games", "tanks.bb"), Program, new TestHost(), Search));
        Assert.Equal("2\n", RunProgram("planes.bb", Program, new TestHost(), Search));
        Assert.Equal("1\n", RunProgram("planes.bb", "AppTitle \"tanks\"\n" + Program, new TestHost(), Search));
        Assert.Equal("2\n", RunProgram("tanks.bb", "AppTitle \"Tanks!\"\n" + Program, new TestHost(), Search));
    }

    /// <summary>The program's side of a duel: wait for the other player (100), then <paramref name="body"/>, then "ok".
    /// Every wait gives up after 10 s by MilliSecs.</summary>
    private static string Duel(string start, string body) => $$"""
        {{start}}
        me = CreateNetPlayer("blitz")
        other = 0
        t = MilliSecs()
        While other = 0 And MilliSecs() - t < 10000
            If RecvNetMsg() Then If NetMsgType() = 100 Then other = NetMsgFrom()
            Delay 5
        Wend
        If other = 0 Then Print "no player" : End
        {{body}}
        Print "ok"
        """;

    /// <summary>Waits by RecvNetMsg for a message of type 1 with <paramref name="data"/>; then "got" is its sender.</summary>
    private const string WaitFor = """
        got = 0
        t = MilliSecs()
        While got = 0 And MilliSecs() - t < 10000
            If RecvNetMsg() Then If NetMsgType() = 1 And NetMsgData() = "{0}" Then got = NetMsgFrom()
            Delay 5
        Wend
        If got = 0 Then Print "no {0}" : End
        """;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Two_machines_play_with_one_Blitz_program(bool programHosts)
    {
        // The port travels through the options: the host binds it, the joiner asks it (no port in the address).
        var port = FreePort();
        void Port(NetGameOptions o) => o.Port = port;
        var source = programHosts
            ? Duel("If HostNetGame(\"duel\") <> 2 Then Print \"host failed\" : End",
                "SendNetMsg 1, \"ping\", me, other\n" + string.Format(WaitFor, "pong"))
            : Duel("""
                t = MilliSecs()
                While JoinNetGame("duel", "127.0.0.1") = 0
                    If MilliSecs() - t > 10000 Then Print "join failed" : End
                    Delay 5
                Wend
                """,
                string.Format(WaitFor, "ping") + "\nSendNetMsg 1, \"pong\", me, got");

        var test = Runtime(Port);
        if (!programHosts) Assert.Equal(2, HostNetGame(test, "duel"));
        var programHost = RealTimeHost();
        var program = BlitzProgram.LoadFromText("duel.bb", source, RunOptions(Port, programHost));
        Exception? failure = null;
        var run = new Thread(() =>
        {
            try { program.Run(); }
            catch (Exception e) { failure = e; }
        });
        run.Start();
        if (programHosts)
        {
            Until(() => !run.IsAlive || JoinNetGame(test, "duel", "127.0.0.1") == 1, 10_000, "the join");
            Assert.True(run.IsAlive, "the program ended early: " + programHost.Output);
        }
        var mine = CreateNetPlayer(test, "test");
        var other = Next(test, 100, "");
        if (programHosts)
        {
            Assert.Equal(other, Next(test, 1, "ping"));
            Assert.Equal(1, SendNetMsg(test, 1, "pong", mine, other));
        }
        else
        {
            Assert.Equal(1, SendNetMsg(test, 1, "ping", mine, other));
            Assert.Equal(other, Next(test, 1, "pong"));
        }

        Assert.True(run.Join(20_000), "the program did not end");
        Assert.Null(failure);
        Assert.EndsWith("ok\n", programHost.Output.ToString());
        Assert.Equal("blitz", NetPlayerName(test, other));
    }

    [Fact]
    public void SendNetMsg_with_three_arguments_goes_to_everyone()
    {
        // blitz3d-commands.txt gives to_player=0 and reliable=1: the binder must fill them in for a three-argument call.
        var port = FreePort();
        void Port(NetGameOptions o) => o.Port = port;
        var source = Duel("""
            t = MilliSecs()
            While JoinNetGame("three", "127.0.0.1") = 0
                If MilliSecs() - t > 10000 Then Print "join failed" : End
                Delay 5
            Wend
            """, "SendNetMsg 7,\"hello\",me");

        var test = Runtime(Port);
        Assert.Equal(2, HostNetGame(test, "three"));
        var programHost = RealTimeHost();
        var program = BlitzProgram.LoadFromText("three.bb", source, RunOptions(Port, programHost));
        Exception? failure = null;
        var run = new Thread(() =>
        {
            try { program.Run(); }
            catch (Exception e) { failure = e; }
        });
        run.Start();
        CreateNetPlayer(test, "test");
        var other = Next(test, 100, "");
        Assert.Equal(other, Next(test, 7, "hello"));
        Assert.Equal(0, NetMsgTo(test));

        Assert.True(run.Join(20_000), "the program did not end");
        Assert.Null(failure);
        Assert.EndsWith("ok\n", programHost.Output.ToString());
    }

    /// <summary>samples/blitz/netgame compiles and calls no command Bolt lacks. (It cannot be run twice here: one
    /// compiled program per process; DemoTests runs it once in a window.)</summary>
    [Fact]
    public void The_net_game_sample_compiles_with_no_missing_command()
    {
        var path = Path.Combine(CorpusParseReport.RepositoryRoot(), "samples", "blitz", "netgame", "main.bb");
        var program = BlitzProgram.LoadFromText(path, File.ReadAllText(path), RunOptions(host: new TestHost()));
        Assert.Empty(program.CommandsMissing);
        Assert.Contains("startnetgame", program.CommandsUsed);
        Assert.Contains("recvnetmsg", program.CommandsUsed);
    }

    /// <summary>Reads messages until one of <paramref name="type"/> (with <paramref name="data"/> unless empty); its sender.</summary>
    private static int Next(BlitzRuntime runtime, int type, string data)
    {
        var from = 0;
        Until(() =>
        {
            while (RecvNetMsg(runtime) == 1)
            {
                if (NetMsgType(runtime) == type && (data.Length == 0 || NetMsgData(runtime) == data))
                {
                    from = NetMsgFrom(runtime);
                    return true;
                }
            }
            return false;
        }, 10_000, $"message {type} {data}");
        return from;
    }

    /// <summary>A TCP port free on loopback just now.</summary>
    private static int FreePort()
    {
        using var probe = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        probe.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)probe.LocalEndPoint!).Port;
    }
}
