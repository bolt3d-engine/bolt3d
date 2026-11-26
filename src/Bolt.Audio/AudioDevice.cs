namespace Bolt.Audio;

/// <summary>
/// The sound output: the machine's default device through OpenAL, opened the first time anything needs it. When no
/// device can be opened (no sound card, no OpenAL library) everything carries on in silence: sounds load, channels
/// play and end on time, nothing throws, and <see cref="IsAvailable"/> is false. Use it from one thread.
/// </summary>
public sealed class AudioDevice
{
    private static AudioDevice s_default = new(OpenAlBackend.TryOpen);

    private readonly Func<IAudioBackend?> _open;
    private readonly List<int> _sources = new();
    private readonly Dictionary<int, Channel> _owners = new(); // source → the channel on it
    private IAudioBackend? _backend;
    private long _plays;
    private bool _mute, _closed;

    private AudioDevice(Func<IAudioBackend?> open) => _open = open;

    /// <summary>The device everything plays on.</summary>
    public static AudioDevice Default => s_default;

    /// <summary>True when a real device is open; false when sound goes nowhere. Asking opens the device.</summary>
    public bool IsAvailable => Backend is not NullAudioBackend;

    /// <summary>Silences everything without stopping anything: channels go on playing, and end, as before.</summary>
    public bool Mute
    {
        get => _mute;
        set
        {
            _mute = value;
            if (!_closed) Backend.Muted = value;
        }
    }

    /// <summary>Replaces <see cref="Default"/> with a silent device whose sounds still play and end in real time. What
    /// the old device was playing ends, and its sounds play nothing from then on.</summary>
    public static void UseNullBackend() => UseBackend(() => new NullAudioBackend(manualClock: false));

    /// <summary>Replaces <see cref="Default"/> with a device that opens OpenAL on first use.</summary>
    internal static void UseSystemBackend() => UseBackend(OpenAlBackend.TryOpen);

    /// <summary>Replaces <see cref="Default"/> with a device on the backend <paramref name="open"/> gives (opened on
    /// first use; a throw or null there means silence), and closes the old one.</summary>
    internal static void UseBackend(Func<IAudioBackend?> open)
    {
        var old = s_default;
        s_default = new AudioDevice(open);
        old.Close();
    }

    internal IAudioBackend Backend
    {
        get
        {
            if (_backend is not null) return _backend;
            if (_closed) return _backend = new NullAudioBackend(manualClock: true); // closed before it was ever opened
            try
            {
                _backend = _open();
            }
            catch (Exception)
            {
                // Any failure to open (a missing native library, a driver error) means silence, by design.
                _backend = null;
            }
            _backend ??= new NullAudioBackend(manualClock: false);
            _backend.Muted = _mute;
            return _backend;
        }
    }

    internal int CreateBuffer(PcmAudio audio) => _closed ? -1 : Backend.CreateBuffer(audio);

    internal Channel Play(Sound sound, ChannelStart start)
    {
        var source = _closed ? -1 : AcquireSource();
        var channel = new Channel(this, sound, source, start, _plays++);
        if (source < 0) return channel;
        _owners[source] = channel;
        Backend.Start(source, sound.Buffer, start);
        return channel;
    }

    internal bool IsPlaying(Channel channel)
    {
        if (channel.Source < 0) return false;
        if (!Backend.IsFinished(channel.Source)) return true;
        Release(channel);
        return false;
    }

    internal void Stop(Channel channel)
    {
        Backend.Stop(channel.Source);
        Release(channel);
    }

    /// <summary>Ends the sound's channels and frees its buffer.</summary>
    internal void Free(Sound sound)
    {
        if (_closed) return;
        foreach (var channel in _owners.Values.Where(c => c.Sound == sound).ToList()) Stop(channel);
        Backend.DeleteBuffer(sound.Buffer);
    }

    /// <summary>A source to start a channel on: a free or finished one, else a new one, else the oldest playing
    /// channel's that does not loop; -1 when every source is held by a looping channel.</summary>
    private int AcquireSource()
    {
        foreach (var source in _sources)
        {
            if (!_owners.TryGetValue(source, out var owner)) return source;
            if (Backend.IsFinished(source))
            {
                Release(owner);
                return source;
            }
        }

        var created = Backend.CreateSource();
        if (created >= 0)
        {
            _sources.Add(created);
            return created;
        }

        Channel? oldest = null;
        foreach (var owner in _owners.Values)
            if (!owner.Loop && (oldest is null || owner.Order < oldest.Order)) oldest = owner;
        if (oldest is null) return -1;
        var taken = oldest.Source;
        Stop(oldest);
        return taken;
    }

    private void Release(Channel channel)
    {
        _owners.Remove(channel.Source);
        channel.Detach();
    }

    /// <summary>Ends every channel and lets the backend go; the device does nothing from then on.</summary>
    private void Close()
    {
        if (_closed) return;
        _closed = true;
        foreach (var channel in _owners.Values) channel.Detach();
        _owners.Clear();
        _backend?.Dispose();
    }
}
