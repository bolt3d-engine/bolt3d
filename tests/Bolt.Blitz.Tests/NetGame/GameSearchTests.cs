using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Bolt.Blitz.NetGame;
using static Bolt.Blitz.Tests.NetGame.NetTestKit;

namespace Bolt.Blitz.Tests.NetGame;

/// <summary>
/// Finding games on the local network: a UDP query to the search targets, answered by hosts of a game of that name with
/// the game id, TCP port and player count. Every test gives <see cref="NetGameOptions.SearchTargets"/> on loopback, so
/// nothing is broadcast; the answerers bind loopback on system-chosen ports (<see cref="NetSession.SearchPort"/>).
/// </summary>
[Collection(NetSessionsCollection.Name)]
public class GameSearchTests
{
    /// <summary>Options whose search goes to the answerers of <paramref name="sessions"/> only.</summary>
    private static NetGameOptions Targets(params NetSession[] sessions)
    {
        var options = Options();
        options.SearchTargets = [.. sessions.Select(s => new IPEndPoint(IPAddress.Loopback, s.SearchPort))];
        return options;
    }

    private static UdpClient LoopbackClient() => new(new IPEndPoint(IPAddress.Loopback, 0));

    private static int PortOf(UdpClient client) => ((IPEndPoint)client.Client.LocalEndPoint!).Port;

    /// <summary>Every datagram that reaches <paramref name="client"/> within <paramref name="milliseconds"/>.</summary>
    private static List<byte[]> ReceiveFor(UdpClient client, int milliseconds)
    {
        var all = new List<byte[]>();
        var clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < milliseconds)
        {
            if (!client.Client.Poll(10_000, SelectMode.SelectRead)) continue;
            var from = new IPEndPoint(IPAddress.Any, 0);
            try
            {
                all.Add(client.Receive(ref from));
            }
            catch (SocketException)
            {
                // a reset from an earlier send; not an answer
            }
        }
        return all;
    }

    /// <summary>What went wrong on a helper thread of these tests; a test that starts one asserts this is empty.</summary>
    private static readonly System.Collections.Concurrent.ConcurrentQueue<Exception> HelperFailures = new();

    /// <summary>
    /// A thread that waits (bounded) for one query on <paramref name="fake"/> and sends back <paramref name="replies"/>.
    /// Nothing escapes it: an exception on a thread a test created would end the test process, so a send the system
    /// refuses (macOS refuses UDP datagrams over 9216 bytes) or any other failure is kept for <see cref="AssertHelpersFine"/>.
    /// </summary>
    private static Thread FakeAnswer(UdpClient fake, byte[][] replies)
    {
        var thread = new Thread(() =>
        {
            try
            {
                if (!fake.Client.Poll(5_000_000, SelectMode.SelectRead)) return;
                var from = new IPEndPoint(IPAddress.Any, 0);
                fake.Receive(ref from);
                foreach (var reply in replies)
                {
                    try
                    {
                        fake.Send(reply, reply.Length, from);
                    }
                    catch (SocketException e)
                    {
                        HelperFailures.Enqueue(new InvalidOperationException($"sending a reply of {reply.Length} bytes failed", e));
                    }
                }
            }
            catch (Exception e)
            {
                HelperFailures.Enqueue(e);
            }
        }) { IsBackground = true, Name = "fake search answerer" };
        thread.Start();
        return thread;
    }

    /// <summary>No helper thread of these tests failed.</summary>
    private static void AssertHelpersFine()
    {
        var failures = new List<Exception>();
        while (HelperFailures.TryDequeue(out var e)) failures.Add(e);
        Assert.True(failures.Count == 0, "A helper thread failed: " + string.Join("; ", failures));
    }

    [Fact]
    public void No_game_gives_an_empty_list_after_about_SearchTime()
    {
        using var silent = LoopbackClient();   // a target that never answers
        var options = Options();
        options.SearchTargets = [new IPEndPoint(IPAddress.Loopback, PortOf(silent))];
        var clock = Stopwatch.StartNew();
        var found = GameSearch.Find("game", options);
        var elapsed = clock.ElapsedMilliseconds;
        Assert.Empty(found);
        Assert.InRange(elapsed, 250, 2000);
        AssertNoNetThreads();
    }

    [Fact]
    public void A_hosted_game_is_found_with_its_tcp_port_and_player_count()
    {
        var memory = new MemoryTransport();
        var host = NetTestKit.Host(memory);
        host.CreatePlayer("a");
        host.CreatePlayer("b");
        Assert.NotEqual(0, host.SearchPort);
        var found = Assert.Single(GameSearch.Find("game", Targets(host)));
        Assert.Equal(IPAddress.Loopback, found.Address);
        Assert.Equal(host.Port, found.Port);
        Assert.Equal(2, found.Players);
        Assert.Equal(host.GameId, found.GameId);
        host.Dispose();
        AssertNoNetThreads();
    }

    [Fact]
    public void A_game_of_another_name_or_case_is_not_found()
    {
        var memory = new MemoryTransport();
        var host = NetTestKit.Host(memory, "Game");
        Assert.Empty(GameSearch.Find("game", Targets(host)));
        Assert.Empty(GameSearch.Find("other", Targets(host)));
        Assert.Single(GameSearch.Find("Game", Targets(host)));
        host.Dispose();
        AssertNoNetThreads();
    }

    [Fact]
    public void Two_games_of_one_name_are_both_found_ordered()
    {
        var memory = new MemoryTransport();
        var first = NetTestKit.Host(memory);
        var second = NetTestKit.Host(memory);
        second.CreatePlayer("x");
        // Listed in the reverse order of their ports, so the order of the result is the search's own.
        NetSession[] byPort = first.Port < second.Port ? [first, second] : [second, first];
        var found = GameSearch.Find("game", Targets(byPort[1], byPort[0]));
        Assert.Equal(2, found.Count);
        Assert.Equal([byPort[0].Port, byPort[1].Port], found.Select(f => f.Port));
        Assert.Equal(byPort[0].GameId, found[0].GameId);
        Assert.Equal(byPort[1].GameId, found[1].GameId);
        first.Dispose();
        second.Dispose();
        AssertNoNetThreads();
    }

    [Fact]
    public void One_game_reached_by_two_routes_is_listed_once()
    {
        var memory = new MemoryTransport();
        var host = NetTestKit.Host(memory);
        // The answerer binds IPv4 loopback, so ::1 cannot reach it: the same route twice gives two answers all the same.
        var found = Assert.Single(GameSearch.Find("game", Targets(host, host)));
        Assert.Equal(host.Port, found.Port);
        host.Dispose();
        AssertNoNetThreads();
    }

    [Fact]
    public void Garbage_and_wrong_version_queries_get_no_answer_and_do_no_harm()
    {
        var memory = new MemoryTransport();
        var host = NetTestKit.Host(memory);
        var answerer = new IPEndPoint(IPAddress.Loopback, host.SearchPort);
        using var client = LoopbackClient();
        var random = new Random(6);
        for (var i = 0; i < 100; i++)
        {
            var junk = new byte[random.Next(0, 600)];
            random.NextBytes(junk);
            client.Send(junk, junk.Length, answerer);
        }
        var good = GameSearch.Query("game");
        var wrongVersion = GameSearch.Query("game", (ushort)(NetLimits.ProtocolVersion + 1));
        var padded = (byte[])good.Clone();
        padded[^1] = 1;
        var answerKind = GameSearch.Answer("game", host.GameId, host.Port, 0);
        byte[][] near = [wrongVersion, padded, answerKind, good[..^1], [.. good, 0]];
        foreach (var datagram in near) client.Send(datagram, datagram.Length, answerer);
        Assert.Empty(ReceiveFor(client, QuietMilliseconds));
        // Mutation: a check missing above would answer one of the near-queries; the answerer still lives.
        client.Send(good, good.Length, answerer);
        Assert.Single(ReceiveFor(client, QuietMilliseconds));
        Assert.Single(GameSearch.Find("game", Targets(host)));
        host.Dispose();
        AssertNoNetThreads();
    }

    [Fact]
    public void Garbage_answers_are_ignored()
    {
        var memory = new MemoryTransport();
        var host = NetTestKit.Host(memory);
        using var fake = LoopbackClient();
        var gameId = new byte[NetLimits.GameIdBytes];
        var good = GameSearch.Answer("game", gameId, 4000, 1);
        var wrongPort = GameSearch.Answer("game", gameId, 0, 1);
        var tooMany = GameSearch.Answer("game", gameId, 4000, 60000);
        var otherName = GameSearch.Answer("other", gameId, 4000, 1);
        var otherVersion = GameSearch.Answer("game", gameId, 4000, 1, (ushort)(NetLimits.ProtocolVersion + 1));
        var asQuery = GameSearch.Query("game");
        var random = new Random(7);
        var junk = new byte[good.Length];
        random.NextBytes(junk);
        // Oversized: beyond the product's receive buffer, yet small enough for every system to send.
        var oversized = new byte[2000];
        Assert.True(oversized.Length > NetLimits.SearchBufferBytes);
        byte[][] replies = [junk, oversized, good[..^1], [.. good, 0], wrongPort, tooMany, otherName, otherVersion, asQuery];
        var faking = FakeAnswer(fake, replies);
        var options = Targets(host);
        options.SearchTargets!.Add(new IPEndPoint(IPAddress.Loopback, PortOf(fake)));
        var found = Assert.Single(GameSearch.Find("game", options));
        Assert.True(faking.Join(5000) && faking.ThreadState == System.Threading.ThreadState.Stopped, "The fake answerer did not finish");
        Assert.Equal(host.Port, found.Port);
        Assert.Equal(host.GameId, found.GameId);
        // Control: the fake's good answer alone is a game (so the rejections above are by the checks, not by chance).
        var control = FakeAnswer(fake, [good]);
        var alone = Options();
        alone.SearchTargets = [new IPEndPoint(IPAddress.Loopback, PortOf(fake))];
        Assert.Equal(4000, Assert.Single(GameSearch.Find("game", alone)).Port);
        Assert.True(control.Join(5000));
        AssertHelpersFine();
        host.Dispose();
        AssertNoNetThreads();
    }

    [Fact]
    public void More_than_20_queries_a_second_get_at_most_20_answers()
    {
        var memory = new MemoryTransport();
        var host = NetTestKit.Host(memory);
        var answerer = new IPEndPoint(IPAddress.Loopback, host.SearchPort);
        using var client = LoopbackClient();
        var query = GameSearch.Query("game");
        for (var i = 0; i < 50; i++) client.Send(query, query.Length, answerer);
        var answers = ReceiveFor(client, QuietMilliseconds);
        Assert.InRange(answers.Count, 1, GameSearch.MaxAnswersPerSecond);
        host.Dispose();
        AssertNoNetThreads();
    }

    [Fact]
    public void The_answer_limit_starts_again_after_a_second()
    {
        var memory = new MemoryTransport();
        var host = NetTestKit.Host(memory);
        var answerer = new IPEndPoint(IPAddress.Loopback, host.SearchPort);
        using var client = LoopbackClient();
        var query = GameSearch.Query("game");
        var clock = Stopwatch.StartNew();   // started before the first answer, so the window ends before 1 s on it
        for (var i = 0; i < GameSearch.MaxAnswersPerSecond; i++) client.Send(query, query.Length, answerer);
        Assert.Equal(GameSearch.MaxAnswersPerSecond, ReceiveFor(client, QuietMilliseconds).Count);
        client.Send(query, query.Length, answerer);
        Assert.Empty(ReceiveFor(client, QuietMilliseconds));   // the 21st in this second
        // The window is one real second from the first answer; wait until it has surely passed.
        Thread.Sleep((int)Math.Max(0, 1100 - clock.ElapsedMilliseconds));
        // Mutation: fails if the count never starts again (the host would stay silent after 20 queries in all).
        client.Send(query, query.Length, answerer);
        Assert.Single(ReceiveFor(client, QuietMilliseconds));
        host.Dispose();
        AssertNoNetThreads();
    }

    [Fact]
    public void A_name_beyond_latin1_is_found_and_joined()
    {
        var memory = new MemoryTransport();
        const string name = "g\u0101me \u20AC";
        var host = NetTestKit.Host(memory, name);
        var found = Assert.Single(GameSearch.Find(name, Targets(host)));
        Assert.Equal(host.Port, found.Port);
        Assert.NotNull(GameSearch.Ask(name, IPAddress.Loopback, host.SearchPort, Options()));
        var joiner = Join(host, memory, name);
        Assert.Equal(host.GameId, joiner.GameId);
        joiner.Dispose();
        host.Dispose();
        AssertNoNetThreads();
    }

    [Fact]
    public void Ask_returns_the_tcp_port()
    {
        var memory = new MemoryTransport();
        var host = NetTestKit.Host(memory);
        var found = GameSearch.Ask("game", IPAddress.Loopback, host.SearchPort, Options());
        Assert.NotNull(found);
        Assert.Equal(host.Port, found.Value.Port);
        Assert.Equal(host.GameId, found.Value.GameId);
        Assert.Null(GameSearch.Ask("other", IPAddress.Loopback, host.SearchPort, Options()));
        host.Dispose();
        AssertNoNetThreads();
    }

    [Fact]
    public void Ask_returns_null_in_time_when_nothing_answers()
    {
        using var silent = LoopbackClient();
        var clock = Stopwatch.StartNew();
        Assert.Null(GameSearch.Ask("game", IPAddress.Loopback, PortOf(silent), Options()));
        Assert.InRange(clock.ElapsedMilliseconds, 250, 2000);
        AssertNoNetThreads();
    }

    [Fact]
    public void After_migration_the_new_host_answers_searches_with_its_port()
    {
        var memory = new MemoryTransport();
        var host = NetTestKit.Host(memory);
        host.CreatePlayer("h");
        var joiner = Join(host, memory);
        Assert.Equal(0, joiner.SearchPort);
        var gameId = host.GameId;
        host.Dispose();
        Until(() => joiner.IsHost, what: "the joiner to become host");
        Assert.NotEqual(0, joiner.SearchPort);
        var found = Assert.Single(GameSearch.Find("game", Targets(joiner)));
        Assert.Equal(joiner.Port, found.Port);
        Assert.Equal(gameId, found.GameId);
        joiner.Dispose();
        AssertNoNetThreads();
    }

    [Fact]
    public void Dispose_of_the_session_closes_the_udp_socket()
    {
        var memory = new MemoryTransport();
        var host = NetTestKit.Host(memory);
        var port = host.SearchPort;
        host.Dispose();
        Assert.Equal(0, host.SearchPort);
        using var again = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
        AssertNoNetThreads();
    }

    [Fact]
    public void BroadcastOf_sets_the_host_bits()
    {
        Assert.Equal(IPAddress.Parse("192.168.1.255"), GameSearch.BroadcastOf(IPAddress.Parse("192.168.1.17"), IPAddress.Parse("255.255.255.0")));
        Assert.Equal(IPAddress.Parse("10.15.255.255"), GameSearch.BroadcastOf(IPAddress.Parse("10.12.3.4"), IPAddress.Parse("255.252.0.0")));
        Assert.Equal(IPAddress.Parse("172.16.5.5"), GameSearch.BroadcastOf(IPAddress.Parse("172.16.5.5"), IPAddress.Parse("255.255.255.255")));
        Assert.Equal(IPAddress.Parse("10.0.0.5"), GameSearch.BroadcastOf(IPAddress.Parse("10.0.0.4"), IPAddress.Parse("255.255.255.254")));
    }

    [Theory]
    [InlineData("1.2.3.4", true, "1.2.3.4", null)]
    [InlineData("1.2.3.4:47701", true, "1.2.3.4", 47701)]
    [InlineData("name", true, "name", null)]
    [InlineData("name:47701", true, "name", 47701)]
    [InlineData("[::1]:47701", true, "::1", 47701)]
    [InlineData("[::1]", true, "::1", null)]
    [InlineData("::1", true, "::1", null)]
    [InlineData(" 1.2.3.4 ", true, "1.2.3.4", null)]
    [InlineData("\tname:47701\n", true, "name", 47701)]
    [InlineData("", false, "", null)]
    [InlineData("   ", false, "", null)]
    [InlineData("a :5", false, "", null)]
    [InlineData("a: 5", false, "", null)]
    [InlineData("a b", false, "", null)]
    [InlineData("[ ::1]:5", false, "", null)]
    [InlineData(":5", false, "", null)]
    [InlineData("a:b", false, "", null)]
    [InlineData("a:70000", false, "", null)]
    [InlineData("a:0", false, "", null)]
    [InlineData("a:", false, "", null)]
    [InlineData("[::1", false, "", null)]
    [InlineData("[::1]x", false, "", null)]
    public void TryParseAddress_cases(string text, bool ok, string host, int? port)
    {
        Assert.Equal(ok, GameSearch.TryParseAddress(text, out var parsedHost, out var parsedPort));
        if (!ok) return;
        Assert.Equal(host, parsedHost);
        Assert.Equal(port, parsedPort);
    }

    [Theory]
    [InlineData(OperationalStatus.Up, NetworkInterfaceType.Ethernet, true)]
    [InlineData(OperationalStatus.Unknown, NetworkInterfaceType.Ethernet, true)]
    [InlineData(OperationalStatus.Unknown, NetworkInterfaceType.Wireless80211, true)]
    [InlineData(OperationalStatus.Down, NetworkInterfaceType.Ethernet, false)]
    [InlineData(OperationalStatus.Dormant, NetworkInterfaceType.Ethernet, false)]
    [InlineData(OperationalStatus.NotPresent, NetworkInterfaceType.Ethernet, false)]
    [InlineData(OperationalStatus.LowerLayerDown, NetworkInterfaceType.Ethernet, false)]
    [InlineData(OperationalStatus.Up, NetworkInterfaceType.Loopback, false)]
    [InlineData(OperationalStatus.Unknown, NetworkInterfaceType.Loopback, false)]
    [InlineData(OperationalStatus.Up, NetworkInterfaceType.Tunnel, false)]
    [InlineData(OperationalStatus.Unknown, NetworkInterfaceType.Tunnel, false)]
    public void A_search_uses_interfaces_that_are_up_or_unknown_and_not_loopback_or_tunnels(OperationalStatus status, NetworkInterfaceType type, bool used) =>
        Assert.Equal(used, GameSearch.Searchable(status, type));
}
