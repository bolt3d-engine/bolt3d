using System.Numerics;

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
public sealed partial class AudioDevice : IDisposable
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
    private bool _threadDone; // closed, the refill thread (if any) joined, and what it left let go of

    /// <summary>How long closing waits for the refill thread to finish its round.</summary>
    private static readonly TimeSpan ThreadWait = TimeSpan.FromSeconds(2);

    static AudioDevice() => AppDomain.CurrentDomain.ProcessExit += (_, _) => CloseAtExit();

    private AudioDevice(Func<IAudioBackend?> open, bool streamThread)
    {
        _open = open;
        StreamThread = streamThread;
        Listener = new Listener(this);
    }

    /// <summary>The listener 3D channels are heard with; it exists from the start, at the origin facing +Z (see
    /// <see cref="Bolt.Audio.Listener"/>).</summary>
    public Listener Listener { get; }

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
            _backend.SetListener(Listener.ToOpenAl());
            return _backend;
        }
    }

    /// <summary>True when the device can filter channels and reverberate (also with no device at all, where everything
    /// is accepted in silence); false only for a sound system without effects. Asking opens the device.</summary>
    public bool HasEffects
    {
        get
        {
            lock (_gate) return _closed || Guarded.HasEffects;
        }
    }

    /// <summary>The reverb every channel is heard in (each by its <see cref="Channel.ReverbSend"/>): a name from
    /// <see cref="ReverbNames"/>, or "" (or a name it does not know) for none, and its loudness 0..1.</summary>
    public void SetReverb(string preset, float mix)
    {
        var name = ReverbNames.Canonical(preset) ?? "";
        var loudness = Channel.ClampVolume(mix);
        lock (_gate)
        {
            if (!_closed) Guarded.SetReverb(name, loudness);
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

    /// <summary>Starts the sound as a 3D channel at <paramref name="position"/> moving at <paramref name="velocity"/>
    /// (Blitz3D coordinates, cleaned of non-finite components here). A stereo sound plays its mono mix, made the first
    /// time and kept with the sound.</summary>
    internal Channel Play3D(Sound sound, ChannelStart start, Vector3 position, Vector3 velocity)
    {
        var mix = MonoMix(sound);
        lock (_gate)
        {
            var buffer = _closed ? -1 : MonoBuffer(sound, mix);
            var source = buffer < 0 ? -1 : AcquireSource();
            var channel = new Channel(this, sound, source, start, _plays++, is3D: true);
            if (source < 0) return channel;
            _owners[source] = channel;
            var started = Guarded.Start3D(source, buffer, start,
                Spatial.ToOpenAl(Spatial.Finite(position)), Spatial.ToOpenAl(Spatial.Finite(velocity)));
            if (!started) Release(channel);
            return channel;
        }
    }

    /// <summary>The mono mix of a stereo sound that has none yet, decoded here: outside the lock, so that reading a
    /// long file again does not hold up the music refill thread. Null when the sound needs none (mono, mixed already,
    /// the device closed) or it cannot be made.</summary>
    private PcmAudio? MonoMix(Sound sound)
    {
        if (sound.ChannelCount == 1 || sound.Reload is not { } reload) return null;
        lock (_gate)
        {
            if (_closed || sound.MonoBuffer >= 0) return null;
        }
        try
        {
            // The samples were let go after the upload; decode them again. A file changed since (other shape) or
            // gone, or a mix too big to allocate, leaves the sound without a 3D play.
            return reload() is { Channels: 2 } stereo && stereo.FrameCount == sound.FrameCount ? stereo.ToMono() : null;
        }
        catch (OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary>The buffer a 3D channel of the sound plays: its own when it is mono, else its mono mix, uploaded now
    /// from <paramref name="mix"/> if it was not yet (another thread may have done so meanwhile: the mix is then
    /// dropped); -1 when there is none. Call holding <see cref="_gate"/>.</summary>
    private int MonoBuffer(Sound sound, PcmAudio? mix)
    {
        if (sound.ChannelCount == 1) return sound.Buffer;
        if (sound.MonoBuffer < 0 && mix is not null) sound.MonoBuffer = Guarded.CreateBuffer(mix);
        return sound.MonoBuffer;
    }

    /// <summary>Hands the listener to the backend, if the device is open. Call holding <see cref="_gate"/>.</summary>
    internal void PushListener()
    {
        if (!_closed) Guarded.SetListener(Listener.ToOpenAl());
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
            if (sound.MonoBuffer >= 0) Guarded.DeleteBuffer(sound.MonoBuffer);
            sound.MonoBuffer = -1;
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

    /// <summary>
    /// Closes in two steps. Under the lock: the device is marked closed and the thread told to stop, every channel is
    /// detached and the backend closed, and the refill thread (if any) is read. A music play on another thread either
    /// started its thread before that (and the thread is read here) or comes after it and sees the device closed, so
    /// no thread can start unseen. From then on the thread makes no backend call: every channel it looks at has
    /// finished, so it lets go of (disposes) each stream it reaches. Then, outside the lock, the thread is joined; only
    /// once it has ended are the streams it did not reach disposed, and its wake handle. A close whose join timed out
    /// (at process exit) leaves both to the thread; a later <see cref="Dispose"/> joins again and finishes the job.
    /// </summary>
    /// <returns>False when the device could not be taken within <paramref name="wait"/>.</returns>
    internal bool Close(TimeSpan wait)
    {
        Thread? thread;
        if (!Monitor.TryEnter(_gate, wait)) return false;
        try
        {
            if (!_closed)
            {
                _closed = true;
                _stopThread = true;
                foreach (var channel in _owners.Values) channel.Detach();
                _owners.Clear();
                _free.Clear();
                _sources.Clear();
                _backend?.Dispose();
            }
            if (_threadDone) return true;
            thread = _thread;
        }
        finally
        {
            Monitor.Exit(_gate);
        }

        var joined = true;
        if (thread is not null && thread != Thread.CurrentThread)
        {
            try
            {
                _wake.Set();
            }
            catch (ObjectDisposedException)
            {
                // Another close already joined the thread and disposed the handle: nothing is left to wake.
            }
            joined = thread.Join(wait < ThreadWait && wait != Timeout.InfiniteTimeSpan ? wait : ThreadWait);
        }
        if (!joined) return true;

        lock (_gate)
        {
            if (_threadDone) return true;
            _threadDone = true;
            foreach (var stream in _streams) stream.Dispose();
            _streams.Clear();
            _wake.Dispose();
        }
        return true;
    }
}
