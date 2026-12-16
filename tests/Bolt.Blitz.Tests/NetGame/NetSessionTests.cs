using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using Bolt.Blitz.NetGame;
using static Bolt.Blitz.Tests.NetGame.NetTestKit;

namespace Bolt.Blitz.Tests.NetGame;

using Frame = Bolt.Blitz.NetGame.Frame;

[Collection(NetSessionsCollection.Name)]
public class NetSessionTests
{
    public enum Kind { Tcp, Memory }

    /// <summary>Three silence timeouts: long enough that an idle but live joiner would have been dropped without pings.</summary>
    private const int IdleMilliseconds = 1500;

    private static INetTransport Make(Kind kind) => kind == Kind.Tcp ? TcpTransport.Instance : new MemoryTransport();

    /// <summary>A host, two joiners, and one player on each machine (two on the first joiner), all known everywhere and drained.</summary>
    private sealed class ThreeMachines : IDisposable
    {
        public readonly NetSession Host, J1, J2;
        public readonly int H, A1, A2, B;

        public ThreeMachines(INetTransport transport)
        {
            Host = NetTestKit.Host(transport);
            J1 = Join(Host, transport);
            J2 = Join(Host, transport);
            H = Host.CreatePlayer("h");
            A1 = J1.CreatePlayer("a1");
            A2 = J1.CreatePlayer("a2");
            B = J2.CreatePlayer("b");
            foreach (var s in All) Until(() => s.PlayerCount == 4, what: "every player known everywhere");
            Collect(Host, 3);
            Collect(J1, 2);
            Collect(J2, 3);
        }

        public NetSession[] All => [Host, J1, J2];

        public void Dispose()
        {
            foreach (var s in All) s.Dispose();
        }
    }

    // ---- starting ----

    [Theory]
    [InlineData(Kind.Tcp)]
    [InlineData(Kind.Memory)]
    public void Host_then_join_gives_host_and_joiner(Kind kind)
    {
        var transport = Make(kind);
        using var host = NetTestKit.Host(transport);
        Assert.True(host.IsHost);
        Assert.Equal("game", host.GameName);
        Assert.Equal(NetLimits.GameIdBytes, host.GameId.Length);

        using var joiner = NetSession.Join("game", IPAddress.Loopback, host.Port, Options(), transport, out var refused);
        Assert.Null(refused);
        Assert.NotNull(joiner);
        Assert.False(joiner.IsHost);
        Assert.Equal(host.GameId, joiner.GameId);
        Assert.NotEqual(0, joiner.Port);   // its migration listener

        // Every port of the range busy: a second host on the same port gets none.
        var busy = new List<INetListener>();
        try
        {
            for (var p = host.Port + 1; p < host.Port + NetLimits.PortCount && p <= IPEndPoint.MaxPort; p++)
            {
                if (transport.Listen(IPAddress.Loopback, p) is { } l) busy.Add(l);
            }
            var options = Options();
            options.Port = host.Port;
            Assert.Null(NetSession.Host("game", options, transport));
        }
        finally
        {
            foreach (var l in busy) l.Dispose();
        }
    }

    [Fact]
    public void Host_takes_the_next_port_when_the_first_is_busy()
    {
        var transport = new MemoryTransport();
        using var first = NetTestKit.Host(transport);
        var options = Options();
        options.Port = first.Port;
        using var second = NetTestKit.Host(transport, options: options);
        Assert.Equal(first.Port + 1, second.Port);
    }

    [Fact]
    public void A_game_name_over_255_bytes_cannot_host_or_join()
    {
        var transport = new MemoryTransport();
        var name = new string('n', NetLimits.MaxNameBytes + 1);
        Assert.Null(NetSession.Host(name, Options(), transport));
        using var host = NetTestKit.Host(transport);
        Assert.Null(NetSession.Join(name, IPAddress.Loopback, host.Port, Options(), transport, out var refused));
        Assert.Null(refused);
        using var longest = NetTestKit.Host(transport, new string('n', NetLimits.MaxNameBytes));
    }

    [Fact]
    public void Join_with_another_name_is_refused_NameDiffers()
    {
        var transport = new MemoryTransport();
        using var host = NetTestKit.Host(transport, "Tanks");
        Assert.Null(NetSession.Join("Ships", IPAddress.Loopback, host.Port, Options(), transport, out var refused));
        Assert.Equal(RefuseReason.NameDiffers, refused);
    }

    [Fact]
    public void Join_is_case_sensitive()
    {
        var transport = new MemoryTransport();
        using var host = NetTestKit.Host(transport, "Tanks");
        Assert.Null(NetSession.Join("tanks", IPAddress.Loopback, host.Port, Options(), transport, out var refused));
        Assert.Equal(RefuseReason.NameDiffers, refused);
    }

    [Fact]
    public void Join_with_another_version_is_refused_VersionDiffers()
    {
        var transport = new MemoryTransport();
        using var host = NetTestKit.Host(transport);
        using var raw = transport.Connect(IPAddress.Loopback, host.Port, TimeSpan.FromSeconds(5))!;
        Write(raw, new Hello(NetLimits.ProtocolVersion + 1, "game", 0));
        var refuse = Assert.IsType<Refuse>(Read(raw));
        Assert.Equal(RefuseReason.VersionDiffers, refuse.Reason);
        Assert.Null(Read(raw));   // and the host ends the connection
    }

    [Fact]
    public void Join_where_nothing_listens_returns_null_in_time()
    {
        int port;
        using (var probe = TcpTransport.Instance.Listen(IPAddress.Loopback, 0)!) port = probe.Port;
        var clock = Stopwatch.StartNew();
        Assert.Null(NetSession.Join("game", IPAddress.Loopback, port, Options(), TcpTransport.Instance, out var refused));
        Assert.Null(refused);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(3), $"took {clock.Elapsed}");
        AssertNoNetThreads();
    }

    [Fact]
    public void The_33rd_machine_is_refused_GameFull()
    {
        var transport = new MemoryTransport();
        using var host = NetTestKit.Host(transport);
        var joiners = new List<NetSession>();
        try
        {
            for (var i = 1; i < NetLimits.MaxMachines; i++) joiners.Add(Join(host, transport));
            Assert.Null(NetSession.Join("game", IPAddress.Loopback, host.Port, Options(), transport, out var refused));
            Assert.Equal(RefuseReason.GameFull, refused);

            // Machines that left no longer count.
            joiners[0].Dispose();
            NetSession? again = null;
            Until(() => (again = NetSession.Join("game", IPAddress.Loopback, host.Port, Options(), transport, out _)) != null, what: "a free place");
            joiners.Add(again!);
        }
        finally
        {
            foreach (var j in joiners) j.Dispose();
        }
    }

    // ---- players ----

    [Fact]
    public void Player_ids_are_machine_times_65536_plus_n_and_never_reused()
    {
        var transport = new MemoryTransport();
        using var host = NetTestKit.Host(transport);
        Assert.Equal(65537, host.CreatePlayer("a"));
        Assert.Equal(65538, host.CreatePlayer("b"));
        host.DeletePlayer(65538);
        Assert.Equal(65539, host.CreatePlayer("c"));
        using var joiner = Join(host, transport);
        Assert.Equal(131073, joiner.CreatePlayer("j"));
    }

    [Fact]
    public void A_new_remote_player_arrives_as_100_with_its_id_and_name()
    {
        var transport = new MemoryTransport();
        using var host = NetTestKit.Host(transport);
        using var joiner = Join(host, transport);
        var j = joiner.CreatePlayer("jo");
        Until(() => host.PlayerCount == 1, what: "the player reaching the host");

        Assert.Equal("<unknown>", host.PlayerName(j));
        Assert.False(host.PlayerLocal(j));
        Assert.Equal(["100 131073 0"], Collect(host, 1));
        Assert.Equal("jo", host.PlayerName(j));
        Assert.False(host.PlayerLocal(j));
        Assert.True(joiner.PlayerLocal(j));
        Assert.Equal("jo", joiner.PlayerName(j));
        Assert.Equal("<all>", host.PlayerName(0));
    }

    [Fact]
    public void A_joiner_receives_100_for_every_player_already_in_the_game()
    {
        var transport = new MemoryTransport();
        using var host = NetTestKit.Host(transport);
        var a = host.CreatePlayer("a");
        var b = host.CreatePlayer("b");
        using var joiner = Join(host, transport);
        // At once in the table, with their 100s pending.
        Assert.Equal("a", joiner.PlayerName(a));
        Assert.Equal("b", joiner.PlayerName(b));
        Assert.Equal([$"100 {a} 0", $"100 {b} 0"], Drain(joiner));
    }

    [Fact]
    public void Pending_new_players_come_before_older_messages()
    {
        // Mutation: fails if Receive looks at the inbox before the pending new players.
        var transport = new MemoryTransport();
        using var host = NetTestKit.Host(transport);
        var a = host.CreatePlayer("a");
        using var joiner = Join(host, transport);
        joiner.CreatePlayer("j");
        Until(() => host.PlayerCount == 2, what: "the joiner's player at the host");
        Assert.True(host.Send(1, Bytes("old"), a, 0, reliable: true));
        var b = host.CreatePlayer("b");
        Until(() => joiner.PlayerCount == 3, what: "the message and the new player at the joiner");

        // The welcome's player was pending before the message arrived; it comes first.
        Assert.Equal([$"100 {a} 0", $"1 {a} 0 old", $"100 {b} 0"], Drain(joiner));
    }

    [Fact]
    public void A_player_created_after_a_message_is_announced_after_it()
    {
        // The inbox keeps arrival order: a created record is applied when Receive reaches it (multiplay.cpp's loop).
        var transport = new MemoryTransport();
        using var host = NetTestKit.Host(transport);
        var a = host.CreatePlayer("a");
        using var joiner = Join(host, transport);
        joiner.CreatePlayer("j");
        Assert.Equal([$"100 {a} 0"], Drain(joiner));
        Until(() => host.PlayerCount == 2, what: "the joiner's player at the host");
        host.Send(1, Bytes("m"), a, 0, reliable: true);
        var b = host.CreatePlayer("b");
        Until(() => joiner.PlayerCount == 3, what: "both at the joiner");
        Assert.Equal("<unknown>", joiner.PlayerName(b));
        Assert.Equal([$"1 {a} 0 m", $"100 {b} 0"], Drain(joiner));
        Assert.Equal("b", joiner.PlayerName(b));
    }

    [Fact]
    public void Delete_gives_101_with_the_id_and_the_name_goes_unknown_after()
    {
        var transport = new MemoryTransport();
        using var host = NetTestKit.Host(transport);
        using var joiner = Join(host, transport);
        var j = joiner.CreatePlayer("jo");
        Assert.Equal([$"100 {j} 0"], Collect(host, 1));

        joiner.DeletePlayer(j);
        Assert.Equal("<unknown>", joiner.PlayerName(j));
        Assert.False(joiner.PlayerLocal(j));
        Until(() => host.PlayerCount == 0, what: "the deletion at the host");
        Assert.Equal("jo", host.PlayerName(j));   // the table changes inside Receive only
        Assert.Equal([$"101 {j} 0"], Collect(host, 1));
        Assert.Equal("<unknown>", host.PlayerName(j));
    }

    [Fact]
    public void Deleting_a_remote_player_only_forgets_it_here()
    {
        var transport = new MemoryTransport();
        using var host = NetTestKit.Host(transport);
        var a = host.CreatePlayer("a");
        using var joiner = Join(host, transport);
        var j = joiner.CreatePlayer("j");
        Assert.Equal([$"100 {a} 0"], Drain(joiner));
        Assert.Equal([$"100 {j} 0"], Collect(host, 1));

        joiner.DeletePlayer(a);
        Assert.Equal("<unknown>", joiner.PlayerName(a));
        Assert.Equal("a", host.PlayerName(a));
        Assert.True(host.PlayerLocal(a));
        Assert.True(joiner.Send(1, Bytes("still"), j, a, reliable: true));   // the network still knows it
        Assert.Equal([$"1 {j} {a} still"], Collect(host, 1));
        Assert.True(host.Send(2, Bytes("back"), a, j, reliable: true));
        Assert.Equal([$"2 {a} {j} back"], Collect(joiner, 1));
        Thread.Sleep(QuietMilliseconds);
        Assert.Empty(Drain(host));
        Assert.Equal(2, host.PlayerCount);
    }

    [Fact]
    public void Deleting_an_unknown_id_does_nothing()
    {
        var transport = new MemoryTransport();
        using var host = NetTestKit.Host(transport);
        var a = host.CreatePlayer("a");
        using var joiner = Join(host, transport);
        Assert.Equal([$"100 {a} 0"], Drain(joiner));
        host.DeletePlayer(0);
        host.DeletePlayer(a + 1);
        host.DeletePlayer(-1);
        Assert.Equal("a", host.PlayerName(a));
        Thread.Sleep(QuietMilliseconds);
        Assert.Empty(Drain(joiner));
        Assert.Equal(1, joiner.PlayerCount);
    }

    [Fact]
    public void CreatePlayer_fails_beyond_64_live_and_for_a_name_over_255_bytes()
    {
        var transport = new MemoryTransport();
        using var host = NetTestKit.Host(transport);
        var ids = new List<int>();
        for (var i = 0; i < NetLimits.MaxLivePlayersPerMachine; i++)
        {
            var id = host.CreatePlayer("p" + i);
            Assert.NotEqual(0, id);
            ids.Add(id);
        }
        Assert.Equal(0, host.CreatePlayer("one too many"));
        host.DeletePlayer(ids[0]);
        Assert.NotEqual(0, host.CreatePlayer("again"));
        host.DeletePlayer(ids[1]);
        Assert.Equal(0, host.CreatePlayer(new string('x', NetLimits.MaxNameBytes + 1)));
        Assert.NotEqual(0, host.CreatePlayer(new string('x', NetLimits.MaxNameBytes)));
    }

    // ---- messages ----

    [Fact]
    public void Broadcast_reaches_every_other_machine_once_and_not_the_sender()
    {
        // Mutation: fails if the host stops forwarding (J2 gets nothing).
        using var m = new ThreeMachines(new MemoryTransport());
        Assert.True(m.J1.Send(1, Bytes("x"), m.A1, 0, reliable: true));
        Assert.Equal([$"1 {m.A1} 0 x"], Collect(m.Host, 1));
        Assert.Equal([$"1 {m.A1} 0 x"], Collect(m.J2, 1));
        Thread.Sleep(QuietMilliseconds);
        Assert.Empty(Drain(m.J1));     // the sender's machine, with two local players, sees nothing
        Assert.Empty(Drain(m.Host));   // once only
        Assert.Empty(Drain(m.J2));
    }

    [Fact]
    public void A_message_to_one_player_reaches_only_its_machine()
    {
        // Mutation: fails if the host stops forwarding to the owner of `to`.
        using var m = new ThreeMachines(new MemoryTransport());
        Assert.True(m.J1.Send(3, Bytes("p"), m.A2, m.B, reliable: true));
        Assert.Equal([$"3 {m.A2} {m.B} p"], Collect(m.J2, 1));
        Assert.True(m.Host.Send(4, Bytes("q"), m.H, m.A1, reliable: false));
        Assert.Equal([$"4 {m.H} {m.A1} q"], Collect(m.J1, 1));
        Thread.Sleep(QuietMilliseconds);
        Assert.Empty(Drain(m.Host));
        Assert.Empty(Drain(m.J1));
        Assert.Empty(Drain(m.J2));
    }

    [Fact]
    public void Messages_from_one_sender_keep_their_order()
    {
        using var m = new ThreeMachines(new MemoryTransport());
        const int count = 500;
        for (var i = 0; i < count; i++) Assert.True(m.J1.Send(1, Bytes(i.ToString()), m.A1, 0, reliable: true));
        var expected = Enumerable.Range(0, count).Select(i => $"1 {m.A1} 0 {i}").ToList();
        Assert.Equal(expected, Collect(m.Host, count));
        Assert.Equal(expected, Collect(m.J2, count));
    }

    [Fact]
    public void Send_returns_0_for_a_from_that_is_not_local_for_an_unknown_to_and_for_data_over_the_limit()
    {
        var transport = new MemoryTransport();
        using var host = NetTestKit.Host(transport);
        var h = host.CreatePlayer("h");
        using var joiner = Join(host, transport);
        var j = joiner.CreatePlayer("j");
        Until(() => host.PlayerCount == 2, what: "the joiner's player at the host");
        Assert.Equal([$"100 {h} 0"], Drain(joiner));

        Assert.False(host.Send(1, Bytes("d"), j, 0, reliable: true));        // remote from
        Assert.False(host.Send(1, Bytes("d"), 999, 0, reliable: true));      // unknown from
        Assert.False(host.Send(1, Bytes("d"), 0, 0, reliable: true));
        Assert.False(host.Send(1, Bytes("d"), h, 777777, reliable: true));   // unknown to
        Assert.False(host.Send(1, new byte[NetLimits.MaxDataBytes + 1], h, 0, reliable: true));
        Assert.True(host.Send(1, [], h, h, reliable: true));                 // to a local player: accepted, nothing sent
        Assert.True(host.Send(2, new byte[NetLimits.MaxDataBytes], h, 0, reliable: true));

        NetMessage got = default;
        Until(() => joiner.Receive(out got), what: "the largest message");
        Assert.Equal(2, got.Type);
        Assert.Equal(NetLimits.MaxDataBytes, got.Data.Length);
        Thread.Sleep(QuietMilliseconds);
        Assert.Empty(Drain(joiner));
    }

    [Fact]
    public void Send_to_a_player_whose_100_is_still_waiting_returns_1()
    {
        var transport = new MemoryTransport();
        using var host = NetTestKit.Host(transport);
        var h = host.CreatePlayer("h");
        using var joiner = Join(host, transport);
        var j = joiner.CreatePlayer("j");
        Until(() => host.PlayerCount == 2, what: "the joiner's player at the host");
        Assert.Equal("<unknown>", host.PlayerName(j));
        Assert.True(host.Send(1, Bytes("x"), h, j, reliable: true));
        Assert.Equal([$"100 {h} 0", $"1 {h} {j} x"], Collect(joiner, 2));
    }

    [Fact]
    public void Type_travels_as_a_signed_byte()
    {
        var transport = new MemoryTransport();
        using var host = NetTestKit.Host(transport);
        var h = host.CreatePlayer("h");
        using var joiner = Join(host, transport);
        joiner.CreatePlayer("j");
        Assert.Equal([$"100 {h} 0"], Drain(joiner));
        Until(() => host.PlayerCount == 2, what: "the joiner's player at the host");
        host.Send(200, Bytes("a"), h, 0, reliable: true);
        host.Send(256 + 5, Bytes("b"), h, 0, reliable: true);
        Assert.Equal([$"-56 {h} 0 a", $"5 {h} 0 b"], Collect(joiner, 2));
    }

    [Fact]
    public void Type_0_is_swallowed()
    {
        var transport = new MemoryTransport();
        using var host = NetTestKit.Host(transport);
        var h = host.CreatePlayer("h");
        using var joiner = Join(host, transport);
        joiner.CreatePlayer("j");
        Assert.Equal([$"100 {h} 0"], Drain(joiner));
        Until(() => host.PlayerCount == 2, what: "the joiner's player at the host");
        host.Send(0, Bytes("a"), h, 0, reliable: true);
        host.Send(7, Bytes("b"), h, 0, reliable: true);
        var h2 = host.CreatePlayer("h2");
        Until(() => joiner.PlayerCount == 3, what: "everything at the joiner");

        Assert.True(joiner.Receive(out var m));
        Assert.Equal($"7 {h} 0 b", Show(m));
        Assert.Equal([$"100 {h2} 0"], Drain(joiner));
    }

    [Fact]
    public void A_machine_without_local_players_gets_system_messages_but_no_user_messages()
    {
        var transport = new MemoryTransport();
        using var host = NetTestKit.Host(transport);
        var h = host.CreatePlayer("h");
        using var joiner = Join(host, transport);
        Assert.Equal([$"100 {h} 0"], Drain(joiner));
        host.Send(1, Bytes("x"), h, 0, reliable: true);
        var h2 = host.CreatePlayer("h2");
        Until(() => joiner.PlayerCount == 2, what: "the new player at the joiner");
        host.DeletePlayer(h2);
        Until(() => joiner.PlayerCount == 1, what: "the deletion at the joiner");
        Assert.Equal([$"100 {h2} 0", $"101 {h2} 0"], Drain(joiner));
    }

    [Fact]
    public void A_message_from_a_local_player_is_never_handed_out()
    {
        // Mutation: fails if Receive's local-sender filter is removed (multiplay.cpp: `if( p && !p->remote ) continue`).
        var transport = new MemoryTransport();
        using var fake = new FakeHost(transport);
        using var joiner = fake.Accept(out var connection);
        var j = joiner.CreatePlayer("j");
        Assert.Equal(new PlayerCreated(j, "j"), ReadSkippingPings(connection));
        Write(connection, new Message(j, 0, 1, true, Bytes("echo")));
        Write(connection, new Message(FakeHost.Player, 0, 2, true, Bytes("ok")));
        Assert.Equal([$"100 {FakeHost.Player} 0", $"2 {FakeHost.Player} 0 ok"], Collect(joiner, 2));
        Thread.Sleep(QuietMilliseconds);
        Assert.Empty(Drain(joiner));
        fake.Dispose();   // the fake host never answers a goodbye: closing it first spares the joiner's wait for an answer
    }

    // ---- machines leaving ----

    [Fact]
    public void A_joiner_that_leaves_gives_101_for_each_of_its_players()
    {
        using var m = new ThreeMachines(new MemoryTransport());
        m.J1.Dispose();
        Assert.Equal([$"101 {m.A1} 0", $"101 {m.A2} 0"], Collect(m.Host, 2));
        Assert.Equal([$"101 {m.A1} 0", $"101 {m.A2} 0"], Collect(m.J2, 2));
        Assert.Equal(2, m.Host.PlayerCount);
    }

    [Fact]
    public void A_cut_joiner_gives_101()
    {
        using var m = new ThreeMachines(new MemoryTransport());
        m.J2.TestCutConnections();
        Assert.Equal([$"101 {m.B} 0"], Collect(m.Host, 1));
        Assert.Equal([$"101 {m.B} 0"], Collect(m.J1, 1));
        Assert.Equal(["200 -1 0"], Collect(m.J2, 1));
    }

    [Fact]
    public void Silence_is_noticed()
    {
        // Silence and pings shorter than the kit's, so the test does not wait 3 s for the silence it tests.
        var options = Options();
        options.SilenceTimeout = TimeSpan.FromMilliseconds(500);
        options.PingAfter = TimeSpan.FromMilliseconds(200);
        var transport = new MemoryTransport();
        using var host = NetTestKit.Host(transport, options: options);
        using var joiner = Join(host, transport, options: options);
        var j = joiner.CreatePlayer("j");
        Until(() => host.PlayerCount == 1, what: "the joiner's player at the host");
        var (raw, welcome) = RawJoin(transport, host.Port);
        using (raw)
        {
            var r = NetLimits.PlayerId(welcome.Machine, 1);
            Write(raw, new PlayerCreated(r, "raw"));
            Assert.Equal([$"100 {j} 0", $"100 {r} 0"], Collect(host, 2));

            // The raw machine says nothing more; the idle joiner's thread pings.
            Assert.Equal([$"101 {r} 0"], Collect(host, 1, 5000));
            Thread.Sleep(IdleMilliseconds);
            Assert.Empty(Drain(host));
            Assert.False(joiner.Lost);
            Assert.Equal(1, host.PlayerCount);
            Assert.Null(ReadUntilEnd(raw));
        }
    }

    private static Frame? ReadUntilEnd(INetConnection connection)
    {
        Frame? frame;
        do frame = Read(connection); while (frame is not null && frame is not Goodbye);
        return frame;
    }

    [Fact]
    public void Host_loss_gives_200_and_then_sends_and_receives_return_0()
    {
        var transport = new MemoryTransport();
        using var fake = new FakeHost(transport);
        using var joiner = fake.Accept(out var connection);
        var j = joiner.CreatePlayer("j");
        Assert.Equal(new PlayerCreated(j, "j"), ReadSkippingPings(connection));
        connection.Stream.Write([1, 0, 0, 0, 0xEE]);   // a frame of an unknown kind: the host broke the protocol
        Assert.Equal([$"100 {FakeHost.Player} 0", "200 -1 0"], Collect(joiner, 2));
        Assert.True(joiner.Lost);
        Assert.False(joiner.Send(1, Bytes("x"), j, 0, reliable: true));
        Assert.False(joiner.Receive(out _));
    }

    // ---- stopping ----

    [Fact]
    public void Leaving_loses_nothing_that_was_sent_before()
    {
        // TCP: closing a socket with unread inbound bytes resets the connection and the peer can lose what it had not
        // read yet. The joiner receives a stream from the host while it leaves; its goodbye must still arrive after its messages.
        const int count = 300;
        var transport = TcpTransport.Instance;
        using var host = NetTestKit.Host(transport);
        var h = host.CreatePlayer("h");
        var joiner = Join(host, transport);
        var j = joiner.CreatePlayer("j");
        Until(() => host.PlayerCount == 2, what: "the joiner's player at the host");
        Assert.Equal([$"100 {j} 0"], Drain(host));

        var filler = new byte[1024];
        for (var i = 0; i < count; i++) host.Send(9, filler, h, 0, reliable: true);
        for (var i = 0; i < count; i++) joiner.Send(1, Bytes(i.ToString()), j, 0, reliable: true);
        joiner.Dispose();

        var expected = Enumerable.Range(0, count).Select(i => $"1 {j} 0 {i}").Append($"101 {j} 0").ToList();
        Assert.Equal(expected, Collect(host, count + 1));
    }

    [Fact]
    public void Dispose_frees_the_port_and_leaves_no_thread()
    {
        var transport = TcpTransport.Instance;
        var host = NetTestKit.Host(transport);
        var port = host.Port;
        var options = Options();
        options.Port = port;

        // Host leaves first.
        var j1 = Join(host, transport);
        var j2 = Join(host, transport);
        j1.CreatePlayer("a");
        j2.CreatePlayer("b");
        Until(() => host.PlayerCount == 2, what: "both players at the host");
        host.Dispose();
        j1.Dispose();
        j2.Dispose();
        host = NetTestKit.Host(transport, options: options);
        Assert.Equal(port, host.Port);

        // Joiners leave first.
        j1 = Join(host, transport);
        j2 = Join(host, transport);
        j1.Dispose();
        j2.Dispose();
        host.Dispose();
        host = NetTestKit.Host(transport, options: options);
        Assert.Equal(port, host.Port);
        host.Dispose();
        host.Dispose();   // idempotent
        AssertNoNetThreads();
    }

    /// <summary>A host played by hand: it welcomes one joiner as machine 2 into a game with one host player.</summary>
    private sealed class FakeHost(INetTransport transport) : IDisposable
    {
        public const int Player = 65537;

        private readonly INetListener _listener = transport.Listen(IPAddress.Loopback, 0)!;
        private INetConnection? _connection;

        public NetSession Accept(out INetConnection connection)
        {
            var accepted = OnOwnThread(() =>
            {
                var c = _listener.Accept()!;
                Assert.IsType<Hello>(FrameCodec.Read(c.Stream));
                var machines = new[]
                {
                    new MachineInfo(1, [127, 0, 0, 1], _listener.Port, SHA256.HashData(new byte[NetLimits.SecretBytes])),
                    new MachineInfo(2, [127, 0, 0, 1], 0, SHA256.HashData(new byte[NetLimits.SecretBytes])),
                };
                Write(c, new Welcome(2, new byte[NetLimits.SecretBytes], new byte[NetLimits.GameIdBytes], machines, [new PlayerInfo(Player, "host")]));
                return c;
            });
            var joiner = NetSession.Join("game", IPAddress.Loopback, _listener.Port, Options(), transport, out var refused);
            Assert.Null(refused);
            Assert.True(accepted.Wait(5000));
            connection = _connection = accepted.Result;
            return joiner ?? throw new InvalidOperationException("Join failed");
        }

        public void Dispose()
        {
            _connection?.Dispose();
            _listener.Dispose();
        }
    }
}
