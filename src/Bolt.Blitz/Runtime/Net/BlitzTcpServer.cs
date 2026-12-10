using System.Net;
using System.Net.Sockets;

namespace Bolt.Blitz;

/// <summary>A listening TCP socket (bbsockets.cpp's TCPServer): accepts with the accept timeout and closes its streams when it closes.</summary>
internal sealed class BlitzTcpServer : IDisposable
{
    readonly Socket listener;
    readonly SocketTimeouts timeouts;
    readonly List<BlitzTcpStream> accepted = [];
    bool failed;
    bool disposed;

    BlitzTcpServer(Socket listener, SocketTimeouts timeouts)
    {
        this.listener = listener;
        this.timeouts = timeouts;
        Port = ((IPEndPoint)listener.LocalEndPoint!).Port;
    }

    /// <summary>The port the server listens on (the system's choice when created with port 0).</summary>
    public int Port { get; }

    /// <summary>A snapshot of the accepted streams still open, in the order they were accepted (safe to close them while walking it).</summary>
    public BlitzTcpStream[] Accepted => accepted.ToArray();

    /// <summary>Listens on <paramref name="bindAddress"/> at the port; null when that cannot be done (the port is taken, say).</summary>
    public static BlitzTcpServer? Create(int port, IPAddress bindAddress, SocketTimeouts timeouts)
    {
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            socket.Bind(new IPEndPoint(bindAddress, Ipv4.PortOf(port)));
            socket.Listen();
            socket.Blocking = false; // a connection reset between Poll and Accept must not leave Accept waiting
            return new BlitzTcpServer(socket, timeouts);
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException)
        {
            socket.Dispose();
            return null;
        }
    }

    /// <summary>The next connection, waiting up to the accept timeout (a negative one acts as 0); null when none came or the server failed before.</summary>
    public BlitzTcpStream? Accept()
    {
        if (failed || disposed) return null;
        Socket socket;
        try
        {
            if (!listener.Poll(SocketTimeouts.PollMicros(Math.Max(timeouts.AcceptMillis, 0)), SelectMode.SelectRead)) return null;
            socket = listener.Accept();
        }
        catch (SocketException e) when (e.SocketErrorCode == SocketError.WouldBlock)
        {
            return null; // the waiting connection went away after Poll saw it
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException)
        {
            failed = true;
            return null;
        }

        var stream = new BlitzTcpStream(socket, timeouts, Forget);
        accepted.Add(stream);
        return stream;
    }

    /// <summary>Called by an accepted stream as it closes.</summary>
    internal void Forget(BlitzTcpStream stream) => accepted.Remove(stream);

    /// <summary>Closes every accepted stream still open, then the listener.</summary>
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        foreach (var stream in accepted.ToArray()) stream.Dispose();
        listener.Dispose();
    }
}
