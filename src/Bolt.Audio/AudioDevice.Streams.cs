namespace Bolt.Audio;

/// <summary>Streamed music on the device: starting a stream, and refilling its queue from the device's thread (or from
/// explicit pumping in tests) until its channel finishes.</summary>
public sealed partial class AudioDevice
{
    /// <summary>How many buffers a music channel has queued at most.</summary>
    internal const int StreamQueueLength = 4;

    /// <summary>How often the refill thread looks at the queues; well inside one buffer's length.</summary>
    private static readonly TimeSpan RefillInterval = TimeSpan.FromMilliseconds(50);

    /// <summary>Whether streamed music is refilled by the device's own thread (else by <see cref="PumpStreams"/>).</summary>
    internal bool StreamThread { get; }

    /// <summary>The length of each queued buffer of music, in seconds.</summary>
    internal double StreamChunkSeconds { get; set; } = 0.25;

    /// <summary>True while the refill thread runs: from the first music played until the device closes.</summary>
    internal bool StreamThreadRunning => _thread is { IsAlive: true };

    /// <summary>Starts a music stream: its first buffers are decoded here, before the channel exists; from then on
    /// the refill owns the stream. Null (the stream disposed) when the decoder gives nothing at all. A channel is
    /// returned that has already finished, with <paramref name="failure"/> saying why, when the device is closed,
    /// every source is held by a looping channel, or the backend failed to start the stream; otherwise
    /// <paramref name="failure"/> is null.</summary>
    internal Channel? PlayStream(MusicStream stream, out string? failure)
    {
        failure = null;
        var chunks = new List<short[]>();
        try
        {
            while (chunks.Count < StreamQueueLength && !stream.Ended)
            {
                var chunk = stream.Next();
                if (chunk.Length > 0) chunks.Add(chunk.ToArray());
            }
        }
        catch (OutOfMemoryException)
        {
            stream.Dispose(); // nothing owns the stream yet: its decoder and file are let go here
            throw;
        }
        if (chunks.Count == 0)
        {
            stream.Dispose();
            return null;
        }

        lock (_gate)
        {
            var start = new ChannelStart(stream.Loop, stream.SampleRate, 1, 0, stream.Reverb);
            var source = _closed ? -1 : AcquireSource();
            var channel = new Channel(this, null, source, start, _plays++);
            stream.Channel = channel;
            if (source < 0)
            {
                failure = _closed ? "the audio device is closed" : "no free sound channel";
            }
            else
            {
                _owners[source] = channel;
                var started = Guarded.StartStream(source, stream.Channels, stream.SampleRate, start);
                foreach (var chunk in chunks) started = started && Guarded.QueueStream(source, chunk);
                if (!started)
                {
                    Guarded.Stop(source);
                    Release(channel);
                    failure = "the sound system failed to start the music";
                }
                else if (stream.Ended)
                {
                    Guarded.EndStream(source);
                }
                else
                {
                    _streams.Add(stream);
                    StartThread();
                    return channel;
                }
            }
            stream.Dispose();
            return channel;
        }
    }

    /// <summary>Refills every music queue that has room, and lets go of streams whose channel has finished. The refill
    /// thread calls this; so do tests, on a device without the thread. Decoding happens outside the lock.</summary>
    internal void PumpStreams()
    {
        MusicStream[] streams;
        lock (_gate) streams = _streams.ToArray();
        foreach (var stream in streams) Refill(stream);
    }

    private void Refill(MusicStream stream)
    {
        while (true)
        {
            lock (_gate)
            {
                if (!_streams.Contains(stream)) return; // let go already (by closing)
                if (!IsPlayingLocked(stream.Channel))
                {
                    _streams.Remove(stream);
                    stream.Dispose();
                    return;
                }
                var space = Guarded.StreamSpace(stream.Channel.Source);
                if (space < 0)
                {
                    // The backend can no longer say what has played: as after a failed queue, the stream ends with
                    // what it has, instead of counting as playing for ever with its file open.
                    Guarded.EndStream(stream.Channel.Source);
                    _streams.Remove(stream);
                    stream.Dispose();
                    return;
                }
                if (space == 0) return;
            }

            var chunk = stream.Next();

            lock (_gate)
            {
                var source = stream.Channel.Source;
                if (source < 0) continue; // stopped while decoding: the next round lets it go
                var queued = chunk.Length == 0 || Guarded.QueueStream(source, chunk);
                if (stream.Ended || !queued)
                {
                    Guarded.EndStream(source);
                    _streams.Remove(stream);
                    stream.Dispose();
                    return;
                }
            }
        }
    }

    /// <summary>Starts the refill thread if it is not running. Call holding <see cref="_gate"/>: closing takes the
    /// thread reference under the same lock, so a thread can never start unseen by a close.</summary>
    private void StartThread()
    {
        if (!StreamThread || _thread is not null || _closed) return;
        _thread = new Thread(RefillLoop) { IsBackground = true, Name = "Bolt.Audio music refill" };
        _thread.Start();
    }

    private void RefillLoop()
    {
        while (!_stopThread)
        {
            try
            {
                PumpStreams();
            }
            catch (Exception)
            {
                // Deliberately broad: the refill thread must never die and take the process with it; a stream whose
                // refill fails simply runs dry and ends.
            }
            try
            {
                _wake.WaitOne(RefillInterval);
            }
            catch (ObjectDisposedException)
            {
                // The wake handle is only disposed once this thread has been joined; should that ever change, the
                // thread ends instead of taking the process down.
                return;
            }
        }
    }
}
