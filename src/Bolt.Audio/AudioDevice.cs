namespace Bolt.Audio;

/// <summary>
/// The sound output: the machine's default device through OpenAL, opened the first time anything needs it. When no
/// device can be opened (no sound card, no OpenAL library), or the sound system fails later, everything carries on in
/// silence: sounds load, channels play and end on time, nothing throws, and <see cref="IsAvailable"/> is false.
/// The device is closed by <see cref="Dispose"/>, and at the latest when the process exits; a closed device is silent
/// and inert for good (see <see cref="Dispose"/>). Its members may be called from any thread: every call to the sound
/// system is made under one lock, which the device's music refill thread (started by the first <see cref="Music.Play"/>,
/// stopped and joined when the device closes) takes as well.
/// </summary>
public sealed class AudioDevice : IDisposable
{
    private static AudioDevice s_default = new(OpenAlBackend.TryOpen, streamThread: true);

    /// <summary>How long closing at process exit waits for another thread still using the device.</summary>
    private static readonly TimeSpan ExitWait = TimeSpan.FromMilliseconds(500);

    private readonly Func<IAudioBackend?> _open;
    private readonly object _gate = new(); // every backend call is made holding it
    private readonly List<int> _sources = new();
    private readonly Stack<int> _free = new(); // sources known to hold no channel
    private readonly Dictionary<int, Channel> _owners = new(); // source → the channel on it
    private readonly List<MusicStream> _streams = new(); // music still being refilled
    private readonly AutoResetEvent _wake = new(false);
    private GuardedBackend? _backend;
    private Thread? _thread;
    private volatile bool _stopThread;
    private long _plays;
    private bool _mute, _closed;

    /// <summary>How many buffers a music channel has queued at most.</summary>
    internal const int StreamQueueLength = 4;

    /// <summary>How often the refill thread looks at the queues; well inside one buffer's length.</summary>
    private static readonly TimeSpan RefillInterval = TimeSpan.FromMilliseconds(50);

    /// <summary>How long closing waits for the refill thread to finish its round.</summary>
    private static readonly TimeSpan ThreadWait = TimeSpan.FromSeconds(2);

    static AudioDevice() => AppDomain.CurrentDomain.ProcessExit += (_, _) => CloseAtExit();

    private AudioDevice(Func<IAudioBackend?> open, bool streamThread)
    {
        _open = open;
        StreamThread = streamThread;
    }

    /// <summary>The device everything plays on.</summary>
    public static AudioDevice Default => s_default;

    /// <summary>True when a real device is open; false when sound goes nowhere (no device, or the device is closed).
    /// Asking opens the device.</summary>
    public bool IsAvailable
    {
        get
        {
            lock (_gate) return !_closed && Guarded.Inner is not NullAudioBackend;
        }
    }

    /// <summary>Silences everything without stopping anything: channels go on playing, and end, as before.</summary>
    public bool Mute
    {
        get => _mute;
        set
        {
            lock (_gate)
            {
                _mute = value;
                if (!_closed) Guarded.SetMuted(value);
            }
        }
    }

    /// <summary>Replaces <see cref="Default"/> with a silent device whose sounds still play and end in real time. What
    /// the old device was playing ends, and its sounds play nothing from then on.</summary>
    public static void UseNullBackend() => UseBackend(() => new NullAudioBackend(manualClock: false));

    /// <summary>Replaces <see cref="Default"/> with a device that opens OpenAL on first use.</summary>
    internal static void UseSystemBackend() => UseBackend(OpenAlBackend.TryOpen);

    /// <summary>Replaces <see cref="Default"/> with a device on the backend <paramref name="open"/> gives (opened on
    /// first use; a throw or null there means silence), and closes the old one. <paramref name="streamThread"/> false
    /// leaves streamed music to explicit pumping (tests).</summary>
    internal static void UseBackend(Func<IAudioBackend?> open, bool streamThread = true)
    {
        var old = s_default;
        s_default = new AudioDevice(open, streamThread);
        old.Dispose();
    }

    /// <summary>Whether streamed music is refilled by the device's own thread (else by <see cref="PumpStreams"/>).</summary>
    internal bool StreamThread { get; }

    /// <summary>The length of each queued buffer of music, in seconds.</summary>
    internal double StreamChunkSeconds { get; set; } = 0.25;

    /// <summary>True while the refill thread runs: from the first music played until the device closes.</summary>
    internal bool StreamThreadRunning => _thread is { IsAlive: true };

    /// <summary>The lock every backend call is made under; tests that drive a backend directly take it too.</summary>
    internal object Gate => _gate;

    internal bool IsClosed
    {
        get
        {
            lock (_gate) return _closed;
        }
    }

    /// <summary>The backend itself (opened if need be), for tests that look at what it was told.</summary>
    internal IAudioBackend Backend
    {
        get
        {
            lock (_gate) return Guarded.Inner;
        }
    }

    /// <summary>The backend behind its guard, opened on first use. Call holding <see cref="_gate"/>.</summary>
    private GuardedBackend Guarded
    {
        get
        {
            if (_backend is not null) return _backend;
            IAudioBackend? opened = null;
            if (!_closed)
            {
                try
                {
                    opened = _open();
                }
                catch (Exception)
                {
                    // Any failure to open (a missing native library, a driver error) means silence, by design.
                    opened = null;
                }
            }
            _backend = new GuardedBackend(opened ?? new NullAudioBackend(manualClock: _closed));
            _backend.SetMuted(_mute);
            return _backend;
        }
    }

    internal int CreateBuffer(PcmAudio audio)
    {
        lock (_gate) return _closed ? -1 : Guarded.CreateBuffer(audio);
    }

    internal Channel Play(Sound sound, ChannelStart start)
    {
        lock (_gate)
        {
            var source = _closed ? -1 : AcquireSource();
            var channel = new Channel(this, sound, source, start, _plays++);
            if (source < 0) return channel;
            _owners[source] = channel;
            if (!Guarded.Start(source, sound.Buffer, start)) Release(channel);
            return channel;
        }
    }

    internal bool IsPlaying(Channel channel)
    {
        lock (_gate) return IsPlayingLocked(channel);
    }

    private bool IsPlayingLocked(Channel channel)
    {
        if (channel.Source < 0) return false;
        if (!Guarded.IsFinished(channel.Source)) return true;
        Release(channel);
        return false;
    }

    /// <summary>Runs <paramref name="command"/> on the channel's source if the channel is still playing; false when it
    /// is not (the command then did nothing).</summary>
    internal bool Control(Channel channel, Action<GuardedBackend, int> command)
    {
        lock (_gate)
        {
            if (!IsPlayingLocked(channel)) return false;
            command(Guarded, channel.Source);
            return true;
        }
    }

    internal void Stop(Channel channel)
    {
        lock (_gate)
        {
            if (channel.Source < 0) return;
            Guarded.Stop(channel.Source);
            Release(channel);
        }
    }

    /// <summary>Ends the sound's channels and frees its buffer.</summary>
    internal void Free(Sound sound)
    {
        lock (_gate)
        {
            if (_closed) return;
            foreach (var channel in _owners.Values.Where(c => c.Sound == sound).ToList()) Stop(channel);
            Guarded.DeleteBuffer(sound.Buffer);
        }
    }

    /// <summary>Starts a music stream: its first buffers are decoded here, before the channel exists; from then on
    /// the refill owns the stream. Null (the stream disposed) when the decoder gives nothing at all.</summary>
    internal Channel? PlayStream(MusicStream stream)
    {
        var chunks = new List<short[]>();
        while (chunks.Count < StreamQueueLength && !stream.Ended)
        {
            var chunk = stream.Next();
            if (chunk.Length > 0) chunks.Add(chunk.ToArray());
        }
        if (chunks.Count == 0)
        {
            stream.Dispose();
            return null;
        }

        lock (_gate)
        {
            var start = new ChannelStart(stream.Loop, stream.SampleRate, 1, 0);
            var source = _closed ? -1 : AcquireSource();
            var channel = new Channel(this, null, source, start, _plays++);
            stream.Channel = channel;
            if (source >= 0)
            {
                _owners[source] = channel;
                var started = Guarded.StartStream(source, stream.Channels, stream.SampleRate, start);
                foreach (var chunk in chunks) started = started && Guarded.QueueStream(source, chunk);
                if (!started)
                {
                    Guarded.Stop(source);
                    Release(channel);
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
                if (!IsPlayingLocked(stream.Channel))
                {
                    _streams.Remove(stream);
                    stream.Dispose();
                    return;
                }
                if (Guarded.StreamSpace(stream.Channel.Source) <= 0) return;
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
            _wake.WaitOne(RefillInterval);
        }
    }

    /// <summary>A source to start a channel on: one known to be free, else the first finished one, else a new one, else
    /// the oldest playing channel's that does not loop; -1 when every source is held by a looping channel.</summary>
    private int AcquireSource()
    {
        if (_free.TryPop(out var free)) return free;

        foreach (var source in _sources)
        {
            if (!_owners.TryGetValue(source, out var owner) || !Guarded.IsFinished(source)) continue;
            Release(owner);
            return _free.Pop();
        }

        var created = Guarded.CreateSource();
        if (created >= 0)
        {
            _sources.Add(created);
            return created;
        }

        Channel? oldest = null;
        foreach (var owner in _owners.Values)
            if (!owner.Loop && (oldest is null || owner.Order < oldest.Order)) oldest = owner;
        if (oldest is null) return -1;
        Stop(oldest);
        return _free.Pop();
    }

    /// <summary>Marks the channel finished and gives its source back.</summary>
    private void Release(Channel channel)
    {
        if (_owners.Remove(channel.Source)) _free.Push(channel.Source);
        channel.Detach();
    }

    /// <summary>
    /// Closes the device: every channel ends, every source and buffer is freed and the sound device is let go. Closing
    /// is for good: afterwards the device is silent and inert. <see cref="IsAvailable"/> is false, sounds no longer
    /// load (null), and plays give channels that have already finished. Use <see cref="UseNullBackend"/> to put a
    /// working device in <see cref="Default"/> again. Disposing twice does nothing.
    /// </summary>
    public void Dispose() => Close(Timeout.InfiniteTimeSpan);

    /// <summary>What the process-exit hook runs: closes <see cref="Default"/>, waiting only briefly for a thread still
    /// using it, and never throws.</summary>
    internal static void CloseAtExit()
    {
        try
        {
            s_default.Close(ExitWait);
        }
        catch (Exception)
        {
            // Nothing may escape a process-exit handler; the process is ending anyway.
        }
    }

    /// <returns>False when the device could not be taken within <paramref name="wait"/>.</returns>
    private bool Close(TimeSpan wait)
    {
        // The refill thread is stopped and joined first, outside the lock it takes; only then is the backend closed,
        // so no OpenAL call of the thread's can run alongside closing.
        var joined = true;
        if (_thread is { } thread && !_stopThread && thread != Thread.CurrentThread)
        {
            _stopThread = true;
            _wake.Set();
            joined = thread.Join(wait < ThreadWait && wait != Timeout.InfiniteTimeSpan ? wait : ThreadWait);
        }
        if (!Monitor.TryEnter(_gate, wait)) return false;
        try
        {
            if (_closed) return true;
            _closed = true;
            _stopThread = true;
            // A thread that did not finish in time may still be decoding: its streams are left to it (the process is
            // ending); otherwise they are let go here.
            if (joined)
            {
                foreach (var stream in _streams) stream.Dispose();
                _wake.Dispose();
            }
            _streams.Clear();
            foreach (var channel in _owners.Values) channel.Detach();
            _owners.Clear();
            _free.Clear();
            _sources.Clear();
            _backend?.Dispose();
            return true;
        }
        finally
        {
            Monitor.Exit(_gate);
        }
    }
}
