using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace Bolt.Blitz.Tests.Net;

public sealed class BlitzTcpServerTests
{
    static BlitzTcpServer Server(int acceptMillis, int port = 0) =>
        BlitzTcpServer.Create(port, IPAddress.Loopback, new SocketTimeouts { AcceptMillis = acceptMillis })
        ?? throw new InvalidOperationException("the server could not be created");

    /// <summary>A blocking client connected to the server's port on 127.0.0.1.</summary>
    static Socket Connect(BlitzTcpServer server)
    {
        var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        client.Connect(new IPEndPoint(IPAddress.Loopback, server.Port));
        return client;
    }

    /// <summary>Accepts with a generous accept timeout, failing the test when nothing comes.</summary>
    static BlitzTcpStream AcceptOne(BlitzTcpServer server)
    {
        var clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < LoopbackSockets.AcceptLimitMillis)
        {
            if (server.Accept() is { } stream) return stream;
        }
        throw new InvalidOperationException("no connection was accepted in 5 s");
    }

    [Fact]
    public void Accept_returns_null_at_once_when_nobody_waits()
    {
        using var server = Server(acceptMillis: 0);
        var clock = Stopwatch.StartNew();
        Assert.Null(server.Accept());
        Assert.True(clock.ElapsedMilliseconds < 500, $"took {clock.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Accept_waits_up_to_the_accept_timeout()
    {
        using var server = Server(acceptMillis: 300);
        var clock = Stopwatch.StartNew();
        Assert.Null(server.Accept());
        Assert.InRange(clock.ElapsedMilliseconds, 250, 1500);

        // A thread of its own, not the thread pool: under the parallel test run the pool can be busy for longer than
        // the 300 ms the Accept waits, and the client then came too late.
        Socket? connected = null;
        var connecting = new Thread(() =>
        {
            Thread.Sleep(100);
            connected = Connect(server);
        }) { IsBackground = true };
        connecting.Start();
        using var stream = server.Accept();
        connecting.Join();
        using var client = connected!;
        Assert.NotNull(stream);
        Assert.Equal(2130706433, stream.IP);
        Assert.Equal(((IPEndPoint)client.LocalEndPoint!).Port, stream.Port);
    }

    [Fact]
    public void Negative_accept_timeout_acts_as_zero()
    {
        using var server = Server(acceptMillis: -1);
        var clock = Stopwatch.StartNew();
        Assert.Null(server.Accept());
        Assert.True(clock.ElapsedMilliseconds < 500, $"took {clock.ElapsedMilliseconds} ms");

        using var client = Connect(server);
        using var stream = AcceptOne(server);
        Assert.Equal(((IPEndPoint)client.LocalEndPoint!).Port, stream.Port);
    }

    [Fact]
    public void Port_zero_gets_a_system_port()
    {
        using var server = Server(acceptMillis: 0);
        Assert.InRange(server.Port, 1, 65535);
        using var client = Connect(server);
        using var stream = AcceptOne(server);
        Assert.Equal(2130706433, stream.IP);
    }

    [Fact]
    public void Taken_port_gives_null()
    {
        using var first = Server(acceptMillis: 0);
        Assert.Null(BlitzTcpServer.Create(first.Port, IPAddress.Loopback, new SocketTimeouts()));
    }

    [Fact]
    public void Port_of_a_closed_server_binds_again_at_once()
    {
        int port;
        using (var server = Server(acceptMillis: 0))
        {
            port = server.Port;
            using var client = Connect(server);
            var stream = AcceptOne(server);
            stream.Write([1]);
            stream.Dispose(); // the server side closes first, so its end of the connection waits in TIME_WAIT
            client.Receive(new byte[1]);
        }

        using var again = BlitzTcpServer.Create(port, IPAddress.Loopback, new SocketTimeouts());
        Assert.NotNull(again);
    }

    [Fact]
    public void Dispose_closes_accepted_streams()
    {
        var server = Server(acceptMillis: 0);
        using var client = Connect(server);
        AcceptOne(server);
        Assert.Single(server.Accepted);

        server.Dispose();
        Assert.Empty(server.Accepted);
        client.ReceiveTimeout = 5000;
        Assert.Equal(0, client.Receive(new byte[4]));
        server.Dispose();
    }

    [Fact]
    public void Closing_an_accepted_stream_removes_it_from_Accepted()
    {
        using var server = Server(acceptMillis: 0);
        using var firstClient = Connect(server);
        var first = AcceptOne(server);
        using var secondClient = Connect(server);
        var second = AcceptOne(server);
        Assert.Equal([first, second], server.Accepted);

        first.Dispose();
        Assert.Equal([second], server.Accepted);
        second.Dispose();
        Assert.Empty(server.Accepted);
    }
}
