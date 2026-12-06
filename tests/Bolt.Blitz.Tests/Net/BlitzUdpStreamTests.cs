using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace Bolt.Blitz.Tests.Net;

public sealed class BlitzUdpStreamTests
{
    const int Loopback = 2130706433;
    const int LimitMillis = 5000;

    static BlitzUdpStream Stream(int recvMillis = 0) => Stream(new SocketTimeouts { RecvMillis = recvMillis });

    static BlitzUdpStream Stream(SocketTimeouts timeouts) =>
        BlitzUdpStream.Create(0, IPAddress.Loopback, timeouts) ?? throw new InvalidOperationException("the stream could not be created");

    /// <summary>A plain UDP socket on 127.0.0.1 with a port the system chose.</summary>
    static Socket Peer()
    {
        var peer = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        peer.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        return peer;
    }

    static void SendTo(Socket peer, BlitzUdpStream stream, params byte[] bytes) =>
        peer.SendTo(bytes, new IPEndPoint(IPAddress.Loopback, stream.Port));

    /// <summary>The next datagram the peer gets, failing the test when none comes in 5 s.</summary>
    static byte[] ReceiveOne(Socket peer)
    {
        Assert.True(peer.Poll(LimitMillis * 1000, SelectMode.SelectRead), "no datagram came in 5 s");
        var buffer = new byte[65536];
        EndPoint from = new IPEndPoint(IPAddress.Any, 0);
        var n = peer.ReceiveFrom(buffer, ref from);
        return buffer[..n];
    }

    /// <summary>Receives with a generous timeout for a datagram already sent, then puts the stream's timeout back.</summary>
    static int ReceiveSent(BlitzUdpStream stream, SocketTimeouts timeouts)
    {
        var before = timeouts.RecvMillis;
        timeouts.RecvMillis = LimitMillis;
        try { return stream.Receive(); }
        finally { timeouts.RecvMillis = before; }
    }

    static byte[] ReadAll(BlitzUdpStream stream)
    {
        var buffer = new byte[stream.Available];
        Assert.Equal(buffer.Length, stream.Read(buffer));
        return buffer;
    }

    /// <summary>A UDP port nothing is bound to just now: bound by a probe socket, then closed.</summary>
    static int FreeUdpPort()
    {
        using var probe = Peer();
        return LoopbackSockets.PortOf(probe);
    }

    [Fact]
    public void Writes_collect_until_Send()
    {
        using var stream = Stream();
        using var peer = Peer();
        Assert.Equal(2, stream.Write([1, 2]));
        Assert.Equal(1, stream.Write([3]));
        Assert.False(peer.Poll(100_000, SelectMode.SelectRead), "a datagram came before Send");

        Assert.Equal(3, stream.Send(Loopback, LoopbackSockets.PortOf(peer)));
        Assert.Equal([1, 2, 3], ReceiveOne(peer));
        Assert.False(peer.Poll(100_000, SelectMode.SelectRead), "more than one datagram came");
    }

    [Fact]
    public void Send_empties_the_out_buffer()
    {
        using var stream = Stream();
        using var peer = Peer();
        stream.Write([1, 2]);
        Assert.Equal(2, stream.Send(Loopback, LoopbackSockets.PortOf(peer)));
        Assert.Equal([1, 2], ReceiveOne(peer));

        Assert.Equal(0, stream.Send(Loopback, LoopbackSockets.PortOf(peer)));
        Assert.Empty(ReceiveOne(peer));
        Assert.Equal(BlitzStream.EofOk, stream.Eof);
    }

    [Fact]
    public void Send_without_port_goes_to_own_port()
    {
        var timeouts = new SocketTimeouts();
        using var stream = Stream(timeouts);
        stream.Write([9]);
        Assert.Equal(1, stream.Send(Loopback, 0));

        Assert.Equal(Loopback, ReceiveSent(stream, timeouts));
        Assert.Equal(stream.Port, stream.MsgPort);
        Assert.Equal([9], ReadAll(stream));
    }

    [Fact]
    public void Send_port_keeps_its_low_16_bits()
    {
        using var stream = Stream();
        using var peer = Peer();
        stream.Write([5]);
        Assert.Equal(1, stream.Send(Loopback, LoopbackSockets.PortOf(peer) + 65536));
        Assert.Equal([5], ReceiveOne(peer));
    }

    [Fact]
    public void Send_to_zero_fails_the_stream()
    {
        using var stream = Stream();
        using var peer = Peer();
        SendTo(peer, stream, 1, 2);
        stream.Write([1]);

        stream.Send(0, LoopbackSockets.PortOf(peer));
        Assert.Equal(BlitzStream.EofError, stream.Eof);
        Assert.Equal(0, stream.Send(Loopback, LoopbackSockets.PortOf(peer)));
        Assert.False(peer.Poll(100_000, SelectMode.SelectRead), "the failed stream sent a datagram");
        Assert.Equal(0, stream.Receive());
        Assert.Equal(0, stream.Write([1]));
        Assert.Equal(0, stream.Available);
        Assert.Equal(0, stream.Read(new byte[1]));
    }

    [Fact]
    public void Receive_replaces_the_message_and_drops_the_unread_rest()
    {
        var timeouts = new SocketTimeouts();
        using var stream = Stream(timeouts);
        using var peer = Peer();
        SendTo(peer, stream, "abcd"u8.ToArray());
        SendTo(peer, stream, "xy"u8.ToArray());

        Assert.Equal(Loopback, ReceiveSent(stream, timeouts));
        Assert.Equal('a', stream.ReadByte());
        Assert.Equal(Loopback, ReceiveSent(stream, timeouts));
        Assert.Equal(2, stream.Available);
        Assert.Equal("xy"u8.ToArray(), ReadAll(stream));
        Assert.Equal(BlitzStream.EofOk, stream.Eof);
    }

    [Fact]
    public void Receive_timeout_keeps_the_old_message()
    {
        var timeouts = new SocketTimeouts { RecvMillis = 100 };
        using var stream = Stream(timeouts);
        using var peer = Peer();
        SendTo(peer, stream, "abcd"u8.ToArray());
        Assert.Equal(Loopback, ReceiveSent(stream, timeouts));
        Assert.Equal(2, stream.Read(new byte[2]));

        var clock = Stopwatch.StartNew();
        Assert.Equal(0, stream.Receive());
        Assert.InRange(clock.ElapsedMilliseconds, 70, 1500);
        Assert.Equal(BlitzStream.EofNot, stream.Eof);
        Assert.Equal("cd"u8.ToArray(), ReadAll(stream));
        Assert.Equal(Loopback, stream.MsgIP);
        Assert.Equal(LoopbackSockets.PortOf(peer), stream.MsgPort);
    }

    [Fact]
    public void Receive_waits_for_the_timeout()
    {
        using var stream = Stream(recvMillis: 300);
        var clock = Stopwatch.StartNew();
        Assert.Equal(0, stream.Receive());
        Assert.InRange(clock.ElapsedMilliseconds, 250, 2000);
        Assert.Equal(BlitzStream.EofOk, stream.Eof);
    }

    [Fact]
    public async Task Receive_takes_a_datagram_that_comes_while_it_waits()
    {
        using var stream = Stream(recvMillis: LimitMillis);
        using var peer = Peer();
        var later = Task.Run(async () =>
        {
            await Task.Delay(100);
            SendTo(peer, stream, 7);
        });
        var clock = Stopwatch.StartNew();
        Assert.Equal(Loopback, stream.Receive());
        Assert.True(clock.ElapsedMilliseconds < LimitMillis - 1000, $"took {clock.ElapsedMilliseconds} ms");
        Assert.Equal([7], ReadAll(stream));
        await later;
    }

    [Fact]
    public void Receive_zero_returns_at_once()
    {
        using var stream = Stream(recvMillis: 0);
        var clock = Stopwatch.StartNew();
        Assert.Equal(0, stream.Receive());
        Assert.True(clock.ElapsedMilliseconds < 100, $"took {clock.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Negative_recv_timeout_acts_as_zero()
    {
        var timeouts = new SocketTimeouts { RecvMillis = -500 };
        using var stream = Stream(timeouts);
        var clock = Stopwatch.StartNew();
        Assert.Equal(0, stream.Receive());
        Assert.True(clock.ElapsedMilliseconds < 100, $"took {clock.ElapsedMilliseconds} ms");
        Assert.Equal(BlitzStream.EofOk, stream.Eof);

        using var peer = Peer();
        SendTo(peer, stream, 1);
        var ip = 0;
        clock.Restart();
        while (ip == 0 && clock.ElapsedMilliseconds < LimitMillis)
        {
            ip = stream.Receive(); // each call returns at once; the datagram is taken once it has arrived
            if (ip == 0) Thread.Sleep(5);
        }
        Assert.Equal(Loopback, ip);
        Assert.Equal([1], ReadAll(stream));
    }

    [Fact]
    public void Before_any_message_MsgIP_and_MsgPort_are_the_own_address()
    {
        using var stream = Stream();
        Assert.Equal(Loopback, stream.IP);
        Assert.NotEqual(0, stream.Port);
        Assert.Equal(Loopback, stream.MsgIP);
        Assert.Equal(stream.Port, stream.MsgPort);
    }

    [Fact]
    public void Unreachable_echo_is_skipped()
    {
        var timeouts = new SocketTimeouts();
        using var stream = Stream(timeouts);
        using var peer = Peer();
        SendTo(peer, stream, "abcd"u8.ToArray());
        Assert.Equal(Loopback, ReceiveSent(stream, timeouts));
        Assert.Equal('a', stream.ReadByte());

        stream.Write([1]);
        Assert.Equal(1, stream.Send(Loopback, FreeUdpPort()));
        timeouts.RecvMillis = 200;
        Assert.Equal(0, stream.Receive());
        Assert.Equal(BlitzStream.EofNot, stream.Eof);
        Assert.Equal("bcd"u8.ToArray(), ReadAll(stream));
        Assert.Equal(LoopbackSockets.PortOf(peer), stream.MsgPort);

        SendTo(peer, stream, 2);
        Assert.Equal(Loopback, ReceiveSent(stream, timeouts));
        Assert.Equal([2], ReadAll(stream));
    }

    [Fact]
    public void New_stream_is_at_eof_one()
    {
        using var stream = Stream();
        Assert.Equal(BlitzStream.EofOk, stream.Eof);
        Assert.Equal(0, stream.Available);
        Assert.Equal(0, stream.Read(new byte[4]));
    }

    [Fact]
    public void Reads_stop_at_the_end_of_the_message()
    {
        var timeouts = new SocketTimeouts();
        using var stream = Stream(timeouts);
        using var peer = Peer();
        SendTo(peer, stream, 1, 2, 3);
        Assert.Equal(Loopback, ReceiveSent(stream, timeouts));
        var buffer = new byte[5];
        Assert.Equal(3, stream.Read(buffer));
        Assert.Equal([1, 2, 3, 0, 0], buffer);
        Assert.Equal(BlitzStream.EofOk, stream.Eof);
    }

    [Fact]
    public void Zero_length_datagram_is_a_message()
    {
        var timeouts = new SocketTimeouts();
        using var stream = Stream(timeouts);
        using var peer = Peer();
        SendTo(peer, stream, 1, 2);
        Assert.Equal(Loopback, ReceiveSent(stream, timeouts));

        SendTo(peer, stream);
        Assert.Equal(Loopback, ReceiveSent(stream, timeouts));
        Assert.Equal(0, stream.Available);
        Assert.Equal(BlitzStream.EofOk, stream.Eof);
        Assert.Equal(LoopbackSockets.PortOf(peer), stream.MsgPort);
    }

    [Fact]
    public void Create_on_a_taken_port_is_null()
    {
        using var stream = Stream();
        Assert.Null(BlitzUdpStream.Create(stream.Port, IPAddress.Loopback, new SocketTimeouts()));
    }

    [Fact]
    public void Dispose_twice_is_harmless()
    {
        var stream = Stream();
        stream.Dispose();
        stream.Dispose();
    }
}
