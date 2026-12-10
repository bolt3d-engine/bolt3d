using System.Net;
using System.Net.Sockets;

namespace Bolt.Blitz.Tests.Net;

/// <summary>Plain sockets on 127.0.0.1 for tests to talk to Bolt's streams with.</summary>
internal static class LoopbackSockets
{
    public const int AcceptLimitMillis = 5000;

    /// <summary>A listening TCP socket on 127.0.0.1 with a port the system chose.</summary>
    public static Socket Listen()
    {
        var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        listener.Listen(8);
        return listener;
    }

    public static int PortOf(Socket socket) => ((IPEndPoint)socket.LocalEndPoint!).Port;

    /// <summary>Accepts one connection, failing the test after <see cref="AcceptLimitMillis"/>.</summary>
    public static Socket Accept(Socket listener)
    {
        using var limit = new CancellationTokenSource(AcceptLimitMillis);
        return listener.AcceptAsync(limit.Token).AsTask().GetAwaiter().GetResult();
    }

    /// <summary>A connected pair: the client end (blocking, for Bolt to wrap) and the peer end. A client send buffer other
    /// than 0 is set before connecting.</summary>
    public static (Socket Client, Socket Peer) Pair(int clientSendBuffer = 0)
    {
        using var listener = Listen();
        var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        if (clientSendBuffer != 0) client.SendBufferSize = clientSendBuffer;
        client.Connect(new IPEndPoint(IPAddress.Loopback, PortOf(listener)));
        return (client, Accept(listener));
    }

    /// <summary>A port nothing listens on just now: bound by a probe socket, then closed.</summary>
    public static int FreePort()
    {
        using var probe = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        probe.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        return PortOf(probe);
    }

    /// <summary>Closes the socket with a reset (linger 0) instead of a clean close.</summary>
    public static void Reset(Socket socket)
    {
        socket.LingerState = new LingerOption(true, 0);
        socket.Close();
    }
}
