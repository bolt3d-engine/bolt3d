namespace Bolt.Blitz.NetGame;

internal sealed partial class NetSession
{
    /// <summary>What an inbox record tells the program.</summary>
    internal enum InboxKind { Created, Deleted, Message, NowHost, Lost }

    /// <summary>
    /// One thing that arrived for the program, in arrival order. <see cref="Name"/> is set for <see cref="InboxKind.Created"/>;
    /// <see cref="From"/>, <see cref="To"/>, <see cref="Type"/> and <see cref="Data"/> for messages (From also for players).
    /// </summary>
    internal readonly record struct InboxRecord(InboxKind Kind, int From, int To, int Type, byte[] Data, string Name)
    {
        public static InboxRecord Created(int id, string name) => new(InboxKind.Created, id, 0, 0, [], name);

        public static InboxRecord Deleted(int id) => new(InboxKind.Deleted, id, 0, 0, [], "");

        public static InboxRecord Of(Message m) => new(InboxKind.Message, m.From, m.To, m.Type, m.Data, "");

        public static readonly InboxRecord Lost = new(InboxKind.Lost, 0, 0, 0, [], "");
    }

    /// <summary>
    /// The records waiting for <see cref="Receive"/>: filled by the reader threads, emptied by the program. Its own lock is a
    /// leaf (nothing else is locked while it is held). Unbounded in this version; the bounds and their overflow rules go here.
    /// </summary>
    internal sealed class Inbox
    {
        private readonly object _lock = new();
        private readonly Queue<InboxRecord> _records = new();

        /// <summary>False when the record does not fit (never, until the bounds exist).</summary>
        public bool TryAdd(InboxRecord record)
        {
            lock (_lock) _records.Enqueue(record);
            return true;
        }

        public bool TryTake(out InboxRecord record)
        {
            lock (_lock) return _records.TryDequeue(out record);
        }
    }

    /// <summary>What <see cref="OutgoingQueue.Take"/> found.</summary>
    internal enum TakeResult { Frame, Timeout, Closed }

    /// <summary>
    /// The encoded frames waiting for one connection's writer thread. Its lock is a leaf. A queue ends in one of two ways:
    /// <see cref="AddLast"/> (an orderly last frame, after which nothing more is accepted) or <see cref="Close"/> (at once,
    /// dropping what waits). Unbounded in this version; the 4 MiB bound and its overflow rule go here.
    /// </summary>
    internal sealed class OutgoingQueue
    {
        private readonly object _lock = new();
        private readonly Queue<byte[]> _frames = new();
        private bool _lastAdded, _closed;
        private byte[]? _last;

        /// <summary>Queues an encoded frame; false once the queue has its last frame or is closed.</summary>
        public bool TryAdd(byte[] frame)
        {
            lock (_lock)
            {
                if (_lastAdded || _closed) return false;
                _frames.Enqueue(frame);
                Monitor.PulseAll(_lock);
                return true;
            }
        }

        /// <summary>Queues the frame that ends the conversation (goodbye, refusal); false if there already is one or the queue is closed.</summary>
        public bool AddLast(byte[] frame)
        {
            lock (_lock)
            {
                if (_lastAdded || _closed) return false;
                _lastAdded = true;
                _last = frame;
                Monitor.PulseAll(_lock);
                return true;
            }
        }

        /// <summary>Drops everything and wakes the writer, which then gets <see cref="TakeResult.Closed"/>.</summary>
        public void Close()
        {
            lock (_lock)
            {
                _closed = true;
                _frames.Clear();
                Monitor.PulseAll(_lock);
            }
        }

        /// <summary>Waits up to <paramref name="timeout"/> for the next frame; <paramref name="last"/> marks the final one.</summary>
        public TakeResult Take(TimeSpan timeout, out byte[]? frame, out bool last)
        {
            var deadline = Environment.TickCount64 + (long)timeout.TotalMilliseconds;
            lock (_lock)
            {
                while (true)
                {
                    last = false;
                    frame = null;
                    if (_closed) return TakeResult.Closed;
                    if (_frames.TryDequeue(out frame)) return TakeResult.Frame;
                    if (_last is not null)
                    {
                        frame = _last;
                        _last = null;
                        last = true;
                        return TakeResult.Frame;
                    }
                    if (_lastAdded) return TakeResult.Closed;   // the last frame was already taken
                    var wait = deadline - Environment.TickCount64;
                    if (wait <= 0) return TakeResult.Timeout;
                    Monitor.Wait(_lock, (int)Math.Min(wait, int.MaxValue));
                }
            }
        }
    }
}
