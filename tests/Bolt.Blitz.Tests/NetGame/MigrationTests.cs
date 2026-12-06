using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using Bolt.Blitz.NetGame;
using static Bolt.Blitz.Tests.NetGame.NetTestKit;

namespace Bolt.Blitz.Tests.NetGame;

using Frame = Bolt.Blitz.NetGame.Frame;

/// <summary>
/// Host migration: when the host leaves or dies the lowest remaining machine becomes host (102), the others rejoin it, and
/// the game goes on; a machine cut off alone, removed, or whose host broke the protocol gets 200 instead.
/// "The host process is gone" is <see cref="MemoryTransport.Cut"/>, or a frozen host (<see cref="ControlledTransport"/>)
/// whose links are then cut, so it cannot tell anyone what it saw.
/// </summary>
[Collection(NetSessionsCollection.Name)]
public class MigrationTests
{
    private const string Now = "102 -1 0", Lost = "200 -1 0";

    /// <summary>A host with player h and joiners (machines 2, 3, ...) with one player each, known everywhere and drained.</summary>
    private sealed class Game : IDisposable
    {
        public readonly MemoryTransport Memory;
        public readonly NetSession Host;
        public readonly List<NetSession> Joiners = [];
        public readonly int H;
        public readonly List<int> P = [];

        public Game(int joiners, NetGameOptions? options = null, INetTransport? hostTransport = null, Func<int, INetTransport>? joinerTransport = null)
        {
            Memory = new MemoryTransport();
            Host = NetTestKit.Host(hostTransport ?? Memory, options: options ?? Options());
            H = Host.CreatePlayer("h");
            for (var i = 0; i < joiners; i++)
            {
                var joiner = Join(Host, joinerTransport?.Invoke(i + 2) ?? Memory, options: options ?? Options());
                Joiners.Add(joiner);
                P.Add(joiner.CreatePlayer("p" + (i + 2)));
            }
            foreach (var s in All) Until(() => s.PlayerCount == joiners + 1, what: "every player known everywhere");
            foreach (var s in All) Collect(s, joiners);
        }

        /// <summary>Machine <paramref name="number"/> (2 is the first joiner).</summary>
        public NetSession M(int number) => Joiners[number - 2];

        /// <summary>The player of machine <paramref name="number"/>.</summary>
        public int Of(int number) => number == 1 ? H : P[number - 2];

        public NetSession[] All => [Host, .. Joiners];

        /// <summary>Leaves the game everywhere (joiners first), then asserts no thread is left and none failed unexpectedly.</summary>
        public void Finish()
        {
            Dispose();
            AssertNoNetThreads();
        }

        public void Dispose()
        {
            for (var i = Joiners.Count - 1; i >= 0; i--) Joiners[i].Dispose();
            Host.Dispose();
        }
    }

    /// <summary>Options with longer timeouts, for tests that need time between steps.</summary>
    private static NetGameOptions Slow(int silence = 3000, int window = 500, int answer = 500)
    {
        var options = Options();
        options.SilenceTimeout = TimeSpan.FromMilliseconds(silence);
        options.RejoinWindow = TimeSpan.FromMilliseconds(window);
        options.RejoinAnswerTimeout = TimeSpan.FromMilliseconds(answer);
        return options;
    }

    private static void AssertQuiet(params NetSession[] sessions)
    {
        Thread.Sleep(QuietMilliseconds);
        foreach (var s in sessions) Assert.Empty(Drain(s));
    }

    // ---- the host leaves or dies ----

    [Fact]
    public void Host_says_goodbye_and_the_lowest_machine_becomes_host()
    {
        // Mutation: fails if a goodbye gives 200 (no migration), or if a rejoiner also queues 102.
        using var g = new Game(3);
        g.Host.Dispose();
        Assert.Equal([$"101 {g.H} 0", Now], Collect(g.M(2), 2));
        Assert.True(g.M(2).IsHost);
        Assert.Equal([$"101 {g.H} 0"], Collect(g.M(3), 1));
        Assert.Equal([$"101 {g.H} 0"], Collect(g.M(4), 1));
        AssertQuiet(g.M(2), g.M(3), g.M(4));
        Assert.False(g.M(3).IsHost || g.M(4).IsHost || g.M(3).Lost || g.M(4).Lost);

        Assert.True(g.M(4).Send(1, Bytes("all"), g.Of(4), 0, reliable: true));
        Assert.Equal([$"1 {g.Of(4)} 0 all"], Collect(g.M(2), 1));
        Assert.Equal([$"1 {g.Of(4)} 0 all"], Collect(g.M(3), 1));
        Assert.True(g.M(3).Send(2, Bytes("one"), g.Of(3), g.Of(4), reliable: true));
        Assert.Equal([$"2 {g.Of(3)} {g.Of(4)} one"], Collect(g.M(4), 1));

        // A new machine joins the new host's port, and numbering goes on after the highest machine.
        using var late = NetSession.Join("game", IPAddress.Loopback, g.M(2).Port, Options(), g.Memory, out var refused);
        Assert.Null(refused);
        Assert.NotNull(late);
        Assert.Equal([$"100 {g.Of(2)} 0", $"100 {g.Of(3)} 0", $"100 {g.Of(4)} 0"], Drain(late));
        var l = late.CreatePlayer("late");
        Assert.Equal(NetLimits.PlayerId(5, 1), l);
        foreach (var n in new[] { 2, 3, 4 }) Assert.Equal([$"100 {l} 0"], Collect(g.M(n), 1));
        late.Dispose();
        g.Finish();
    }

    [Fact]
    public void Player_ids_and_names_survive_migration()
    {
        using var g = new Game(3);
        g.Host.Dispose();
        Collect(g.M(2), 2);
        Collect(g.M(3), 1);
        Collect(g.M(4), 1);
        foreach (var n in new[] { 2, 3, 4 })
        {
            foreach (var m in new[] { 2, 3, 4 })
            {
                Assert.Equal("p" + m, g.M(n).PlayerName(g.Of(m)));
                Assert.Equal(n == m, g.M(n).PlayerLocal(g.Of(m)));
            }
            Assert.Equal("<unknown>", g.M(n).PlayerName(g.H));
        }

        var q = g.M(3).CreatePlayer("q");
        Assert.Equal(NetLimits.PlayerId(3, 2), q);
        Assert.Equal([$"100 {q} 0"], Collect(g.M(2), 1));
        Assert.Equal([$"100 {q} 0"], Collect(g.M(4), 1));
        Assert.Equal("q", g.M(4).PlayerName(q));
        g.Finish();
    }

    [Fact]
    public void Two_machine_game_host_dies_without_goodbye()
    {
        // Review focus 2, on real sockets: the probe of the dead host fails, so the survivor becomes host.
        var tcp = TcpTransport.Instance;
        var host = NetTestKit.Host(tcp);
        var h = host.CreatePlayer("h");
        var survivor = Join(host, tcp);
        var s = survivor.CreatePlayer("s");
        Until(() => host.PlayerCount == 2, what: "the survivor's player at the host");
        Assert.Equal([$"100 {h} 0"], Drain(survivor));

        host.TestCloseListener();
        host.TestCutConnections();
        Assert.Equal([$"101 {h} 0", Now], Collect(survivor, 2));
        Assert.True(survivor.IsHost);
        Assert.False(survivor.Lost);
        var t = survivor.CreatePlayer("t");
        Assert.Equal(NetLimits.PlayerId(2, 2), t);

        var third = NetSession.Join("game", IPAddress.Loopback, survivor.Port, Options(), tcp, out var refused);
        Assert.Null(refused);
        Assert.NotNull(third);
        Assert.Equal([$"100 {s} 0", $"100 {t} 0"], Drain(third));
        var x = third.CreatePlayer("x");
        Assert.Equal(NetLimits.PlayerId(3, 1), x);
        Assert.Equal([$"100 {x} 0"], Collect(survivor, 1));
        Assert.True(survivor.Send(5, Bytes("hi"), s, x, reliable: true));
        Assert.Equal([$"5 {s} {x} hi"], Collect(third, 1));

        third.Dispose();
        survivor.Dispose();
        host.Dispose();
        AssertNoNetThreads();
    }

    [Fact]
    public void Only_one_joiner_is_cut_off()
    {
        // Mutation: fails if a successful probe of the host still migrates.
        using var g = new Game(2);
        g.M(3).TestCutConnections();
        Assert.Equal([Lost], Collect(g.M(3), 1));
        Assert.True(g.M(3).Lost);
        Assert.Equal([$"101 {g.Of(3)} 0"], Collect(g.Host, 1));
        Assert.Equal([$"101 {g.Of(3)} 0"], Collect(g.M(2), 1));
        Assert.False(g.M(2).IsHost);
        Assert.True(g.Host.Send(1, Bytes("on"), g.H, g.Of(2), reliable: true));
        Assert.Equal([$"1 {g.H} {g.Of(2)} on"], Collect(g.M(2), 1));
        AssertQuiet(g.Host, g.M(2), g.M(3));
        g.Finish();
    }

    [Fact]
    public void The_successor_alone_is_cut_off()
    {
        using var g = new Game(2);
        g.M(2).TestCutConnections();
        Assert.Equal([Lost], Collect(g.M(2), 1));
        Assert.False(g.M(2).IsHost);
        Assert.Equal([$"101 {g.Of(2)} 0"], Collect(g.Host, 1));
        Assert.Equal([$"101 {g.Of(2)} 0"], Collect(g.M(3), 1));
        Assert.True(g.M(3).Send(1, Bytes("on"), g.Of(3), g.H, reliable: true));
        Assert.Equal([$"1 {g.Of(3)} {g.H} on"], Collect(g.Host, 1));
        AssertQuiet(g.Host, g.M(2), g.M(3));
        g.Finish();
    }

    [Fact]
    public void A_removed_machine_does_not_migrate()
    {
        // The joiner is the successor and the host is gone afterwards: without the rule it would become host.
        var memory = new MemoryTransport();
        var listener = memory.Listen(IPAddress.Loopback, 0)!;
        var hostPlayer = NetLimits.PlayerId(1, 1);
        var (joiner, connection) = JoinFakeHost(memory, listener, hostPlayer);
        using var _ = joiner;
        using var __ = connection;
        Write(connection, new Removed());
        listener.Dispose();
        Assert.Equal([$"100 {hostPlayer} 0", Lost], Collect(joiner, 2));
        AssertQuiet(joiner);
        Assert.False(joiner.IsHost);
        joiner.Dispose();
        AssertNoNetThreads();
    }

    /// <summary>A host played by hand on <paramref name="listener"/> welcomes a real session as machine 2 of 2.</summary>
    private static (NetSession Joiner, INetConnection Connection) JoinFakeHost(INetTransport transport, INetListener listener, int hostPlayer)
    {
        var accepted = Task.Run(() =>
        {
            var c = listener.Accept()!;
            Assert.IsType<Hello>(FrameCodec.Read(c.Stream));
            MachineInfo[] machines = [Machine(1, listener.Port), Machine(2, 0)];
            Write(c, new Welcome(2, new byte[NetLimits.SecretBytes], new byte[NetLimits.GameIdBytes], machines, [new PlayerInfo(hostPlayer, "host")]));
            return c;
        });
        var joiner = NetSession.Join("game", IPAddress.Loopback, listener.Port, Options(), transport, out var refused);
        Assert.Null(refused);
        Assert.True(accepted.Wait(5000));
        return (joiner ?? throw new InvalidOperationException("Join failed"), accepted.Result);
    }

    private static MachineInfo Machine(int number, int port) =>
        new(number, [127, 0, 0, 1], port, SHA256.HashData(new byte[NetLimits.SecretBytes]));

    // ---- rejoining ----

    [Fact]
    public void An_early_rejoin_is_held_until_the_successor_notices()
    {
        // Mutation: fails if a rejoin to a machine that is not host yet is refused at once.
        var memory = new MemoryTransport();
        var frozen = new ControlledTransport(memory);
        var options = Slow(answer: 3000);
        using var g = new Game(2, options, hostTransport: frozen, joinerTransport: _ => memory);
        frozen.Frozen = true;           // the host hangs: it tells nobody what it sees from now on
        g.Host.TestCloseListener();     // and its process is gone: probes fail
        g.M(3).TestCutConnections();    // machine 3 notices first
        Until(() => g.M(2).HeldRejoins == 1, what: "3's rejoin held at 2");
        Thread.Sleep(300);
        Assert.False(g.M(3).Lost);
        g.M(2).TestCutHost();           // machine 2 notices 300 ms later
        Assert.Equal([$"101 {g.H} 0", Now], Collect(g.M(2), 2));
        Assert.Equal([$"101 {g.H} 0"], Collect(g.M(3), 1));
        Assert.True(g.M(3).Send(1, Bytes("in"), g.Of(3), g.Of(2), reliable: true));
        Assert.Equal([$"1 {g.Of(3)} {g.Of(2)} in"], Collect(g.M(2), 1));
        Assert.False(g.M(3).Lost);
        frozen.Frozen = false;
        g.Finish();
    }

    [Fact]
    public void A_rejoin_to_a_successor_whose_host_lives_is_refused_NotHost()
    {
        const int hold = 800;
        using var g = new Game(1, Slow(answer: hold));
        var (raw, welcome) = RawJoin(g.Memory, g.Host.Port);   // a member, so its secret is valid
        using (raw)
        {
            using var rejoin = g.Memory.Connect(IPAddress.Loopback, g.M(2).Port, TimeSpan.FromSeconds(5))!;
            var clock = Stopwatch.StartNew();
            Write(rejoin, new Rejoin(NetLimits.ProtocolVersion, welcome.Machine, welcome.Secret, []));
            Assert.Equal(new Refuse(RefuseReason.NotHost), Read(rejoin));
            Assert.True(clock.ElapsedMilliseconds >= hold - 100, $"answered after {clock.ElapsedMilliseconds} ms");
            AssertClosed(rejoin);

            // A hello to a machine that is not host is refused at once.
            using var hello = g.Memory.Connect(IPAddress.Loopback, g.M(2).Port, TimeSpan.FromSeconds(5))!;
            Write(hello, new Hello(NetLimits.ProtocolVersion, "game", 0));
            Assert.Equal(new Refuse(RefuseReason.NotHost), Read(hello, 1000));
        }
        Assert.True(g.Host.Send(1, Bytes("on"), g.H, g.Of(2), reliable: true));
        Assert.Equal([$"1 {g.H} {g.Of(2)} on"], Collect(g.M(2), 1));
        Assert.False(g.M(2).IsHost);
        g.Finish();
    }

    [Fact]
    public void A_rejoin_with_a_wrong_secret_or_as_another_machine_is_refused()
    {
        // Mutation: fails if the successor does not compare the secret's hash (the raw peer would be accepted as 3).
        using var g = new Game(2, Slow());
        var (raw, welcome) = RawJoin(g.Memory, g.Host.Port);   // machine 4, a real member
        Assert.Equal(4, welcome.Machine);
        var connections = new List<INetConnection>();
        INetConnection Rejoining(ushort version, int machine, byte[] secret)
        {
            var c = g.Memory.Connect(IPAddress.Loopback, g.M(2).Port, TimeSpan.FromSeconds(5))!;
            connections.Add(c);
            Write(c, new Rejoin(version, machine, secret, []));
            return c;
        }
        try
        {
            var asThree = Rejoining(NetLimits.ProtocolVersion, 3, welcome.Secret);
            var wrongSecret = Rejoining(NetLimits.ProtocolVersion, 4, RandomNumberGenerator.GetBytes(NetLimits.SecretBytes));
            var unknown = Rejoining(NetLimits.ProtocolVersion, 9, welcome.Secret);
            var version = Rejoining(NetLimits.ProtocolVersion + 1, 4, welcome.Secret);
            Assert.Equal(new Refuse(RefuseReason.VersionDiffers), Read(version, 1000));   // at once, before any holding
            Until(() => g.M(2).HeldRejoins == 3, what: "three rejoins held at 2");

            g.Host.Dispose();
            Assert.Equal(new Refuse(RefuseReason.BadSecret), Read(asThree));
            Assert.Equal(new Refuse(RefuseReason.BadSecret), Read(wrongSecret));
            Assert.Equal(new Refuse(RefuseReason.UnknownMachine), Read(unknown));

            // The real machine 3 then rejoins.
            Assert.Equal([$"101 {g.H} 0", Now], Collect(g.M(2), 2));
            Assert.Equal([$"101 {g.H} 0"], Collect(g.M(3), 1));
            Assert.True(g.M(3).Send(1, Bytes("in"), g.Of(3), g.Of(2), reliable: true));
            Assert.Equal([$"1 {g.Of(3)} {g.Of(2)} in"], Collect(g.M(2), 1));
            Assert.False(g.M(3).Lost);
        }
        finally
        {
            foreach (var c in connections) c.Dispose();
            raw.Dispose();
        }
        g.Finish();
    }

    [Fact]
    public void A_machine_that_does_not_rejoin_in_the_window_is_dropped_with_101()
    {
        // Mutation: fails if the window never closes (no 101 for p3, and 3's late rejoin accepted).
        var memory = new MemoryTransport();
        var slow = new ControlledTransport(memory);
        var options = Options();
        using var g = new Game(2, options, hostTransport: memory, joinerTransport: n => n == 3 ? slow : memory);
        slow.ConnectDelay = options.RejoinWindow + TimeSpan.FromMilliseconds(400);
        g.Host.Dispose();
        Assert.Equal([$"101 {g.H} 0", Now, $"101 {g.Of(3)} 0"], Collect(g.M(2), 3));
        Assert.Equal([$"101 {g.H} 0", Lost], Collect(g.M(3), 2));
        Assert.True(g.M(3).Lost);
        Assert.Equal(1, g.M(2).PlayerCount);
        g.Finish();
    }

    [Fact]
    public void The_successor_died_with_the_host_everyone_gets_200()
    {
        var memory = new MemoryTransport();
        var frozen = new ControlledTransport(memory);
        using var g = new Game(3, Slow(), hostTransport: frozen, joinerTransport: _ => memory);
        frozen.Frozen = true;
        memory.Cut(g.M(2).Port);   // the successor's process is gone ...
        memory.Cut(g.Host.Port);   // ... and the host's
        Assert.Equal([$"101 {g.H} 0", Lost], Collect(g.M(3), 2));
        Assert.Equal([$"101 {g.H} 0", Lost], Collect(g.M(4), 2));
        frozen.Frozen = false;
        g.Finish();
    }

    [Fact]
    public void Messages_sent_during_migration_arrive_after_it()
    {
        var memory = new MemoryTransport();
        var slow = new ControlledTransport(memory);
        var options = Slow(window: 2000, answer: 2000);
        using var g = new Game(2, options, hostTransport: memory, joinerTransport: n => n == 3 ? slow : memory);
        slow.ConnectDelay = TimeSpan.FromMilliseconds(300);
        g.Host.Dispose();

        // Machine 3 has lost the host and is still connecting to 2: what it sends waits.
        Assert.Equal([$"101 {g.H} 0"], Collect(g.M(3), 1));
        Assert.True(g.M(3).Send(1, Bytes("during"), g.Of(3), g.Of(2), reliable: true));
        var q = g.M(3).CreatePlayer("q");
        Assert.True(g.M(3).Send(2, Bytes("all"), q, 0, reliable: true));
        g.M(3).DeletePlayer(q);

        // The new host sends to 3, creates a player and broadcasts from it before 3 has rejoined: all held for 3.
        // Mutation: fails if a new host's broadcasts and player records skip the machines not back yet.
        Assert.Equal([$"101 {g.H} 0", Now], Collect(g.M(2), 2));
        Assert.True(g.M(2).Send(3, Bytes("back"), g.Of(2), g.Of(3), reliable: true));
        var r = g.M(2).CreatePlayer("r");
        Assert.True(g.M(2).Send(4, Bytes("everyone"), r, 0, reliable: true));

        Assert.Equal([$"1 {g.Of(3)} {g.Of(2)} during", $"100 {q} 0", $"2 {q} 0 all", $"101 {q} 0"], Collect(g.M(2), 4));
        Assert.Equal([$"3 {g.Of(2)} {g.Of(3)} back", $"100 {r} 0", $"4 {r} 0 everyone"], Collect(g.M(3), 3));
        AssertQuiet(g.M(2), g.M(3));
        g.Finish();
    }

    [Fact]
    public void A_second_migration_works()
    {
        using var g = new Game(3);
        g.Host.Dispose();
        Collect(g.M(2), 2);
        Collect(g.M(3), 1);
        Collect(g.M(4), 1);
        foreach (var n in new[] { 3, 4 })
        {
            Assert.True(g.M(n).Send(1, Bytes("in"), g.Of(n), g.Of(2), reliable: true));
            Assert.Equal([$"1 {g.Of(n)} {g.Of(2)} in"], Collect(g.M(2), 1));
        }

        g.M(2).Dispose();
        Assert.Equal([$"101 {g.Of(2)} 0", Now], Collect(g.M(3), 2));
        Assert.True(g.M(3).IsHost);
        Assert.Equal([$"101 {g.Of(2)} 0"], Collect(g.M(4), 1));
        Assert.True(g.M(4).Send(2, Bytes("again"), g.Of(4), g.Of(3), reliable: true));
        Assert.Equal([$"2 {g.Of(4)} {g.Of(3)} again"], Collect(g.M(3), 1));
        Assert.False(g.M(4).IsHost || g.M(4).Lost);
        g.Finish();
    }

    [Fact]
    public void Dispose_during_migration_leaves_no_thread()
    {
        var memory = new MemoryTransport();
        var slow = new ControlledTransport(memory);
        using var g = new Game(2, Options(), hostTransport: memory, joinerTransport: n => n == 3 ? slow : memory);
        slow.ConnectDelay = TimeSpan.FromMilliseconds(300);
        g.Host.Dispose();
        Assert.Equal([$"101 {g.H} 0", Now], Collect(g.M(2), 2));   // 2 is in its rejoin window, 3 is connecting
        g.M(3).Dispose();
        g.M(2).Dispose();
        AssertNoNetThreads();
    }

    // ---- the migration listener is as hostile-proof as the host's ----

    [Fact]
    public void The_migration_listener_bounds_pending_and_held_connections()
    {
        var options = Slow(answer: 10_000);
        options.ConnectTimeout = TimeSpan.FromMilliseconds(1500);   // the deadline for a first frame
        using var g = new Game(1, options);
        var port = g.M(2).Port;
        var raws = new List<INetConnection>();
        INetConnection Open()
        {
            var c = g.Memory.Connect(IPAddress.Loopback, port, TimeSpan.FromSeconds(5))!;
            raws.Add(c);
            return c;
        }
        try
        {
            // 16 connections that never send a first frame; the 17th is closed at once; the 16 at their deadline.
            var silent = Enumerable.Range(0, NetLimits.MaxPendingConnections).Select(_ => Open()).ToList();
            AssertClosed(Open(), 500);
            foreach (var c in silent) AssertClosed(c, 3000);

            // 32 rejoins are held (beyond the 16 pending: one at a time, since each is pending until its rejoin is read);
            // the 33rd is refused at once.
            for (var i = 1; i <= NetLimits.MaxMachines; i++)
            {
                Write(Open(), new Rejoin(NetLimits.ProtocolVersion, 3, new byte[NetLimits.SecretBytes], []));
                Until(() => g.M(2).HeldRejoins == i, what: $"{i} rejoins held");
            }
            Frame? answer = null;
            Until(() =>
            {
                var c = Open();
                Write(c, new Rejoin(NetLimits.ProtocolVersion, 3, new byte[NetLimits.SecretBytes], []));
                answer = Read(c, 1000);
                return answer is not null;
            }, what: "an answer to the 33rd rejoin");
            Assert.Equal(new Refuse(RefuseReason.NotHost), answer);
            Assert.Equal(NetLimits.MaxMachines, g.M(2).HeldRejoins);

            // A held connection may send nothing more.
            Write(raws[NetLimits.MaxPendingConnections + 1], new Ping());
            AssertClosed(raws[NetLimits.MaxPendingConnections + 1], 3000);
        }
        finally
        {
            foreach (var c in raws) c.Dispose();
        }
        Until(() => g.M(2).HeldRejoins == 0, what: "the held rejoins gone");
        Assert.True(g.Host.Send(1, Bytes("on"), g.H, g.Of(2), reliable: true));
        Assert.Equal([$"1 {g.H} {g.Of(2)} on"], Collect(g.M(2), 1));
        g.Finish();
    }

    /// <summary>Reads (and drops) whatever comes until the other side ends the connection; fails after the bound.</summary>
    private static void AssertClosed(INetConnection connection, int milliseconds = 3000)
    {
        var stream = connection.Stream;
        var ended = Task.Run(() =>
        {
            var buffer = new byte[4096];
            try
            {
                while (stream.Read(buffer) > 0) { }
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
                // A reset is an end too.
            }
        });
        Assert.True(ended.Wait(milliseconds), $"The connection is still open after {milliseconds} ms");
    }

    /// <summary>
    /// Wraps a transport: <see cref="ConnectDelay"/> slows every connect (a slow network), and <see cref="Frozen"/> stops
    /// every read and write on the connections it made or accepted (a hung process) until it is thawed or the connection is
    /// disposed through it.
    /// </summary>
    private sealed class ControlledTransport(INetTransport inner) : INetTransport
    {
        private readonly object _lock = new();
        private bool _frozen;
        private long _delayTicks;

        public TimeSpan ConnectDelay
        {
            get => TimeSpan.FromTicks(Interlocked.Read(ref _delayTicks));
            set => Interlocked.Exchange(ref _delayTicks, value.Ticks);
        }

        public bool Frozen
        {
            get { lock (_lock) return _frozen; }
            set { lock (_lock) { _frozen = value; Monitor.PulseAll(_lock); } }
        }

        public INetListener? Listen(IPAddress bind, int port) => inner.Listen(bind, port) is { } l ? new Listener(this, l) : null;

        public INetConnection? Connect(IPAddress address, int port, TimeSpan timeout)
        {
            var delay = ConnectDelay;
            if (delay > TimeSpan.Zero) Thread.Sleep(delay);
            return inner.Connect(address, port, timeout) is { } c ? new Connection(this, c) : null;
        }

        private void WaitWhileFrozen(Connection connection)
        {
            lock (_lock)
            {
                while (_frozen && !connection.Disposed) Monitor.Wait(_lock);
            }
            if (connection.Disposed) throw new ObjectDisposedException(nameof(Connection));
        }

        private void Wake()
        {
            lock (_lock) Monitor.PulseAll(_lock);
        }

        private sealed class Listener(ControlledTransport owner, INetListener inner) : INetListener
        {
            public int Port => inner.Port;

            public INetConnection? Accept() => inner.Accept() is { } c ? new Connection(owner, c) : null;

            public void Dispose() => inner.Dispose();
        }

        private sealed class Connection : INetConnection
        {
            private readonly ControlledTransport _owner;
            private readonly INetConnection _inner;
            private volatile bool _disposed;

            public Connection(ControlledTransport owner, INetConnection inner)
            {
                _owner = owner;
                _inner = inner;
                Stream = new ControlledStream(this, inner.Stream);
            }

            public bool Disposed => _disposed;

            public Stream Stream { get; }

            public IPAddress RemoteAddress => _inner.RemoteAddress;

            public void Dispose()
            {
                _disposed = true;
                _owner.Wake();
                _inner.Dispose();
            }

            private sealed class ControlledStream(Connection connection, Stream inner) : Stream
            {
                public override bool CanRead => true;
                public override bool CanSeek => false;
                public override bool CanWrite => true;
                public override long Length => throw new NotSupportedException();
                public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
                public override void Flush() => inner.Flush();
                public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
                public override void SetLength(long value) => throw new NotSupportedException();
                public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

                public override int Read(Span<byte> buffer)
                {
                    var n = inner.Read(buffer);
                    connection._owner.WaitWhileFrozen(connection);
                    return n;
                }

                public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

                public override void Write(ReadOnlySpan<byte> buffer)
                {
                    connection._owner.WaitWhileFrozen(connection);
                    inner.Write(buffer);
                }
            }
        }
    }
}
