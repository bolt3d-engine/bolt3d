using System.Buffers;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace Bolt.Blitz;

/// <summary>A bound UDP socket as a Blitz stream (bbsockets.cpp's UDPStream): writes collect in an out buffer that Send sends
/// as one datagram; Receive replaces the in buffer, which reads take from. Non-blocking; every wait is a bounded Poll.</summary>
internal sealed class BlitzUdpStream : BlitzStream, IDisposable
{
    /// <summary>The largest datagram a receive takes (more than any UDP datagram can hold).</summary>
    const int ScratchSize = 65536;

    /// <summary>How many failed receives one Receive skips before it gives up as for no message (no deadline check: with
    /// timeout 0 that would drop a real datagram queued behind an unreachable echo).</summary>
    internal const int MaxSkippedPerReceive = 64;

    readonly Socket socket;
    readonly SocketTimeouts timeouts;
    readonly ArrayBufferWriter<byte> outBuffer = new();
    readonly byte[] scratch = new byte[ScratchSize];
    byte[] inBuffer = [];
    int inPosition;
    bool disposed;

    BlitzUdpStream(Socket bound, SocketTimeouts timeouts)
    {
        socket = bound;
        this.timeouts = timeouts;
        var own = (IPEndPoint)bound.LocalEndPoint!;
        MsgIP = IP = Ipv4.ToInt(own.Address);
        MsgPort = Port = own.Port;
    }

    /// <summary>The stream's own address and port (UDPStreamIP, UDPStreamPort): 0 for the address when bound to all interfaces.</summary>
    public int IP { get; }
    public int Port { get; }

    /// <summary>The last message's sender (UDPMsgIP, UDPMsgPort); the stream's own address before any message.</summary>
    public int MsgIP { get; private set; }
    public int MsgPort { get; private set; }

    /// <summary>0 while all is well, -1 once the stream failed.</summary>
    public int Error { get; private set; }

    /// <summary>Binds to <paramref name="bindAddress"/> at the port (0: the system picks); null when that cannot be done (the port is taken, say).</summary>
    public static BlitzUdpStream? Create(int port, IPAddress bindAddress, SocketTimeouts timeouts)
    {
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            socket.Bind(new IPEndPoint(bindAddress, Ipv4.PortOf(port)));
            socket.Blocking = false;
            return new BlitzUdpStream(socket, timeouts);
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException)
        {
            socket.Dispose();
            return null;
        }
    }

    int Left => inBuffer.Length - inPosition;

    public override int Read(Span<byte> buffer)
    {
        if (Error != 0) return 0;
        var n = Math.Min(buffer.Length, Left);
        inBuffer.AsSpan(inPosition, n).CopyTo(buffer);
        inPosition += n;
        return n;
    }

    public override int Write(ReadOnlySpan<byte> bytes)
    {
        if (Error != 0) return 0;
        outBuffer.Write(bytes);
        return bytes.Length;
    }

    public override int Available => Error != 0 ? 0 : Left;

    public override long Remaining => Available;

    /// <summary>UDPStream::eof: the error once there is one; else 1 when the message is read to its end (a new stream is at 1).</summary>
    public override int Eof => Error != 0 ? Error : Left == 0 ? EofOk : EofNot;

    /// <summary>Sends the out buffer as one datagram to the address and port (the stream's own port when 0) and empties it;
    /// returns its size. 0 when the stream is in error; -1 when the send fails, which fails the stream and keeps the buffer
    /// (as Blitz3D). Address 0 fails as it does on Windows. When the system has no room for the datagram (a full send buffer,
    /// on Linux and macOS) it waits for room up to the write limit, as BlitzTcpStream.Write does with no byte going out (a
    /// datagram goes out whole or not at all, so here the limit is the whole wait), where Blitz3D's blocking sendto would
    /// wait for ever.</summary>
    public int Send(int ip, int port)
    {
        if (Error != 0) return 0;
        if (ip == 0) return Error = EofError;
        var size = outBuffer.WrittenCount;
        var destination = new IPEndPoint(Ipv4.ToAddress(ip), port != 0 ? Ipv4.PortOf(port) : Port);
        var limitMillis = timeouts.WriteLimitMillis;
        var limit = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                if (socket.SendTo(outBuffer.WrittenSpan, destination) != size) return Error = EofError;
                outBuffer.Clear();
                return size;
            }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.WouldBlock) { }
            catch (Exception e) when (e is SocketException or ObjectDisposedException) { return Error = EofError; }

            var remaining = limitMillis - limit.ElapsedMilliseconds;
            if (remaining <= 0) return Error = EofError;
            try { socket.Poll(SocketTimeouts.PollMicros(remaining), SelectMode.SelectWrite); }
            catch (Exception e) when (e is SocketException or ObjectDisposedException) { return Error = EofError; }
        }
    }

    /// <summary>Waits up to the receive timeout (a negative one acts as 0) for a datagram. One came: it becomes the message to
    /// read, its sender is recorded and its IP returned. None: 0, and the previous message stays as it was. A datagram that
    /// fails to arrive (on Windows, the "port unreachable" echo of an earlier send) is skipped, up to
    /// <see cref="MaxSkippedPerReceive"/> in one call, after which it returns 0 as for no message. A failed wait fails the stream.</summary>
    public int Receive()
    {
        if (Error != 0) return 0;
        var limitMillis = Math.Max(timeouts.RecvMillis, 0);
        var limit = Stopwatch.StartNew();
        for (var skipped = 0; skipped < MaxSkippedPerReceive; skipped++)
        {
            try
            {
                if (!socket.Poll(SocketTimeouts.PollMicros(limitMillis - limit.ElapsedMilliseconds), SelectMode.SelectRead)) return 0;
            }
            catch (Exception e) when (e is SocketException or ObjectDisposedException)
            {
                Error = EofError;
                return 0;
            }

            EndPoint from = new IPEndPoint(IPAddress.Any, 0);
            int n;
            try { n = socket.ReceiveFrom(scratch, ref from); }
            catch (SocketException) { continue; } // skipped, as Blitz3D's continue; the previous message stays intact
            catch (ObjectDisposedException)
            {
                Error = EofError;
                return 0;
            }

            inBuffer = scratch[..n];
            inPosition = 0;
            var sender = (IPEndPoint)from;
            MsgIP = Ipv4.ToInt(sender.Address);
            MsgPort = sender.Port;
            return MsgIP;
        }
        return 0;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        socket.Dispose();
    }
}
