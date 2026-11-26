using Silk.NET.OpenAL;

namespace Bolt.Audio;

/// <summary>
/// Sound through OpenAL Soft (Silk.NET's binding, the native library loaded at run time). Each source plays one buffer
/// relative to the listener with no distance attenuation: pan places a mono source on a half circle in front of the
/// listener, and turns a stereo source's two channels with AL_EXT_STEREO_ANGLES.
/// </summary>
internal sealed unsafe class OpenAlBackend : IAudioBackend
{
    /// <summary>AL_STEREO_ANGLES from AL_EXT_STEREO_ANGLES: two floats, the left and right channels' angles in radians,
    /// counter-clockwise from straight ahead.</summary>
    private const int StereoAngles = 0x1030;

    /// <summary>OpenAL Soft's default number of sources; asking for more fails anyway.</summary>
    private const int MaxSources = 256;

    private readonly ALContext _alc;
    private readonly AL _al;
    private readonly Device* _device;
    private readonly Context* _context;
    private readonly bool _stereoAngles;
    private readonly Dictionary<int, BufferInfo> _buffers = new();
    private readonly List<SourceInfo> _sources = new();
    private bool _disposed;

    private sealed class BufferInfo(uint id, int sampleRate, int channels)
    {
        public uint Id { get; } = id;
        public int SampleRate { get; } = sampleRate;
        public int Channels { get; } = channels;
    }

    private sealed class SourceInfo(uint id)
    {
        public uint Id { get; } = id;
        public BufferInfo? Buffer { get; set; }

        /// <summary>Paused by <see cref="Pause"/>.</summary>
        public bool Paused { get; set; }

        /// <summary>Held still because its pitch is 0 or below (OpenAL has no zero pitch).</summary>
        public bool Frozen { get; set; }
    }

    private OpenAlBackend(ALContext alc, AL al, Device* device, Context* context)
    {
        _alc = alc;
        _al = al;
        _device = device;
        _context = context;
        _stereoAngles = al.IsExtensionPresent("AL_EXT_STEREO_ANGLES");
    }

    /// <summary>Opens the default output device; null when OpenAL Soft or a device is not there.</summary>
    public static OpenAlBackend? TryOpen()
    {
        ALContext? alc = null;
        AL? al = null;
        Device* device = null;
        try
        {
            alc = ALContext.GetApi(soft: true);
            al = AL.GetApi(soft: true);
            device = alc.OpenDevice("");
            if (device == null) return Fail();
            var context = alc.CreateContext(device, null);
            if (context == null) return Fail();
            if (!alc.MakeContextCurrent(context))
            {
                alc.DestroyContext(context);
                return Fail();
            }
            return new OpenAlBackend(alc, al, device, context);
        }
        catch (Exception)
        {
            // A missing or broken native library: there is no device.
            return Fail();
        }

        OpenAlBackend? Fail()
        {
            if (device != null) alc!.CloseDevice(device);
            al?.Dispose();
            alc?.Dispose();
            return null;
        }
    }

    /// <summary>Whether stereo sounds can be panned (AL_EXT_STEREO_ANGLES).</summary>
    internal bool HasStereoAngles => _stereoAngles;

    /// <summary>OpenAL's error flag, cleared by reading it: for tests on a real device.</summary>
    internal AudioError TakeError() => _al.GetError();

    public bool Muted
    {
        set => _al.SetListenerProperty(ListenerFloat.Gain, value ? 0f : 1f);
    }

    public int CreateBuffer(PcmAudio audio)
    {
        _al.GetError();
        var id = _al.GenBuffer();
        if (_al.GetError() != AudioError.NoError) return -1;
        var format = audio.Channels == 2 ? BufferFormat.Stereo16 : BufferFormat.Mono16;
        fixed (short* samples = audio.Samples)
            _al.BufferData(id, format, samples, audio.Samples.Length * sizeof(short), audio.SampleRate);
        if (_al.GetError() != AudioError.NoError)
        {
            _al.DeleteBuffer(id);
            return -1;
        }
        var key = (int)id;
        _buffers[key] = new BufferInfo(id, audio.SampleRate, audio.Channels);
        return key;
    }

    public void DeleteBuffer(int buffer)
    {
        if (!_buffers.Remove(buffer, out var info)) return;
        foreach (var source in _sources)
        {
            if (source.Buffer != info) continue;
            _al.SourceStop(source.Id);
            _al.SetSourceProperty(source.Id, SourceInteger.Buffer, 0);
            source.Buffer = null;
        }
        _al.DeleteBuffer(info.Id);
    }

    public int CreateSource()
    {
        if (_sources.Count >= MaxSources) return -1;
        _al.GetError();
        var id = _al.GenSource();
        if (_al.GetError() != AudioError.NoError) return -1;
        _al.SetSourceProperty(id, SourceBoolean.SourceRelative, true);
        _al.SetSourceProperty(id, SourceFloat.RolloffFactor, 0f);
        _sources.Add(new SourceInfo(id));
        return _sources.Count - 1;
    }

    public void Start(int source, int buffer, ChannelStart start)
    {
        var s = _sources[source];
        var info = _buffers[buffer];
        _al.SourceStop(s.Id);
        _al.SetSourceProperty(s.Id, SourceInteger.Buffer, info.Id);
        s.Buffer = info;
        s.Paused = false;
        s.Frozen = false;
        _al.SetSourceProperty(s.Id, SourceBoolean.Looping, start.Loop);
        _al.SetSourceProperty(s.Id, SourceFloat.Gain, start.Volume);
        ApplyPitch(s, start.Pitch);
        ApplyPan(s, start.Pan);
        _al.SourcePlay(s.Id);
    }

    public void Stop(int source)
    {
        var s = _sources[source];
        s.Paused = s.Frozen = false;
        _al.SourceStop(s.Id);
    }

    public void Pause(int source)
    {
        var s = _sources[source];
        if (s.Paused || IsFinished(source)) return;
        s.Paused = true;
        _al.SourcePause(s.Id);
    }

    public void Resume(int source)
    {
        var s = _sources[source];
        if (!s.Paused) return;
        s.Paused = false;
        if (!s.Frozen) _al.SourcePlay(s.Id);
    }

    public void SetPitch(int source, int hertz)
    {
        var s = _sources[source];
        if (IsFinished(source)) return;
        var wasFrozen = s.Frozen;
        ApplyPitch(s, hertz);
        if (s.Frozen && !wasFrozen && !s.Paused) _al.SourcePause(s.Id);
        else if (!s.Frozen && wasFrozen && !s.Paused) _al.SourcePlay(s.Id);
    }

    public void SetVolume(int source, float volume) => _al.SetSourceProperty(_sources[source].Id, SourceFloat.Gain, volume);

    public void SetPan(int source, float pan) => ApplyPan(_sources[source], pan);

    public bool IsFinished(int source)
    {
        _al.GetSourceProperty(_sources[source].Id, GetSourceInteger.SourceState, out var state);
        return (SourceState)state is SourceState.Stopped or SourceState.Initial;
    }

    private void ApplyPitch(SourceInfo s, int hertz)
    {
        s.Frozen = hertz <= 0;
        if (!s.Frozen && s.Buffer is { } buffer)
            _al.SetSourceProperty(s.Id, SourceFloat.Pitch, (float)((double)hertz / buffer.SampleRate));
    }

    private void ApplyPan(SourceInfo s, float pan)
    {
        var angle = pan * MathF.PI / 2; // clockwise from straight ahead: -90° is hard left, 90° hard right
        if (s.Buffer?.Channels == 2)
        {
            if (!_stereoAngles) return;
            // Each channel's angle moves from its usual ±30° towards the side panned to, reaching it at ±1.
            const float usual = MathF.PI / 6, side = MathF.PI / 2;
            var left = pan >= 0 ? usual - pan * (usual + side) : usual - pan * (side - usual);
            var right = pan >= 0 ? -usual - pan * (side - usual) : -usual - pan * (usual + side);
            var angles = stackalloc float[] { left, right, 0 };
            _al.SetSourceProperty(s.Id, (SourceVector3)StereoAngles, angles);
            return;
        }
        _al.SetSourceProperty(s.Id, SourceVector3.Position, MathF.Sin(angle), 0f, -MathF.Cos(angle));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var source in _sources) _al.DeleteSource(source.Id);
        foreach (var buffer in _buffers.Values) _al.DeleteBuffer(buffer.Id);
        _sources.Clear();
        _buffers.Clear();
        _alc.MakeContextCurrent(null);
        _alc.DestroyContext(_context);
        _alc.CloseDevice(_device);
        _al.Dispose();
        _alc.Dispose();
    }
}
