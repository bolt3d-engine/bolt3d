using System.Diagnostics;
using System.Net;
using Bolt.Blitz.NetGame;

namespace Bolt.Blitz.Tests.NetGame;

public class TransportTests
{
    public enum Kind { Tcp, Memory }

    private static readonly TimeSpan Bound = TimeSpan.FromSeconds(10);

    private static INetTransport Make(Kind kind) => kind == Kind.Tcp ? TcpTransport.Instance : new MemoryTransport();

    private static (INetListener Listener, INetConnection Client, INetConnection Server) Pair(INetTransport transport)
    {
        var listener = transport.Listen(IPAddress.Loopback, 0) ?? throw new InvalidOperationException("listen failed");
        INetConnection? server = null;
        var accept = Task.Run(() => server = listener.Accept());
        var client = transport.Connect(IPAddress.Loopback, listener.Port, Bound) ?? throw new InvalidOperationException("connect failed");
        Assert.True(Done(accept), "Accept did not return");
        return (listener, client, server ?? throw new InvalidOperationException("no server end"));
    }

    // The xUnit analyzer rejects blocking task calls in test methods; these helpers keep every wait bounded.
    private static bool Done(Task task, int milliseconds) => task.Wait(milliseconds);

    private static bool Done(Task task) => task.Wait(Bound);

    private static T Result<T>(Task<T> task) => task.GetAwaiter().GetResult();

    private static void ReadExactly(Stream stream, byte[] buffer)
    {
        var task = Task.Run(() => stream.ReadExactly(buffer));
        Assert.True(Done(task), "read did not complete");
        task.GetAwaiter().GetResult();
    }

    [Theory]
    [InlineData(Kind.Tcp)]
    [InlineData(Kind.Memory)]
    public void Bytes_written_on_one_end_are_read_on_the_other_both_ways(Kind kind)
    {
        var (listener, client, server) = Pair(Make(kind));
        using (listener) using (client) using (server)
        {
            Assert.Equal(IPAddress.Loopback, client.RemoteAddress);
            Assert.Equal(IPAddress.Loopback, server.RemoteAddress);

            client.Stream.Write([1, 2, 3, 4, 5]);
            client.Stream.Flush();
            var got = new byte[5];
            ReadExactly(server.Stream, got);
            Assert.Equal(new byte[] { 1, 2, 3, 4, 5 }, got);

            server.Stream.Write([9, 8, 7]);
            server.Stream.Flush();
            got = new byte[3];
            ReadExactly(client.Stream, got);
            Assert.Equal(new byte[] { 9, 8, 7 }, got);
        }
    }

    [Theory]
    [InlineData(Kind.Tcp)]
    [InlineData(Kind.Memory)]
    public void Listen_on_a_busy_port_returns_null(Kind kind)
    {
        var transport = Make(kind);
        using var first = transport.Listen(IPAddress.Loopback, 0);
        Assert.NotNull(first);
        Assert.Null(transport.Listen(IPAddress.Loopback, first.Port));
    }

    [Theory]
    [InlineData(Kind.Tcp)]
    [InlineData(Kind.Memory)]
    public void Connect_to_a_port_nobody_listens_on_returns_null_within_the_timeout(Kind kind)
    {
        var transport = Make(kind);
        // Find a loopback port that is free right now by binding and releasing it.
        int port;
        using (var probe = transport.Listen(IPAddress.Loopback, 0))
            port = probe!.Port;
        var watch = Stopwatch.StartNew();
        using var connection = transport.Connect(IPAddress.Loopback, port, TimeSpan.FromMilliseconds(500));
        Assert.Null(connection);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(3), $"took {watch.Elapsed}");
    }

    [Theory]
    [InlineData(Kind.Tcp)]
    [InlineData(Kind.Memory)]
    public void Dispose_unblocks_a_blocked_read_and_Accept(Kind kind)
    {
        var transport = Make(kind);
        var listener = transport.Listen(IPAddress.Loopback, 0)!;
        var accept = Task.Run(() => listener.Accept());
        Assert.False(Done(accept, 200), "Accept returned with nobody connecting");
        listener.Dispose();
        Assert.True(Done(accept), "Accept stayed blocked after Dispose");
        Assert.Null(Result(accept));
        listener.Dispose(); // idempotent

        var (l2, client, server) = Pair(transport);
        using (l2) using (server)
        {
            var read = Task.Run(() => client.Stream.ReadByte());
            Assert.False(Done(read, 200), "read returned with no data");
            client.Dispose();
            Assert.True(Done(Task.WhenAny(read)), "read stayed blocked after Dispose");
            Assert.True(read.IsFaulted || Result(read) == -1);
            if (read.IsFaulted)
                Assert.IsAssignableFrom<Exception>(read.Exception!.GetBaseException());
            client.Dispose(); // idempotent
        }
    }

    [Theory]
    [InlineData(Kind.Tcp)]
    [InlineData(Kind.Memory)]
    public void Port_reports_the_bound_port_for_port_0(Kind kind)
    {
        var transport = Make(kind);
        using var a = transport.Listen(IPAddress.Loopback, 0)!;
        using var b = transport.Listen(IPAddress.Loopback, 0)!;
        Assert.True(a.Port > 0);
        Assert.True(b.Port > 0);
        Assert.NotEqual(a.Port, b.Port);
    }

    [Fact]
    public void Memory_port_0_starts_at_50000()
    {
        using var listener = new MemoryTransport().Listen(IPAddress.Loopback, 0)!;
        Assert.Equal(50000, listener.Port);
    }

    [Fact]
    public void Cut_ends_both_ends_without_data()
    {
        var transport = new MemoryTransport();
        var (listener, client, server) = Pair(transport);
        using (listener) using (client) using (server)
        {
            Assert.Equal(1, transport.Connections);
            var readClient = Task.Run(() => ReadOrFail(client.Stream));
            var readServer = Task.Run(() => ReadOrFail(server.Stream));
            Assert.False(Done(Task.WhenAll(readClient, readServer), 200));
            transport.Cut(listener.Port);
            Assert.True(Done(Task.WhenAll(readClient, readServer)), "reads stayed blocked after Cut");
            Assert.Equal(0, transport.Connections);
            Assert.Null(listener.Accept());
            Assert.Null(transport.Connect(IPAddress.Loopback, listener.Port, Bound));
        }
    }

    private static int ReadOrFail(Stream stream)
    {
        try { return stream.ReadByte(); }
        catch (Exception e) when (e is IOException or ObjectDisposedException) { return -2; }
    }

    [Fact]
    public void A_writer_blocks_when_the_reader_does_not_read_and_Dispose_frees_it()
    {
        var transport = new MemoryTransport();
        var (listener, client, server) = Pair(transport);
        using (listener) using (server)
        {
            var write = Task.Run(() =>
            {
                try { client.Stream.Write(new byte[256 * 1024]); return true; }
                catch (Exception e) when (e is IOException or ObjectDisposedException) { return false; }
            });
            Assert.False(Done(write, 300), "256 KiB write completed although nobody reads");
            client.Dispose();
            Assert.True(Done(write), "writer stayed blocked after Dispose");
            Assert.False(Result(write));
        }
    }

    [Fact]
    public void A_writer_blocked_on_a_full_pipe_continues_when_the_peer_reads()
    {
        var transport = new MemoryTransport();
        var (listener, client, server) = Pair(transport);
        using (listener) using (client) using (server)
        {
            var data = new byte[200 * 1024];
            new Random(1).NextBytes(data);
            var write = Task.Run(() => client.Stream.Write(data));
            var got = new byte[data.Length];
            ReadExactly(server.Stream, got);
            Assert.True(Done(write));
            Assert.Equal(data, got);
        }
    }

    [Fact]
    public void Disposing_a_listener_ends_connections_nobody_accepted_but_not_accepted_ones()
    {
        var transport = new MemoryTransport();
        var (listener, accepted, acceptedServer) = Pair(transport);
        var unaccepted = transport.Connect(IPAddress.Loopback, listener.Port, Bound)!;
        Assert.Equal(2, transport.Connections);
        var read = Task.Run(() => ReadOrFail(unaccepted.Stream));
        Assert.False(Done(read, 200));
        listener.Dispose();
        Assert.True(Done(read), "a never-accepted client stayed blocked");
        Assert.Equal(1, transport.Connections);
        accepted.Stream.Write([5]);
        Assert.Equal(5, acceptedServer.Stream.ReadByte());
        accepted.Dispose();
        acceptedServer.Dispose();
    }

    [Fact]
    public void Cut_after_the_listener_is_gone_still_ends_its_connections()
    {
        var transport = new MemoryTransport();
        var (listener, client, server) = Pair(transport);
        using (client) using (server)
        {
            var port = listener.Port;
            listener.Dispose();
            Assert.Equal(1, transport.Connections);
            var read = Task.Run(() => ReadOrFail(client.Stream));
            transport.Cut(port);
            Assert.True(Done(read), "read stayed blocked after Cut");
            Assert.Equal(0, transport.Connections);
        }
    }

    [Fact]
    public void Peer_dispose_gives_end_of_stream_after_the_data()
    {
        foreach (var kind in new[] { Kind.Tcp, Kind.Memory })
        {
            var (listener, client, server) = Pair(Make(kind));
            using (listener) using (server)
            {
                client.Stream.Write([1, 2]);
                client.Dispose();
                var got = new byte[2];
                ReadExactly(server.Stream, got);
                Assert.Equal(new byte[] { 1, 2 }, got);
                Assert.Equal(-1, server.Stream.ReadByte());
            }
        }
    }
}
