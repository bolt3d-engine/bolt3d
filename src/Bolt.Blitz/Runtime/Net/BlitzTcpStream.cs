using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace Bolt.Blitz;

/// <summary>A connected TCP socket as a Blitz stream (bbsockets.cpp's TCPStream). Non-blocking; every wait is a bounded Poll.</summary>
internal sealed class BlitzTcpStream : BlitzStream, IDisposable
{
    /// <summary>How long OpenTCPStream waits for the connection, about what Windows' connect gives up after.</summary>
    public const int ConnectLimitMillis = 21000;

    /// <summary>How long a write waits with no byte going out when the read timeout is 0 (Blitz3D would wait for ever).</summary>
    public const int DefaultWriteLimitMillis = 10000;

    readonly Socket socket;
    readonly SocketTimeouts timeouts;
    readonly Action<BlitzTcpStream>? closed;
    bool disposed;

    internal BlitzTcpStream(Socket connected, SocketTimeouts timeouts, Action<BlitzTcpStream>? closed = null)
    {
        socket = connected;
        this.timeouts = timeouts;
        this.closed = closed;
        try
        {
            if (connected.RemoteEndPoint is IPEndPoint peer)
            {
                IP = Ipv4.ToInt(peer.Address);
                Port = peer.Port;
            }
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException)
        {
            IP = Port = 0;
        }
        socket.Blocking = false;
    }

    /// <summary>The peer's address and port (TCPStreamIP, TCPStreamPort), read once when the stream is made.</summary>
    public int IP { get; }
    public int Port { get; }

    /// <summary>0 while all is well, 1 once the peer closed, -1 once the stream failed.</summary>
    public int Error { get; private set; }

    /// <summary>Connects to the server (dotted IPv4 or a name), from <paramref name="localPort"/> when it is not 0; null when that cannot be done.</summary>
    public static BlitzTcpStream? Open(string server, int serverPort, int localPort, IPAddress bindAddress, SocketTimeouts timeouts)
    {
        IPAddress address;
        if (!Ipv4.TryParseDotted(server, out address))
        {
            var found = Ipv4.Lookup(server);
            if (found.Count == 0) return null;
            address = found[0];
        }

        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            if (localPort != 0) socket.Bind(new IPEndPoint(bindAddress, Ipv4.PortOf(localPort)));
            using var limit = new CancellationTokenSource(ConnectLimitMillis);
            socket.ConnectAsync(new IPEndPoint(address, Ipv4.PortOf(serverPort)), limit.Token).AsTask().GetAwaiter().GetResult();
            return new BlitzTcpStream(socket, timeouts);
        }
        catch (Exception e) when (e is SocketException or OperationCanceledException or ObjectDisposedException)
        {
            socket.Dispose();
            return null;
        }
    }

    public override int Read(Span<byte> buffer)
    {
        if (Error != 0) return 0;
        var total = 0;
        var limit = Stopwatch.StartNew();
        while (total < buffer.Length)
        {
            var remaining = timeouts.ReadMillis > 0 ? timeouts.ReadMillis - limit.ElapsedMilliseconds : 0;
            if (!WaitReadable(remaining)) { Error = EofError; break; }
            int n;
            try { n = socket.Receive(buffer[total..]); }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.WouldBlock) { continue; }
            catch (Exception e) when (e is SocketException or ObjectDisposedException) { Error = EofError; break; }
            if (n == 0) { Error = EofOk; break; }
            total += n;
        }
        return total;
    }

    public override int Write(ReadOnlySpan<byte> bytes)
    {
        if (Error != 0) return 0;
        var sent = 0;
        var limitMillis = timeouts.WriteLimitMillis;
        var limit = Stopwatch.StartNew();
        while (sent < bytes.Length)
        {
            try
            {
                var n = socket.Send(bytes[sent..]);
                sent += n;
                if (n > 0)
                {
                    limit.Restart(); // progress: the limit counts only time with no byte going out
                    continue;
                }
            }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.WouldBlock) { }
            catch (Exception e) when (e is SocketException or ObjectDisposedException) { Error = EofError; break; }

            // Nothing taken (WouldBlock, or 0 bytes): wait for room, so the loop stays bounded by the limit.
            var remaining = limitMillis - limit.ElapsedMilliseconds;
            if (remaining <= 0) { Error = EofError; break; }
            try { socket.Poll(SocketTimeouts.PollMicros(remaining), SelectMode.SelectWrite); }
            catch (Exception e) when (e is SocketException or ObjectDisposedException) { Error = EofError; break; }
        }
        return sent;
    }

    public override int Available
    {
        get
        {
            try { return socket.Available; }
            catch (Exception e) when (e is SocketException or ObjectDisposedException)
            {
                Error = EofError;
                return 0;
            }
        }
    }

    /// <summary>TCPStream::eof: the error once there is one; else 1 when the socket is readable with nothing to read (the peer closed).</summary>
    public override int Eof
    {
        get
        {
            if (Error != 0) return Error;
            try
            {
                if (socket.Poll(0, SelectMode.SelectRead) && socket.Available == 0) Error = EofOk;
            }
            catch (Exception e) when (e is SocketException or ObjectDisposedException)
            {
                Error = EofError;
            }
            return Error;
        }
    }

    /// <summary>Waits until the socket can be read, for at most the time left (one look when none is); false when the time ran out or the wait failed.</summary>
    bool WaitReadable(long remainingMillis)
    {
        try
        {
            if (remainingMillis <= 0) return socket.Poll(0, SelectMode.SelectRead);
            var waited = Stopwatch.StartNew();
            for (var left = remainingMillis; left > 0; left = remainingMillis - waited.ElapsedMilliseconds)
            {
                if (socket.Poll(SocketTimeouts.PollMicros(left), SelectMode.SelectRead)) return true;
            }
            return false;
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException)
        {
            return false;
        }
    }

    /// <summary>Closes the socket (without lingering when the stream failed, as Blitz3D's SO_DONTLINGER) and tells the owner once.</summary>
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (Error == EofError)
        {
            try { socket.LingerState = new LingerOption(false, 0); }
            catch (Exception e) when (e is SocketException or ObjectDisposedException) { }
        }
        socket.Dispose();
        closed?.Invoke(this);
    }
}
