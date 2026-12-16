using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Bolt.Blitz.NetGame;
using static Bolt.Blitz.Tests.NetGame.NetTestKit;

namespace Bolt.Blitz.Tests.NetGame;

using Frame = Bolt.Blitz.NetGame.Frame;

/// <summary>
/// Everything from the network is hostile until checked: a bad or overloaded peer loses its own connection, and never
/// crashes, hangs or exhausts the memory of the others. Every hostile test ends with the game still working.
/// </summary>
[Collection(NetSessionsCollection.Name)]
public class HostilePeerTests
{
    public enum Kind { Tcp, Memory }

    /// <summary>How long a hostile connection may stay open after its offence.</summary>
    private const int ClosedWithin = 3000;

    /// <summary>Message data of the overload tests.</summary>
    private const int Chunk = 64 * 1024;

    private static INetTransport Make(Kind kind) => kind == Kind.Tcp ? TcpTransport.Instance : new MemoryTransport();

    /// <summary>
    /// The kit's options with the silence timeout and the hello deadline far beyond <see cref="ClosedWithin"/>, so a hostile
    /// connection closed in time was closed by the check under test, not by a timeout.
    /// </summary>
    private static NetGameOptions Patient()
    {
        var options = Options();
        options.SilenceTimeout = TimeSpan.FromSeconds(10);
        options.ConnectTimeout = TimeSpan.FromSeconds(10);
        return options;
    }

    /// <summary>A host with player h and an honest joiner with player j, known on both sides and drained.</summary>
    private sealed class Game : IDisposable
    {
        public readonly INetTransport Transport;
        public readonly NetSession Host, Honest;
        public readonly int H, J;

        public Game(INetTransport? transport = null, NetGameOptions? hostOptions = null)
        {
            Transport = transport ?? new MemoryTransport();
            Host = NetTestKit.Host(Transport, options: hostOptions ?? Patient());
            Honest = Join(Host, Transport);
            H = Host.CreatePlayer("h");
            J = Honest.CreatePlayer("j");
            Assert.Equal([$"100 {J} 0"], Collect(Host, 1));
            Assert.Equal([$"100 {H} 0"], Collect(Honest, 1));
        }

        /// <summary>A raw peer joins and creates player r, which both honest machines have received.</summary>
        public (RawPeer Raw, int R) RawWithPlayer()
        {
            var raw = RawPeer.Connect(Transport, Host.Port);
            raw.Hello();
            var r = raw.Player(1);
            raw.Write(new PlayerCreated(r, "r"));
            Assert.Equal([$"100 {r} 0"], Collect(Host, 1));
            Assert.Equal([$"100 {r} 0"], Collect(Honest, 1));
            return (raw, r);
        }

        /// <summary>Both honest machines receive 101 for <paramref name="r"/> and nothing else.</summary>
        public void AssertLeft(int r)
        {
            Assert.Equal([$"101 {r} 0"], Collect(Host, 1));
            Assert.Equal([$"101 {r} 0"], Collect(Honest, 1));
        }

        /// <summary>The host and the honest joiner still exchange messages both ways.</summary>
        public void AssertStillWorks()
        {
            Assert.True(Host.Send(1, Bytes("ping"), H, J, reliable: true));
            Assert.Equal([$"1 {H} {J} ping"], Collect(Honest, 1));
            Assert.True(Honest.Send(2, Bytes("pong"), J, 0, reliable: true));
            Assert.Equal([$"2 {J} 0 pong"], Collect(Host, 1));
            Assert.False(Host.Lost);
            Assert.False(Honest.Lost);
        }

        /// <summary>Also fails when a net thread ended on an exception nobody expected: a connection closed by the
        /// catch-all is a missing check, not a passing one.</summary>
        public void Dispose()
        {
            Honest.Dispose();
            Host.Dispose();
            AssertNoUnexpected();
        }
    }

    /// <summary>No net thread ended on an exception it did not expect (debug builds record them).</summary>
    private static void AssertNoUnexpected()
    {
        var errors = NetThreads.TakeUnexpected();
        Assert.True(errors.Length == 0, "Unexpected exceptions on net threads: " + string.Join("; ", errors.Select(e => e.ToString())));
    }

    /// <summary>A peer played by hand: it connects (or listens), may pass the hello, and writes whatever it likes.</summary>
    private sealed class RawPeer(INetConnection connection, INetListener? listener = null) : IDisposable
    {
        public INetConnection Connection { get; } = connection;

        /// <summary>The machine number the welcome gave it.</summary>
        public int Machine { get; private set; }

        public static RawPeer Connect(INetTransport transport, int port) =>
            new(transport.Connect(IPAddress.Loopback, port, TimeSpan.FromSeconds(5)) ?? throw new InvalidOperationException("connect failed"));

        /// <summary>
        /// Listens, lets a real session join, and answers its hello with <paramref name="answer"/>; the session (null when
        /// the join failed) and the raw host.
        /// </summary>
        public static (NetSession? Joiner, RawPeer Host) Hosting(INetTransport transport, byte[] answer)
        {
            var listening = transport.Listen(IPAddress.Loopback, 0)!;
            var accepted = OnOwnThread(() =>
            {
                var c = listening.Accept()!;
                Assert.IsType<Hello>(FrameCodec.Read(c.Stream));
                c.Stream.Write(answer);
                c.Stream.Flush();
                return c;
            });
            // Patient: the raw host never pings, so only a long silence timeout lets a closure prove a check.
            var joiner = NetSession.Join("game", IPAddress.Loopback, listening.Port, Patient(), transport, out var refused);
            Assert.Null(refused);
            Assert.True(accepted.Wait(5000), "the raw host accepted nothing");
            return (joiner, new RawPeer(accepted.Result, listening));
        }

        public Welcome Hello()
        {
            Write(new Hello(NetLimits.ProtocolVersion, "game", 0));
            var welcome = Assert.IsType<Welcome>(Read(Connection));
            Machine = welcome.Machine;
            return welcome;
        }

        public int Player(int n) => NetLimits.PlayerId(Machine, n);

        public void Write(Frame frame) => NetTestKit.Write(Connection, frame);

        public void Write(byte[] bytes)
        {
            Connection.Stream.Write(bytes);
            Connection.Stream.Flush();
        }

        /// <summary>Reads (and drops) whatever comes until the other side ends the connection; fails after the bound.</summary>
        public void AssertClosedWithin(int milliseconds = ClosedWithin)
        {
            var stream = Connection.Stream;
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

        /// <summary>A raw host's listener closes: a joiner's probe of it fails, as if the host process were gone.</summary>
        public void CloseListener() => listener?.Dispose();

        public void Dispose()
        {
            Connection.Dispose();
            listener?.Dispose();
        }
    }

    // ---- before the hello ----

    private static void BeforeHello(INetTransport transport, byte[] bytes)
    {
        using var game = new Game(transport);
        using var raw = RawPeer.Connect(transport, game.Host.Port);
        raw.Write(bytes);
        raw.AssertClosedWithin();
        AssertNoUnexpected();
        game.AssertStillWorks();
    }

    [Fact]
    public void Wrong_mark()
    {
        var hello = FrameCodec.Write(new Hello(NetLimits.ProtocolVersion, "game", 0));
        hello[5] ^= 0xFF;   // the first byte of the mark
        BeforeHello(new MemoryTransport(), hello);
    }

    [Theory]
    [InlineData(Kind.Tcp)]
    [InlineData(Kind.Memory)]
    public void Garbage_bytes(Kind kind) =>
        BeforeHello(Make(kind), Encoding.Latin1.GetBytes("GET / HTTP/1.1\r\nHost: localhost\r\n\r\n"));

    [Theory]
    [InlineData(Kind.Tcp)]
    [InlineData(Kind.Memory)]
    public void Length_of_4_GiB(Kind kind) => BeforeHello(Make(kind), [0xFF, 0xFF, 0xFF, 0xFF, (byte)FrameKind.Hello]);

    [Fact]
    public void Hello_never_finished()
    {
        var options = Patient();
        options.ConnectTimeout = TimeSpan.FromMilliseconds(300);
        using var game = new Game(hostOptions: options);
        using var raw = RawPeer.Connect(game.Transport, game.Host.Port);
        raw.Write(FrameCodec.Write(new Hello(NetLimits.ProtocolVersion, "game", 0))[..7]);   // half a hello, then nothing
        raw.AssertClosedWithin();
        game.AssertStillWorks();
    }

    [Fact]
    public void Seventeen_half_open_connections()
    {
        var options = Patient();
        options.ConnectTimeout = TimeSpan.FromMilliseconds(1500);
        using var game = new Game(hostOptions: options);
        var raws = new List<RawPeer>();
        try
        {
            for (var i = 0; i < NetLimits.MaxPendingConnections; i++) raws.Add(RawPeer.Connect(game.Transport, game.Host.Port));
            // The 17th is closed at once, long before its hello deadline, and so is an honest join while the others wait.
            using (var extra = RawPeer.Connect(game.Transport, game.Host.Port)) extra.AssertClosedWithin(500);
            Assert.Null(NetSession.Join("game", IPAddress.Loopback, game.Host.Port, Options(), game.Transport, out var refused));
            Assert.Null(refused);

            foreach (var raw in raws) raw.AssertClosedWithin();
            using var late = Join(game.Host, game.Transport);
            var k = late.CreatePlayer("k");
            Assert.Equal([$"100 {k} 0"], Collect(game.Host, 1));
            Assert.Equal([$"100 {k} 0"], Collect(game.Honest, 1));
            game.AssertStillWorks();
        }
        finally
        {
            foreach (var raw in raws) raw.Dispose();
        }
    }

    [Fact]
    public void Refused_connections_count_until_they_close()
    {
        // A refused peer that does not close keeps its place for up to StopFlush; it still counts against the bound.
        var options = Patient();
        options.StopFlush = TimeSpan.FromSeconds(3);
        using var game = new Game(hostOptions: options);
        var raws = new List<RawPeer>();
        try
        {
            for (var i = 0; i < NetLimits.MaxPendingConnections; i++)
            {
                var raw = RawPeer.Connect(game.Transport, game.Host.Port);
                raws.Add(raw);
                raw.Write(new Hello(NetLimits.ProtocolVersion, "other game", 0));
                Assert.Equal(new Refuse(RefuseReason.NameDiffers), Read(raw.Connection));
            }
            using (var extra = RawPeer.Connect(game.Transport, game.Host.Port)) extra.AssertClosedWithin(1000);
            foreach (var raw in raws) raw.AssertClosedWithin(5000);
            game.AssertStillWorks();
        }
        finally
        {
            foreach (var raw in raws) raw.Dispose();
        }
    }

    // ---- after the hello ----

    /// <summary>A raw peer with player r does <paramref name="offend"/>; it is closed, r leaves everywhere, the game goes on.</summary>
    private static void AfterHello(Action<Game, RawPeer> offend, NetGameOptions? hostOptions = null)
    {
        using var game = new Game(hostOptions: hostOptions);
        var (raw, r) = game.RawWithPlayer();
        using (raw)
        {
            offend(game, raw);
            raw.AssertClosedWithin();
            AssertNoUnexpected();
            game.AssertLeft(r);
            game.AssertStillWorks();
        }
    }

    [Fact]
    public void Unknown_kind() => AfterHello((_, raw) => raw.Write([1, 0, 0, 0, 0xEE]));

    [Fact]
    public void Truncated_frame_then_silence()
    {
        // Only the silence timeout can end this one: the reader waits inside the frame. 1.5 s: three of the honest
        // joiner's pings, within the time the test allows for the closure.
        var options = Patient();
        options.SilenceTimeout = TimeSpan.FromMilliseconds(1500);
        AfterHello((_, raw) => raw.Write([100, 0, 0, 0, (byte)FrameKind.Message, 1, 2]), options);
    }

    [Theory]
    [InlineData(1)]   // the host's block
    [InlineData(2)]   // the honest joiner's block
    [InlineData(9)]   // a machine that does not exist
    public void PlayerCreated_with_an_id_of_another_machine(int machine) =>
        AfterHello((_, raw) => raw.Write(new PlayerCreated(NetLimits.PlayerId(machine, 7), "x")));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void PlayerCreated_with_id_0_or_negative(int id) => AfterHello((_, raw) => raw.Write(new PlayerCreated(id, "x")));

    [Theory]
    [InlineData(0)]   // n = 0: the block's first id is no player
    [InlineData(1)]   // r again: ids are never reused
    public void PlayerCreated_with_n_0_or_reused(int n) => AfterHello((_, raw) => raw.Write(new PlayerCreated(raw.Player(n), "x")));

    [Fact]
    public void A_65th_live_player()
    {
        using var game = new Game();
        var (raw, r) = game.RawWithPlayer();
        using (raw)
        {
            var ids = Enumerable.Range(1, NetLimits.MaxLivePlayersPerMachine).Select(raw.Player).ToList();
            foreach (var id in ids.Skip(1)) raw.Write(new PlayerCreated(id, "p"));
            var created = ids.Skip(1).Select(id => $"100 {id} 0").ToList();
            Assert.Equal(created, Collect(game.Host, created.Count));
            Assert.Equal(created, Collect(game.Honest, created.Count));

            raw.Write(new PlayerCreated(raw.Player(NetLimits.MaxLivePlayersPerMachine + 1), "one too many"));
            raw.AssertClosedWithin();
            var left = ids.Select(id => $"101 {id} 0").ToList();
            Assert.Equal(left, Collect(game.Host, left.Count));
            Assert.Equal(left, Collect(game.Honest, left.Count));
            game.AssertStillWorks();
        }
    }

    [Fact]
    public void Message_with_a_from_that_is_not_its_player() =>
        AfterHello((_, raw) => raw.Write(new Message(raw.Player(2), 0, 1, true, Bytes("forged"))));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Message_with_a_from_of_another_machine(bool fromTheHost) =>
        AfterHello((game, raw) => raw.Write(new Message(fromTheHost ? game.H : game.J, 0, 1, true, Bytes("forged"))));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PlayerDeleted_for_a_player_of_another_machine(bool ofTheHost) =>
        AfterHello((game, raw) => raw.Write(new PlayerDeleted(ofTheHost ? game.H : game.J)));

    public static TheoryData<string> HostOnlyFrames => ["Welcome", "MachineJoined", "MachineLeft", "RejoinAccepted", "Refuse", "Removed"];

    [Theory]
    [MemberData(nameof(HostOnlyFrames))]
    public void A_host_only_frame_from_a_joiner(string kind) => AfterHello((_, raw) => raw.Write(HostFrame(kind)));

    [Fact]
    public void A_second_Hello() => AfterHello((_, raw) => raw.Write(new Hello(NetLimits.ProtocolVersion, "game", 0)));

    private static Frame HostFrame(string kind) => kind switch
    {
        "Welcome" => new Welcome(3, new byte[NetLimits.SecretBytes], new byte[NetLimits.GameIdBytes], [Machine(1), Machine(3)], []),
        "MachineJoined" => new MachineJoined(Machine(9)),
        "MachineLeft" => new MachineLeft(2),
        "RejoinAccepted" => new RejoinAccepted([Machine(1)], []),
        "Refuse" => new Refuse(RefuseReason.GameFull),
        "Removed" => new Removed(),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private static MachineInfo Machine(int number) =>
        new(number, [127, 0, 0, 1], 0, SHA256.HashData(new byte[NetLimits.SecretBytes]));

    // ---- overload ----

    [Fact]
    public void A_peer_that_never_reads_is_removed_and_memory_stays_bounded()
    {
        // Memory transport: its pipes hold 64 KiB, so a peer that never reads blocks the host's writer (TCP on Windows
        // loopback may not). The messages go to the raw peer's player only, so the honest joiner's queue is not involved.
        using var game = new Game();
        var (raw, r) = game.RawWithPlayer();
        using (raw)
        {
            var data = new byte[Chunk];
            var before = Memory();

            // Unreliable: the queue fills to its bound, the rest is dropped, and the peer stays.
            for (long sent = 0; sent < 5L * NetLimits.OutgoingBytes; sent += Chunk) Assert.True(game.Host.Send(1, data, game.H, r, reliable: false));
            Assert.InRange(game.Host.QueuedBytes(raw.Machine), NetLimits.OutgoingBytes, NetLimits.OutgoingBytes + Chunk + 64);
            var grown = Memory() - before;
            Assert.True(grown < 4L * NetLimits.OutgoingBytes, $"memory grew by {grown} bytes");
            Assert.Equal(3, game.Host.PlayerCount);
            Assert.Empty(Drain(game.Host));

            // Reliable: the first that does not fit removes the peer. The host closes the connection while the peer still
            // does not read (its writer is stuck in a write), so nothing here may read before the pair is gone.
            var memory = (MemoryTransport)game.Transport;
            Assert.Equal(2, memory.Connections);
            for (long sent = 0; sent < 3L * NetLimits.OutgoingBytes; sent += Chunk) game.Host.Send(1, data, game.H, r, reliable: true);
            game.AssertLeft(r);
            Until(() => memory.Connections == 1, ClosedWithin, "the host closing the connection");
            raw.AssertClosedWithin();
            grown = Memory() - before;
            Assert.True(grown < 4L * NetLimits.OutgoingBytes, $"memory grew by {grown} bytes");
            game.AssertStillWorks();
        }
    }

    [Fact]
    public void A_peer_that_never_reads_and_says_goodbye_is_gone_within_the_flush_time()
    {
        // The host's writer to the peer is stuck in a write, so only a bound that does not wait for the writer can end the
        // link. Silence and stalled writes take 10 s here (Patient); the close after the last frame takes StopFlush (500 ms).
        using var game = new Game();
        var memory = (MemoryTransport)game.Transport;
        var threads = NetThreads.LiveNames().Order(StringComparer.Ordinal).ToArray();
        var data = new byte[Chunk];
        var before = Memory();
        for (var round = 0; round < 5; round++)
        {
            var (raw, r) = game.RawWithPlayer();
            using (raw)
            {
                FillQueue(game, raw, r, data);
                raw.Write(new Goodbye());
                game.AssertLeft(r);
                Until(() => memory.Connections == 1, ClosedWithin, "the host closing the peer's connection");
                Until(() => NetThreads.LiveNames().Order(StringComparer.Ordinal).SequenceEqual(threads), ClosedWithin, "the peer's threads ending");
                Assert.Null(game.Host.MachineAddress(raw.Machine));
            }
        }
        var grown = Memory() - before;
        Assert.True(grown < 4L * NetLimits.OutgoingBytes, $"memory grew by {grown} bytes over 5 rounds");
        AssertNoUnexpected();
        game.AssertStillWorks();
        game.Dispose();
        AssertNoNetThreads();
    }

    [Fact]
    public void A_peer_that_never_reads_is_dropped_for_silence_while_unreliable_traffic_flows()
    {
        // Messages keep going to the peer (dropped once its queue is full) while it sends nothing: traffic one way does not
        // keep a dead link alive. Its writer is stuck, so only the watchdog notices.
        const int silence = 1500;
        var options = Patient();
        options.SilenceTimeout = TimeSpan.FromMilliseconds(silence);
        using var game = new Game(hostOptions: options);
        var memory = (MemoryTransport)game.Transport;
        var (raw, r) = game.RawWithPlayer();
        using (raw)
        {
            var data = new byte[Chunk];
            var clock = Stopwatch.StartNew();
            Until(() =>
            {
                game.Host.Send(1, data, game.H, r, reliable: false);
                return game.Host.MachineAddress(raw.Machine) is null;
            }, silence + ClosedWithin, "the silent peer's removal");
            Assert.True(clock.ElapsedMilliseconds >= silence / 2, $"removed after {clock.ElapsedMilliseconds} ms, before the silence timeout");
            game.AssertLeft(r);
            Until(() => memory.Connections == 1, ClosedWithin, "the host closing the peer's connection");
            AssertNoUnexpected();
            game.AssertStillWorks();
        }
        game.Dispose();
        AssertNoNetThreads();
    }

    /// <summary>
    /// Fills the host's queue to the raw peer with unreliable messages, by count, not by time: the pipe holds 64 KiB and
    /// nothing reads it, so the writer takes at most one frame and the rest wait until the queue refuses them. Fails
    /// with the queue's state when it is not full afterwards.
    /// </summary>
    private static void FillQueue(Game game, RawPeer raw, int r, byte[] data)
    {
        var messages = NetLimits.OutgoingBytes / data.Length + 4;   // one more than the writer can hold, and some to spare
        for (var i = 0; i < messages; i++) Assert.True(game.Host.Send(1, data, game.H, r, reliable: false), $"send {i} refused");
        var queued = game.Host.QueuedBytes(raw.Machine);
        Assert.True(queued >= NetLimits.OutgoingBytes,
            $"after {messages} messages of {data.Length} bytes the queue to machine {raw.Machine} holds {queued} bytes " +
            $"(bound {NetLimits.OutgoingBytes}); machine listed: {game.Host.MachineAddress(raw.Machine) is not null}; " +
            $"connections: {(game.Transport as MemoryTransport)?.Connections}");
    }

    [Fact]
    public void A_peer_that_pings_but_never_reads_is_dropped_when_the_host_cannot_write_to_it()
    {
        // The peer keeps sending pings, so it is never silent, but it reads nothing while messages flow to it. Only the
        // rule on a write that makes no progress for the silence timeout can end the link.
        const int silence = 1500;
        var options = Patient();
        options.SilenceTimeout = TimeSpan.FromMilliseconds(silence);
        using var game = new Game(hostOptions: options);
        var memory = (MemoryTransport)game.Transport;
        var (raw, r) = game.RawWithPlayer();
        using (raw)
        {
            var stop = false;
            Exception? pingFailure = null;
            var pinging = new Thread(() =>
            {
                // Nothing may escape a thread a test creates: it would end the test process.
                try
                {
                    while (!Volatile.Read(ref stop))
                    {
                        raw.Write(new Ping());
                        Thread.Sleep(200);
                    }
                }
                catch (Exception e) when (e is IOException or ObjectDisposedException)
                {
                    // the host closed the connection: nothing more to ping
                }
                catch (Exception e)
                {
                    pingFailure = e;
                }
            }) { IsBackground = true, Name = "test peer pings" };
            pinging.Start();
            var data = new byte[Chunk];
            var clock = Stopwatch.StartNew();
            Until(() =>
            {
                game.Host.Send(1, data, game.H, r, reliable: false);
                return game.Host.MachineAddress(raw.Machine) is null;
            }, silence + ClosedWithin, "the removal of the peer that does not read");
            Assert.True(clock.ElapsedMilliseconds >= silence / 2, $"removed after {clock.ElapsedMilliseconds} ms, before the silence timeout");
            Volatile.Write(ref stop, true);
            Assert.True(pinging.Join(ClosedWithin), "the pinging thread did not end");
            Assert.Null(pingFailure);
            game.AssertLeft(r);
            Until(() => memory.Connections == 1, ClosedWithin, "the host closing the peer's connection");
            AssertNoUnexpected();
            game.AssertStillWorks();
        }
        game.Dispose();
        AssertNoNetThreads();
    }

    private static long Memory()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        return GC.GetTotalMemory(forceFullCollection: true);
    }

    [Fact]
    public void A_flood_of_unreliable_messages_is_dropped_when_the_inbox_is_full()
    {
        using var game = new Game();
        for (var i = 0; i < 5000; i++) Assert.True(game.Host.Send(1, Bytes("u"), game.H, game.J, reliable: false));
        Until(() => game.Honest.InboxRecords == NetLimits.InboxMessages, what: "a full inbox");
        Thread.Sleep(QuietMilliseconds);   // the rest arrives and is dropped
        var got = Drain(game.Honest);
        Assert.Equal(NetLimits.InboxMessages, got.Count);
        Assert.All(got, m => Assert.Equal($"1 {game.H} {game.J} u", m));
        Assert.False(game.Honest.Lost);
        game.AssertStillWorks();
    }

    [Fact]
    public void A_program_that_stops_receiving_gets_200_alone()
    {
        // Review focus 1: B falls behind and leaves; nobody else is affected beyond the 101s.
        using var game = new Game();
        using var b = Join(game.Host, game.Transport);   // h and j wait as pending 100s, outside the inbox
        var bp = b.CreatePlayer("b");
        Assert.Equal([$"100 {bp} 0"], Collect(game.Host, 1));
        Assert.Equal([$"100 {bp} 0"], Collect(game.Honest, 1));

        for (var i = 0; i <= NetLimits.InboxMessages; i++) Assert.True(game.Honest.Send(1, Bytes(i.ToString()), game.J, bp, reliable: true));
        Until(() => b.Lost, what: "B falling behind");
        var got = Drain(b);
        var expected = new List<string> { $"100 {game.H} 0", $"100 {game.J} 0" };
        expected.AddRange(Enumerable.Range(0, NetLimits.InboxMessages).Select(i => $"1 {game.J} {bp} {i}"));
        expected.Add("200 -1 0");
        Assert.Equal(expected, got);
        Assert.False(b.Receive(out _));

        game.AssertLeft(bp);
        game.AssertStillWorks();
    }

    [Fact]
    public void A_host_that_stops_receiving_leaves_the_game_and_gets_200()
    {
        using var game = new Game();
        for (var i = 0; i <= NetLimits.InboxMessages; i++) game.Honest.Send(1, Bytes("m"), game.J, game.H, reliable: true);
        Until(() => game.Host.Lost, what: "the host falling behind");
        var got = Drain(game.Host);
        Assert.Equal(NetLimits.InboxMessages + 1, got.Count);
        Assert.Equal("200 -1 0", got[^1]);
        Assert.False(game.Host.Send(1, Bytes("x"), game.H, 0, reliable: true));
        // The host said goodbye, so the other machine takes over.
        Assert.Equal([$"101 {game.H} 0", "102 -1 0"], Collect(game.Honest, 2));
        Assert.True(game.Honest.IsHost);
    }

    [Fact]
    public void An_unexpected_exception_on_a_net_thread_ends_only_that_connection()
    {
        var memory = new MemoryTransport();
        var faulty = new FaultyTransport(memory);
        using var game = new Game(memory);
        using var broken = Join(game.Host, faulty);
        var x = broken.CreatePlayer("x");
        Assert.Equal([$"100 {x} 0"], Collect(game.Host, 1));
        Assert.Equal([$"100 {x} 0"], Collect(game.Honest, 1));
        Collect(broken, 2);

        faulty.Fault = true;
        Assert.True(game.Host.Send(1, Bytes("wake"), game.H, x, reliable: true));   // its reader throws on the next read
        Assert.Equal(["200 -1 0"], Collect(broken, 1));
        game.AssertLeft(x);
        game.AssertStillWorks();
#if DEBUG
        var errors = NetThreads.TakeUnexpected();
        Assert.IsType<InvalidOperationException>(Assert.Single(errors));
#endif
    }

    /// <summary>A transport whose connections' reads throw an exception no net thread expects, once <see cref="Fault"/> is set.</summary>
    private sealed class FaultyTransport(INetTransport inner) : INetTransport
    {
        public volatile bool Fault;

        public INetListener? Listen(IPAddress bind, int port) => inner.Listen(bind, port);

        public INetConnection? Connect(IPAddress address, int port, TimeSpan timeout) =>
            inner.Connect(address, port, timeout) is { } c ? new Connection(this, c) : null;

        private sealed class Connection(FaultyTransport owner, INetConnection inner) : INetConnection
        {
            public Stream Stream { get; } = new FaultyStream(owner, inner.Stream);

            public IPAddress RemoteAddress => inner.RemoteAddress;

            public void Dispose() => inner.Dispose();
        }

        private sealed class FaultyStream(FaultyTransport owner, Stream inner) : Stream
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
                if (owner.Fault) throw new InvalidOperationException("injected fault");
                return n;
            }

            public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
            public override void Write(ReadOnlySpan<byte> buffer) => inner.Write(buffer);
        }
    }

    // ---- a hostile host ----

    /// <summary>A welcome for machine 2 into a game of <paramref name="machines"/> machines with the given players.</summary>
    private static byte[] WelcomeBytes(PlayerInfo[] players, int machines = 2)
    {
        var listed = Enumerable.Range(1, Math.Min(machines, NetLimits.MaxMachines)).Select(Machine).ToArray();
        var bytes = FrameCodec.Write(new Welcome(2, new byte[NetLimits.SecretBytes], new byte[NetLimits.GameIdBytes], listed, players));
        if (machines <= NetLimits.MaxMachines) return bytes;

        // The codec refuses to write more than 32 machines: splice the extra ones in by hand.
        const int countAt = 4 + 1 + 4 + NetLimits.SecretBytes + NetLimits.GameIdBytes;
        var machineBytes = FrameCodec.Write(new MachineJoined(Machine(machines)))[5..];
        var playersAt = countAt + 2 + NetLimits.MaxMachines * machineBytes.Length;
        var result = bytes[..playersAt].Concat(machineBytes).Concat(bytes[playersAt..]).ToArray();
        BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(countAt), (ushort)machines);
        BinaryPrimitives.WriteInt32LittleEndian(result, result.Length - 4);
        return result;
    }

    private static readonly PlayerInfo HostPlayer = new(NetLimits.PlayerId(1, 1), "host");

    [Theory]
    [InlineData(2, 1)]   // the joiner's own block
    [InlineData(1, 0)]   // n = 0
    [InlineData(3, 1)]   // a machine not in the list
    public void Welcome_with_a_player_in_the_joiners_own_block(int machine, int n)
    {
        var transport = new MemoryTransport();
        var (joiner, host) = RawPeer.Hosting(transport, WelcomeBytes([HostPlayer, new PlayerInfo(NetLimits.PlayerId(machine, n), "bad")]));
        using (host)
        {
            Assert.Null(joiner);
            host.AssertClosedWithin();
        }
    }

    [Fact]
    public void Welcome_with_33_machines()
    {
        var transport = new MemoryTransport();
        var (joiner, host) = RawPeer.Hosting(transport, WelcomeBytes([HostPlayer], NetLimits.MaxMachines + 1));
        using (host)
        {
            Assert.Null(joiner);
            host.AssertClosedWithin();
        }
        // The same welcome with 32 machines is accepted.
        var (accepted, host32) = RawPeer.Hosting(transport, WelcomeBytes([HostPlayer], NetLimits.MaxMachines));
        using (host32)
        using (accepted)
        {
            Assert.NotNull(accepted);
        }
    }

    /// <summary>After a valid welcome the raw host writes <paramref name="bytes"/>: the joiner loses the host (200) and closes.
    /// The raw host's listener is closed first, so a probe would fail and only the protocol rule gives 200, not a migration
    /// (mutation: a broken protocol treated as a closed connection makes the joiner host with 102).</summary>
    private static void HostileHostAfterWelcome(byte[] bytes)
    {
        var transport = new MemoryTransport();
        var (joiner, host) = RawPeer.Hosting(transport, WelcomeBytes([HostPlayer]));
        using (host)
        using (joiner)
        {
            Assert.NotNull(joiner);
            host.CloseListener();
            host.Write(bytes);
            host.AssertClosedWithin();
            Until(() => joiner.Lost, what: "the joiner losing the host");
            Assert.Equal([$"100 {HostPlayer.Id} 0", "200 -1 0"], Drain(joiner));
        }
        AssertNoUnexpected();
    }

    [Fact]
    public void A_frame_only_joiners_send() =>
        HostileHostAfterWelcome(FrameCodec.Write(new Hello(NetLimits.ProtocolVersion, "game", 0)));

    [Fact]
    public void A_Rejoin_from_the_host() =>
        HostileHostAfterWelcome(FrameCodec.Write(new Rejoin(NetLimits.ProtocolVersion, 1, new byte[NetLimits.SecretBytes], [])));

    [Fact]
    public void Oversized_length() => HostileHostAfterWelcome([0xFF, 0xFF, 0xFF, 0xFF]);

    [Theory]
    [InlineData(1, 0)]   // n = 0
    [InlineData(2, 5)]   // the joiner's own block
    public void PlayerCreated_from_the_host_with_a_bad_id(int machine, int n) =>
        HostileHostAfterWelcome(FrameCodec.Write(new PlayerCreated(NetLimits.PlayerId(machine, n), "bad")));

    [Fact]
    public void Removed_gives_200()
    {
        var transport = new MemoryTransport();
        var (joiner, host) = RawPeer.Hosting(transport, WelcomeBytes([HostPlayer]));
        using (host)
        using (joiner)
        {
            Assert.NotNull(joiner);
            host.Write(new Removed());
            Assert.Equal([$"100 {HostPlayer.Id} 0", "200 -1 0"], Collect(joiner!, 2));
            Assert.True(joiner!.Lost);
            host.AssertClosedWithin();
        }
    }
}
