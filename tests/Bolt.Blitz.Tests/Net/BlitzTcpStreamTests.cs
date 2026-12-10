using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace Bolt.Blitz.Tests.Net;

public sealed class BlitzTcpStreamTests
{
    static (BlitzTcpStream Stream, Socket Peer) Connected(int readMillis = 500)
    {
        var (client, peer) = LoopbackSockets.Pair();
        return (new BlitzTcpStream(client, new SocketTimeouts { ReadMillis = readMillis }), peer);
    }

    /// <summary>Sends the bytes from another thread after a delay, so a read is already waiting.</summary>
    static Task SendLater(Socket peer, int delayMillis, params byte[] bytes) =>
        Task.Run(async () =>
        {
            await Task.Delay(delayMillis);
            peer.Send(bytes);
        });

    /// <summary>Waits (at most 5 s) until the condition holds, as a peer's bytes take a moment to arrive.</summary>
    static void WaitFor(Func<bool> condition)
    {
        var limit = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(limit.ElapsedMilliseconds < 5000, "the condition did not come true in 5 s");
            Thread.Sleep(5);
        }
    }

    [Fact]
    public async Task Reads_all_bytes_sent_in_two_parts()
    {
        var (stream, peer) = Connected();
        using (stream)
        using (peer)
        {
            peer.Send([1, 2]);
            var later = SendLater(peer, 50, 3, 4);
            var buffer = new byte[4];
            Assert.Equal(4, stream.Read(buffer));
            Assert.Equal([1, 2, 3, 4], buffer);
            Assert.Equal(BlitzStream.EofNot, stream.Eof);
            await later;
        }
    }

    [Fact]
    public void Read_timeout_fails_the_stream()
    {
        var (stream, peer) = Connected(readMillis: 1500);
        using (stream)
        using (peer)
        {
            var clock = Stopwatch.StartNew();
            Assert.Equal(0, stream.Read(new byte[4]));
            Assert.InRange(clock.ElapsedMilliseconds, 1400, 4000);
            Assert.Equal(BlitzStream.EofError, stream.Eof);

            clock.Restart();
            Assert.Equal(0, stream.Read(new byte[4]));
            Assert.True(clock.ElapsedMilliseconds < 500, $"took {clock.ElapsedMilliseconds} ms");
        }
    }

    [Fact]
    public void Read_timeout_zero_fails_at_once_when_nothing_waits()
    {
        var (stream, peer) = Connected(readMillis: 0);
        using (stream)
        using (peer)
        {
            var clock = Stopwatch.StartNew();
            Assert.Equal(0, stream.Read(new byte[4]));
            Assert.True(clock.ElapsedMilliseconds < 500, $"took {clock.ElapsedMilliseconds} ms");
            Assert.Equal(BlitzStream.EofError, stream.Eof);
        }
    }

    [Fact]
    public async Task Read_with_a_huge_timeout_returns_when_data_comes()
    {
        var (stream, peer) = Connected(readMillis: int.MaxValue);
        using (stream)
        using (peer)
        {
            var later = SendLater(peer, 100, 5, 6, 7, 8);
            var buffer = new byte[4];
            Assert.Equal(4, stream.Read(buffer));
            Assert.Equal([5, 6, 7, 8], buffer);
            await later;
        }
    }

    [Fact]
    public void Peer_close_gives_eof_zero_while_data_waits_then_one()
    {
        var (stream, peer) = Connected();
        using (stream)
        using (peer)
        {
            peer.Send([1, 2, 3]);
            peer.Shutdown(SocketShutdown.Send);
            WaitFor(() => stream.Available == 3);
            Assert.Equal(BlitzStream.EofNot, stream.Eof);
            Assert.Equal(3, stream.Read(new byte[3]));
            Thread.Sleep(100);
            Assert.Equal(BlitzStream.EofOk, stream.Eof);
        }
    }

    [Fact]
    public void Read_past_a_clean_close_sets_one()
    {
        var (stream, peer) = Connected();
        using (stream)
        {
            peer.Send([1, 2]);
            peer.Close();
            var buffer = new byte[4];
            Assert.Equal(2, stream.Read(buffer));
            Assert.Equal([1, 2, 0, 0], buffer);
            Assert.Equal(BlitzStream.EofOk, stream.Eof);
        }
    }

    [Fact]
    public void Reset_then_eof()
    {
        // bbsockets.cpp: readable with nothing to read is the end (1); real Blitz3D 1.98 gives 1 too (SocketOracleTests.Eof_after_reset).
        var (stream, peer) = Connected();
        using (stream)
        {
            LoopbackSockets.Reset(peer);
            Thread.Sleep(100);
            Assert.Equal(BlitzStream.EofOk, stream.Eof);
        }
    }

    [Fact]
    public void Read_meeting_a_reset_is_minus_one()
    {
        var (stream, peer) = Connected();
        using (stream)
        {
            peer.Send([1, 2]);
            LoopbackSockets.Reset(peer);
            Assert.InRange(stream.Read(new byte[4]), 0, 2);
            Assert.Equal(BlitzStream.EofError, stream.Eof);
        }
    }

    [Fact]
    public void Write_limit_fails_a_stream_whose_peer_never_reads()
    {
        var (client, peer) = LoopbackSockets.Pair();
        client.SendBufferSize = 4096;
        peer.ReceiveBufferSize = 4096;
        var huge = new byte[64 * 1024 * 1024];
        using var stream = new BlitzTcpStream(client, new SocketTimeouts { ReadMillis = 300 });
        using (peer)
        {
            // Windows takes one whole send while its send buffer is below SO_SNDBUF, however large; the next one must wait.
            var clock = Stopwatch.StartNew();
            var writes = 0;
            while (stream.Write(huge) == huge.Length) Assert.True(++writes < 4, "every write went through");
            Assert.True(clock.ElapsedMilliseconds < 3000, $"took {clock.ElapsedMilliseconds} ms");
            Assert.Equal(BlitzStream.EofError, stream.Eof);
            Assert.Equal(0, stream.Write([1]));
        }
    }

    [Fact]
    public async Task Write_to_a_slow_but_steady_reader_takes_longer_than_the_limit_and_succeeds()
    {
        // The write limit counts time with no byte going out, not the whole write: a peer that drains 1 MB, pauses 150 ms
        // (under the limit) and so on keeps a write going for far longer than ReadMillis. Windows takes the whole send at
        // once; Linux and macOS send it in parts as the peer reads. (macOS takes a burst of several hundred KB and reports
        // room again only once that has drained, so the peer drains at full speed between pauses.)
        const int burst = 1024 * 1024;
        var (client, peer) = LoopbackSockets.Pair(clientSendBuffer: 4096);
        var payload = new byte[10 * burst];
        for (var i = 0; i < payload.Length; i++) payload[i] = (byte)(i % 251);
        using var stream = new BlitzTcpStream(client, new SocketTimeouts { ReadMillis = 500 });
        using (peer)
        {
            peer.ReceiveTimeout = 5000;
            var reader = Task.Run(() =>
            {
                var got = new byte[payload.Length];
                var total = 0;
                while (total < got.Length)
                {
                    Thread.Sleep(150);
                    var end = Math.Min(total + burst, got.Length);
                    while (total < end) total += peer.Receive(got.AsSpan(total, end - total));
                }
                return got;
            });

            var clock = Stopwatch.StartNew();
            Assert.Equal(payload.Length, stream.Write(payload));
            var writeMillis = clock.ElapsedMilliseconds;
            Assert.Equal(BlitzStream.EofNot, stream.Eof);
            Assert.Equal(payload, await reader);
            if (!OperatingSystem.IsWindows())
                Assert.True(writeMillis > 1000, $"the write took {writeMillis} ms, not clearly longer than the 500 ms limit");
        }
    }

    [Fact]
    public void Writes_reach_the_peer()
    {
        var (stream, peer) = Connected();
        using (stream)
        using (peer)
        {
            Assert.Equal(3, stream.Write([7, 8, 9]));
            var buffer = new byte[3];
            peer.ReceiveTimeout = 5000;
            var got = 0;
            while (got < 3) got += peer.Receive(buffer.AsSpan(got));
            Assert.Equal([7, 8, 9], buffer);
        }
    }

    [Fact]
    public void Available_counts_waiting_bytes()
    {
        var (stream, peer) = Connected();
        using (stream)
        using (peer)
        {
            Assert.Equal(0, stream.Available);
            peer.Send([1, 2, 3, 4, 5]);
            WaitFor(() => stream.Available == 5);
            stream.Read(new byte[2]);
            Assert.Equal(3, stream.Available);
        }
    }

    [Fact]
    public void Ip_and_port_are_the_peers()
    {
        using var listener = LoopbackSockets.Listen();
        using var stream = BlitzTcpStream.Open("127.0.0.1", LoopbackSockets.PortOf(listener), 0, IPAddress.Loopback, new SocketTimeouts());
        Assert.NotNull(stream);
        using var peer = LoopbackSockets.Accept(listener);
        Assert.Equal(2130706433, stream.IP);
        Assert.Equal(LoopbackSockets.PortOf(listener), stream.Port);
        Assert.Equal(0, stream.Error);
    }

    [Fact]
    public void Open_returns_null_for_a_closed_port()
    {
        // Windows tries a refused connect again for about 2 s; the point is that it does not wait out ConnectLimitMillis.
        var port = LoopbackSockets.FreePort();
        var clock = Stopwatch.StartNew();
        Assert.Null(BlitzTcpStream.Open("127.0.0.1", port, 0, IPAddress.Loopback, new SocketTimeouts()));
        Assert.True(clock.ElapsedMilliseconds < 8000, $"took {clock.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Open_by_name_localhost()
    {
        using var listener = LoopbackSockets.Listen();
        using var stream = BlitzTcpStream.Open("localhost", LoopbackSockets.PortOf(listener), 0, IPAddress.Loopback, new SocketTimeouts());
        Assert.NotNull(stream);
        using var peer = LoopbackSockets.Accept(listener);
        Assert.Equal(2130706433, stream.IP);
        Assert.Equal(LoopbackSockets.PortOf(listener), stream.Port);
    }

    [Fact]
    public void Open_with_local_port_binds_it()
    {
        using var listener = LoopbackSockets.Listen();
        var local = LoopbackSockets.FreePort();
        using var stream = BlitzTcpStream.Open("127.0.0.1", LoopbackSockets.PortOf(listener), local, IPAddress.Loopback, new SocketTimeouts());
        Assert.NotNull(stream);
        using var peer = LoopbackSockets.Accept(listener);
        Assert.Equal(local, ((IPEndPoint)peer.RemoteEndPoint!).Port);
    }

    [Fact]
    public void Open_with_ipv6_text_is_null()
    {
        using var listener = LoopbackSockets.Listen();
        Assert.Null(BlitzTcpStream.Open("::1", LoopbackSockets.PortOf(listener), 0, IPAddress.Loopback, new SocketTimeouts()));
    }

    [Fact]
    public void Dispose_twice_is_harmless()
    {
        var (client, peer) = LoopbackSockets.Pair();
        var calls = 0;
        var stream = new BlitzTcpStream(client, new SocketTimeouts(), _ => calls++);
        using (peer)
        {
            stream.Dispose();
            stream.Dispose();
            Assert.Equal(1, calls);
            Assert.Equal(0, stream.Read(new byte[1]));
            Assert.Equal(0, stream.Write([1]));
            Assert.Equal(0, stream.Available);
        }
    }
}
