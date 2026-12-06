using System.Net;
using Bolt.Blitz.NetGame;

namespace Bolt.Blitz.Tests.NetGame;

/// <summary>
/// In-memory <see cref="INetTransport"/> for tests: ports are keys of a dictionary and each connection
/// is two bounded pipes, so a peer that never reads blocks the writer as TCP does.
/// </summary>
internal sealed class MemoryTransport : INetTransport
{
    /// <summary>Bytes a pipe holds before the writer blocks.</summary>
    public const int PipeCapacity = 64 * 1024;

    private const int FirstAutoPort = 50000;

    private readonly object _gate = new();
    private readonly Dictionary<int, Listener> _listeners = [];
    private readonly Dictionary<int, List<Connection>> _madeByPort = [];
    private int _nextPort = FirstAutoPort;
    private int _connections;

    /// <summary>Live connection pairs (a pair counts until either end is disposed).</summary>
    public int Connections { get { lock (_gate) return _connections; } }

    public INetListener? Listen(IPAddress bind, int port)
    {
        lock (_gate)
        {
            if (port == 0)
            {
                while (_listeners.ContainsKey(_nextPort)) _nextPort++;
                port = _nextPort++;
            }
            else if (_listeners.ContainsKey(port)) return null;
            var listener = new Listener(this, port);
            _listeners[port] = listener;
            return listener;
        }
    }

    public INetConnection? Connect(IPAddress address, int port, TimeSpan timeout)
    {
        Listener? listener;
        lock (_gate) _listeners.TryGetValue(port, out listener);
        return listener?.Enqueue();
    }

    /// <summary>Disposes the listener on <paramref name="port"/> and every connection made through it, on both ends, without any frame.</summary>
    public void Cut(int port)
    {
        Listener? listener;
        List<Connection> made;
        lock (_gate)
        {
            _listeners.TryGetValue(port, out listener);
            made = _madeByPort.TryGetValue(port, out var list) ? [.. list] : [];
            _madeByPort.Remove(port);
        }
        listener?.Dispose();
        foreach (var connection in made) connection.Dispose();
    }

    private void Register(int port, Connection client, Connection server)
    {
        lock (_gate)
        {
            if (!_madeByPort.TryGetValue(port, out var list)) _madeByPort[port] = list = [];
            list.Add(client);
            list.Add(server);
        }
    }

    private void PairOpened() { lock (_gate) _connections++; }

    private void PairClosed() { lock (_gate) _connections--; }

    private void Unregister(Listener listener)
    {
        lock (_gate)
            if (_listeners.TryGetValue(listener.Port, out var current) && current == listener)
                _listeners.Remove(listener.Port);
    }

    private sealed class Listener(MemoryTransport owner, int port) : INetListener
    {
        private readonly object _lock = new();
        private readonly Queue<Connection> _pending = new();
        private bool _disposed;

        public int Port { get; } = port;

        public INetConnection? Accept()
        {
            lock (_lock)
            {
                while (true)
                {
                    if (_disposed) return null;
                    if (_pending.Count > 0) return _pending.Dequeue();
                    Monitor.Wait(_lock);
                }
            }
        }

        public INetConnection? Enqueue()
        {
            lock (_lock)
            {
                if (_disposed) return null;
                var up = new Pipe();
                var down = new Pipe();
                var pair = new PairState(owner);
                var client = new Connection(pair, read: down, write: up);
                var server = new Connection(pair, read: up, write: down);
                owner.PairOpened();
                client.Peer = server;
                server.Peer = client;
                owner.Register(Port, client, server);
                _pending.Enqueue(server);
                Monitor.PulseAll(_lock);
                return client;
            }
        }

        public void Dispose()
        {
            Connection[] unaccepted;
            lock (_lock)
            {
                if (_disposed) return;
                _disposed = true;
                unaccepted = [.. _pending];
                _pending.Clear();
                Monitor.PulseAll(_lock);
            }
            owner.Unregister(this);
            // Like a TCP backlog reset: connections nobody accepted end on both sides; accepted ones stay up.
            foreach (var connection in unaccepted)
            {
                connection.Dispose();
                connection.Peer?.Dispose();
            }
        }
    }

    /// <summary>Counts a pair once: it is live until the first end is disposed.</summary>
    private sealed class PairState(MemoryTransport owner)
    {
        private int _closed;

        public void Close()
        {
            if (Interlocked.Exchange(ref _closed, 1) == 0) owner.PairClosed();
        }
    }

    private sealed class Connection : INetConnection
    {
        private readonly PairState _pair;
        private readonly Pipe _read, _write;
        private int _disposed;

        public Connection(PairState pair, Pipe read, Pipe write)
        {
            _pair = pair;
            _read = read;
            _write = write;
            Stream = new PipeStream(read, write);
        }

        public Stream Stream { get; }

        /// <summary>The other end of the pair.</summary>
        public Connection? Peer { get; set; }

        public IPAddress RemoteAddress => IPAddress.Loopback;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            _write.CompleteWriting();   // the peer drains what was written, then sees the end
            _read.AbortReading();       // our blocked reads and the peer's blocked writes end
            _pair.Close();
        }
    }

    private sealed class PipeStream(Pipe read, Pipe write) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override int Read(byte[] buffer, int offset, int count) => read.Read(buffer.AsSpan(offset, count));
        public override int Read(Span<byte> buffer) => read.Read(buffer);
        public override void Write(byte[] buffer, int offset, int count) => write.Write(buffer.AsSpan(offset, count));
        public override void Write(ReadOnlySpan<byte> buffer) => write.Write(buffer);
    }

    /// <summary>One direction of a connection: a bounded ring buffer with blocking read and write.</summary>
    private sealed class Pipe
    {
        private readonly object _lock = new();
        private readonly byte[] _buffer = new byte[PipeCapacity];
        private int _head, _count;
        private bool _writingDone, _readingAborted;

        public int Read(Span<byte> destination)
        {
            if (destination.IsEmpty) return 0;
            lock (_lock)
            {
                while (true)
                {
                    if (_readingAborted) throw new ObjectDisposedException(nameof(PipeStream));
                    if (_count > 0) break;
                    if (_writingDone) return 0;
                    Monitor.Wait(_lock);
                }
                var n = Math.Min(destination.Length, _count);
                var first = Math.Min(n, _buffer.Length - _head);
                _buffer.AsSpan(_head, first).CopyTo(destination);
                _buffer.AsSpan(0, n - first).CopyTo(destination[first..]);
                _head = (_head + n) % _buffer.Length;
                _count -= n;
                Monitor.PulseAll(_lock);
                return n;
            }
        }

        public void Write(ReadOnlySpan<byte> source)
        {
            lock (_lock)
            {
                while (!source.IsEmpty)
                {
                    if (_writingDone) throw new ObjectDisposedException(nameof(PipeStream));
                    if (_readingAborted) throw new IOException("The peer closed the connection.");
                    var room = _buffer.Length - _count;
                    if (room == 0) { Monitor.Wait(_lock); continue; }
                    var n = Math.Min(room, source.Length);
                    var tail = (_head + _count) % _buffer.Length;
                    var first = Math.Min(n, _buffer.Length - tail);
                    source[..first].CopyTo(_buffer.AsSpan(tail));
                    source[first..n].CopyTo(_buffer);
                    _count += n;
                    source = source[n..];
                    Monitor.PulseAll(_lock);
                }
            }
        }

        public void CompleteWriting()
        {
            lock (_lock) { _writingDone = true; Monitor.PulseAll(_lock); }
        }

        public void AbortReading()
        {
            lock (_lock) { _readingAborted = true; Monitor.PulseAll(_lock); }
        }
    }
}
