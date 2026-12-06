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

        public static readonly InboxRecord NowHost = new(InboxKind.NowHost, 0, 0, 0, [], "");
    }

    /// <summary>
    /// The records waiting for <see cref="Receive"/>: filled by the reader threads, emptied by the program. Its own lock is a
    /// leaf (nothing else is locked while it is held). Bounded by <see cref="NetLimits.InboxMessages"/> records of any kind
    /// and <see cref="NetLimits.InboxBytes"/> of data and names; what does not fit is refused, and the session decides
    /// what that means. <see cref="End"/> adds a final record beyond the bounds, after which nothing is accepted.
    /// </summary>
    internal sealed class Inbox
    {
        private readonly object _lock = new();
        private readonly Queue<InboxRecord> _records = new();
        private long _bytes;
        private bool _ended;

        /// <summary>Records waiting now.</summary>
        public int Count { get { lock (_lock) return _records.Count; } }

        /// <summary>False when the record does not fit, or the inbox has ended.</summary>
        public bool TryAdd(InboxRecord record)
        {
            var size = Size(record);
            lock (_lock)
            {
                if (_ended || _records.Count >= NetLimits.InboxMessages || _bytes + size > NetLimits.InboxBytes) return false;
                _records.Enqueue(record);
                _bytes += size;
                return true;
            }
        }

        /// <summary>Adds the last record the program will read (after everything already waiting); later adds are refused.</summary>
        public void End(InboxRecord last)
        {
            lock (_lock)
            {
                if (_ended) return;
                _ended = true;
                _records.Enqueue(last);
                _bytes += Size(last);
            }
        }

        public bool TryTake(out InboxRecord record)
        {
            lock (_lock)
            {
                if (!_records.TryDequeue(out record)) return false;
                _bytes -= Size(record);
                return true;
            }
        }

        private static long Size(InboxRecord record) => record.Data.Length + record.Name.Length;
    }

    /// <summary>What <see cref="OutgoingQueue.Take"/> found.</summary>
    internal enum TakeResult { Frame, Timeout, Closed }

    /// <summary>
    /// The encoded frames waiting for one connection's writer thread. Its lock is a leaf. It holds up to
    /// <see cref="NetLimits.OutgoingBytes"/> plus one frame: a frame is refused once that many bytes wait. A queue ends in
    /// one of three ways: <see cref="AddLast"/> (an orderly last frame, after which nothing more is taken),
    /// <see cref="ReplaceWithLast"/> (what waits is dropped for a last frame) or <see cref="Close"/> (at once, dropping
    /// what waits). Frames added after the end are dropped: the conversation is over.
    /// </summary>
    internal sealed class OutgoingQueue
    {
        private readonly object _lock = new();
        private readonly Queue<byte[]> _frames = new();
        private long _bytes;
        private bool _lastAdded, _closed;
        private byte[]? _last;

        /// <summary>Bytes of the frames waiting (the last frame not counted).</summary>
        public long Bytes { get { lock (_lock) return _bytes; } }

        /// <summary>Queues an encoded frame; false only when the queue is full (after the end the frame is dropped).</summary>
        public bool TryAdd(byte[] frame)
        {
            lock (_lock)
            {
                if (_lastAdded || _closed) return true;
                if (_bytes >= NetLimits.OutgoingBytes) return false;
                _frames.Enqueue(frame);
                _bytes += frame.Length;
                Monitor.PulseAll(_lock);
                return true;
            }
        }

        /// <summary>Queues frames that were held for this connection elsewhere, beyond the bound (they were bounded where they
        /// were held); dropped after the end.</summary>
        public void AddHeld(byte[][] frames)
        {
            lock (_lock)
            {
                if (_lastAdded || _closed) return;
                foreach (var frame in frames)
                {
                    _frames.Enqueue(frame);
                    _bytes += frame.Length;
                }
                Monitor.PulseAll(_lock);
            }
        }

        /// <summary>Removes and returns every frame waiting, in order (a queue whose frames move to a connection).</summary>
        public byte[][] TakeAll()
        {
            lock (_lock)
            {
                byte[][] all = [.. _frames];
                _frames.Clear();
                _bytes = 0;
                return all;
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

        /// <summary>Drops what waits and queues <paramref name="frame"/> as the last; false if the queue already ended.</summary>
        public bool ReplaceWithLast(byte[] frame)
        {
            lock (_lock)
            {
                if (_lastAdded || _closed) return false;
                _frames.Clear();
                _bytes = 0;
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
                _bytes = 0;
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
                    if (_frames.TryDequeue(out frame))
                    {
                        _bytes -= frame.Length;
                        return TakeResult.Frame;
                    }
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
