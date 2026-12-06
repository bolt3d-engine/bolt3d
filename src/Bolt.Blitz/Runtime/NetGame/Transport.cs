using System.Net;
using System.Net.Sockets;

namespace Bolt.Blitz.NetGame;

/// <summary>One accepted or established connection carrying a byte stream.</summary>
internal interface INetConnection : IDisposable
{
    /// <summary>Blocking reads and writes; <see cref="IDisposable.Dispose"/> unblocks both (they then throw <see cref="IOException"/> or <see cref="ObjectDisposedException"/>).</summary>
    Stream Stream { get; }

    IPAddress RemoteAddress { get; }
}

/// <summary>A bound port that hands out incoming connections.</summary>
internal interface INetListener : IDisposable
{
    /// <summary>The real port after binding (the system's choice when 0 was asked for).</summary>
    int Port { get; }

    /// <summary>Blocks until a connection arrives; null once the listener is disposed.</summary>
    INetConnection? Accept();
}

/// <summary>
/// The seam between the session layer and the network: a listener and connections that carry
/// byte streams. TCP in production, in-memory pipes in tests.
/// </summary>
internal interface INetTransport
{
    /// <summary>Null when the port cannot be bound.</summary>
    INetListener? Listen(IPAddress bind, int port);

    /// <summary>Null on refusal or when <paramref name="timeout"/> passes (the attempt is then abandoned).</summary>
    INetConnection? Connect(IPAddress address, int port, TimeSpan timeout);
}

/// <summary>The TCP implementation of <see cref="INetTransport"/>.</summary>
internal sealed class TcpTransport : INetTransport
{
    public static readonly TcpTransport Instance = new();

    private TcpTransport() { }

    public INetListener? Listen(IPAddress bind, int port)
    {
        var socket = new Socket(bind.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            // No ReuseAddress: a second host on a busy port must fail.
            socket.ExclusiveAddressUse = true;
            socket.Bind(new IPEndPoint(bind, port));
            socket.Listen(NetLimits.MaxPendingConnections);
            return new TcpListener(socket);
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException)
        {
            socket.Dispose();
            return null;
        }
    }

    public INetConnection? Connect(IPAddress address, int port, TimeSpan timeout)
    {
        var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            using var cancel = new CancellationTokenSource(timeout);
            var attempt = socket.ConnectAsync(new IPEndPoint(address, port), cancel.Token).AsTask();
            // The token should end the attempt; the bounded wait guarantees the caller is released regardless.
            if (!attempt.Wait(timeout + TimeSpan.FromMilliseconds(250)))
            {
                socket.Dispose();
                attempt.ContinueWith(static t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                return null;
            }
            return new TcpConnection(socket);
        }
        catch (Exception e) when (e is AggregateException or SocketException or ObjectDisposedException or OperationCanceledException)
        {
            socket.Dispose();
            return null;
        }
    }

    private sealed class TcpListener(Socket socket) : INetListener
    {
        /// <summary>How long one wait for a connection lasts before the closed flag is looked at again.</summary>
        private const int PollMicroseconds = 50_000;

        private int _disposed;

        public int Port { get; } = ((IPEndPoint)socket.LocalEndPoint!).Port;

        public INetConnection? Accept()
        {
            // Closing a socket does not reliably wake a blocked accept on every OS, so wait in short slices.
            while (Volatile.Read(ref _disposed) == 0)
            {
                try
                {
                    if (!socket.Poll(PollMicroseconds, SelectMode.SelectRead)) continue;
                    var accepted = socket.Accept();
                    accepted.NoDelay = true;
                    return new TcpConnection(accepted);
                }
                catch (ObjectDisposedException) { return null; }
                catch (SocketException) when (Volatile.Read(ref _disposed) != 0) { return null; }
                catch (SocketException) { /* a connection reset before it was accepted: wait for the next */ }
            }
            return null;
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            socket.Dispose();
        }
    }

    private sealed class TcpConnection : INetConnection
    {
        private readonly Socket _socket;
        private int _disposed;

        public TcpConnection(Socket socket)
        {
            _socket = socket;
            RemoteAddress = ((IPEndPoint)socket.RemoteEndPoint!).Address;
            Stream = new NetworkStream(socket, ownsSocket: false);
        }

        public Stream Stream { get; }

        public IPAddress RemoteAddress { get; }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            // Shutdown first: it wakes a read blocked on another thread on every OS.
            try { _socket.Shutdown(SocketShutdown.Both); } catch (Exception e) when (e is SocketException or ObjectDisposedException) { }
            _socket.Dispose();
        }
    }
}
