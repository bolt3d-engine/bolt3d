using System.Numerics;
using Silk.NET.OpenAL;
using Silk.NET.OpenAL.Extensions.Creative;

namespace Bolt.Audio;

/// <summary>
/// Sound through OpenAL Soft (Silk.NET's binding, the native library loaded at run time). Each source plays one buffer,
/// or a queue of buffers for streamed music. A 2D source is relative to the listener with no distance attenuation: pan
/// places a mono source on a half circle in front of the listener, and turns a stereo source's two channels with
/// AL_EXT_STEREO_ANGLES. A 3D source is placed in the world and heard through the listener under
/// AL_INVERSE_DISTANCE_CLAMPED (see <see cref="Listener"/> for the mapping from FMOD 3).
/// </summary>
internal sealed unsafe partial class OpenAlBackend : IAudioBackend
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
    private float _rolloff = 1; // the listener's, given to every 3D source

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

        /// <summary>The queue of a source playing a stream; null otherwise.</summary>
        public StreamQueue? Stream { get; set; }

        /// <summary>Placed in the world (<see cref="Start3D"/>) rather than relative to the listener.</summary>
        public bool Is3D { get; set; }

        /// <summary>The filters and reverb send last asked for.</summary>
        public float LowPass { get; set; }
        public float HighPass { get; set; }
        public float Reverb { get; set; } = 1;

        /// <summary>A filter is on the source's direct path.</summary>
        public bool Filtered { get; set; }
    }

    private sealed class StreamQueue
    {
        /// <summary>The buffers queued on the source and not yet let go, oldest first.</summary>
        public Queue<uint> Buffers { get; } = new();

        public bool Ended { get; set; }
    }

    private OpenAlBackend(ALContext alc, AL al, Device* device, Context* context)
    {
        _alc = alc;
        _al = al;
        _device = device;
        _context = context;
        _stereoAngles = al.IsExtensionPresent("AL_EXT_STEREO_ANGLES");
        al.DistanceModel(DistanceModel.InverseDistanceClamped); // OpenAL's default, set so it is not left to chance
    }

    /// <summary>Opens the default output device; null when OpenAL Soft or a device is not there.</summary>
    public static OpenAlBackend? TryOpen() => TryOpen(alc => alc.OpenDevice(""), []);

    private delegate Device* OpenDevice(ALContext alc);

    private static OpenAlBackend? TryOpen(OpenDevice open, int[] attributes)
    {
        ALContext? alc = null;
        AL? al = null;
        Device* device = null;
        try
        {
            alc = ALContext.GetApi(soft: true);
            al = AL.GetApi(soft: true);
            device = open(alc);
            if (device == null) return Fail();
            int[] all = [.. attributes, MaxAuxiliarySends, Sends, 0];
            Context* context;
            fixed (int* list = all) context = alc.CreateContext(device, list);
            if (context == null) return Fail();
            if (!alc.MakeContextCurrent(context))
            {
                alc.DestroyContext(context);
                return Fail();
            }
            var backend = new OpenAlBackend(alc, al, device, context);
            // The sends asked for need not be given (OpenAL Soft can be configured with none): without one there is
            // no way into a reverb, and the program is told there are no effects.
            var sends = 0;
            if (alc.IsExtensionPresent(device, "ALC_EXT_EFX"))
                alc.GetContextProperty(device, (GetContextInteger)MaxAuxiliarySends, 1, &sends);
            if (sends > 0) backend._efx = new EffectExtension(al.Context);
            return backend;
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

    /// <summary>How many stream buffers have been queued since the device opened: for tests on a real device.</summary>
    internal int StreamBuffersQueued { get; private set; }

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
        Reset(s);
        _al.SetSourceProperty(s.Id, SourceInteger.Buffer, info.Id);
        s.Buffer = info;
        _al.SetSourceProperty(s.Id, SourceBoolean.Looping, start.Loop);
        _al.SetSourceProperty(s.Id, SourceFloat.Gain, start.Volume);
        ApplyPitch(s, start.Pitch);
        Make2D(s);
        ApplyPan(s, start.Pan);
        StartEffects(s, start.Reverb);
        _al.SourcePlay(s.Id);
    }

    public void Start3D(int source, int buffer, ChannelStart start, Vector3 position, Vector3 velocity)
    {
        var s = _sources[source];
        var info = _buffers[buffer];
        Reset(s);
        _al.SetSourceProperty(s.Id, SourceInteger.Buffer, info.Id);
        s.Buffer = info;
        _al.SetSourceProperty(s.Id, SourceBoolean.Looping, start.Loop);
        _al.SetSourceProperty(s.Id, SourceFloat.Gain, start.Volume);
        ApplyPitch(s, start.Pitch);
        s.Is3D = true;
        _al.SetSourceProperty(s.Id, SourceBoolean.SourceRelative, false);
        _al.SetSourceProperty(s.Id, SourceFloat.ReferenceDistance, Spatial.ReferenceDistance);
        _al.SetSourceProperty(s.Id, SourceFloat.MaxDistance, Spatial.MaxDistance);
        _al.SetSourceProperty(s.Id, SourceFloat.RolloffFactor, _rolloff);
        Place(s, position, velocity);
        StartEffects(s, start.Reverb);
        _al.SourcePlay(s.Id);
    }

    /// <summary>Makes the source relative to the listener, unattenuated and still: a 2D source, placed by pan.</summary>
    private void Make2D(SourceInfo s)
    {
        if (!s.Is3D) return;
        s.Is3D = false;
        _al.SetSourceProperty(s.Id, SourceBoolean.SourceRelative, true);
        _al.SetSourceProperty(s.Id, SourceFloat.RolloffFactor, 0f);
        _al.SetSourceProperty(s.Id, SourceVector3.Position, 0f, 0f, 0f); // a stereo source is never placed by pan
        _al.SetSourceProperty(s.Id, SourceVector3.Velocity, 0f, 0f, 0f);
    }

    private void Place(SourceInfo s, Vector3 position, Vector3 velocity)
    {
        _al.SetSourceProperty(s.Id, SourceVector3.Position, position.X, position.Y, position.Z);
        _al.SetSourceProperty(s.Id, SourceVector3.Velocity, velocity.X, velocity.Y, velocity.Z);
    }

    public void SetPosition(int source, Vector3 position, Vector3 velocity)
    {
        var s = _sources[source];
        if (s.Is3D) Place(s, position, velocity);
    }

    public void SetListener(AlListener listener)
    {
        _al.SetListenerProperty(ListenerVector3.Position, listener.Position.X, listener.Position.Y, listener.Position.Z);
        _al.SetListenerProperty(ListenerVector3.Velocity, listener.Velocity.X, listener.Velocity.Y, listener.Velocity.Z);
        var orientation = stackalloc float[]
        {
            listener.At.X, listener.At.Y, listener.At.Z, listener.Up.X, listener.Up.Y, listener.Up.Z,
        };
        _al.SetListenerProperty(ListenerFloatArray.Orientation, orientation);
        _al.DopplerFactor(listener.DopplerFactor);
        _al.SpeedOfSound(listener.SpeedOfSound);
        _rolloff = listener.Rolloff;
        foreach (var s in _sources)
            if (s.Is3D) _al.SetSourceProperty(s.Id, SourceFloat.RolloffFactor, _rolloff);
    }

    public void Stop(int source)
    {
        var s = _sources[source];
        if (s.Stream is null)
        {
            s.Paused = s.Frozen = false;
            _al.SourceStop(s.Id);
            return;
        }
        Reset(s);
        s.Buffer = null;
    }

    /// <summary>Stops the source and empties it, letting go of a stream's buffers.</summary>
    private void Reset(SourceInfo s)
    {
        _al.SourceStop(s.Id);
        _al.SetSourceProperty(s.Id, SourceInteger.Buffer, 0); // on a stopped source this also empties its queue
        if (s.Stream is { } stream)
        {
            foreach (var buffer in stream.Buffers) _al.DeleteBuffer(buffer);
            s.Stream = null;
        }
        s.Paused = s.Frozen = false;
    }

    public void StartStream(int source, int channels, int sampleRate, ChannelStart start)
    {
        var s = _sources[source];
        Reset(s);
        s.Buffer = new BufferInfo(0, sampleRate, channels); // the format only: a stream has no buffer of its own
        s.Stream = new StreamQueue();
        _al.SetSourceProperty(s.Id, SourceBoolean.Looping, false);
        _al.SetSourceProperty(s.Id, SourceFloat.Gain, start.Volume);
        ApplyPitch(s, start.Pitch);
        Make2D(s);
        ApplyPan(s, start.Pan);
        StartEffects(s, start.Reverb);
    }

    public int StreamSpace(int source)
    {
        var s = _sources[source];
        if (s.Stream is not { } stream) return 0;
        UnqueuePlayed(s, stream);
        return AudioDevice.StreamQueueLength - stream.Buffers.Count;
    }

    /// <summary>Takes the buffers the source has finished playing off its queue and deletes them.</summary>
    private void UnqueuePlayed(SourceInfo s, StreamQueue stream)
    {
        _al.GetSourceProperty(s.Id, GetSourceInteger.BuffersProcessed, out var processed);
        if (processed <= 0) return;
        var played = new uint[processed];
        _al.GetError();
        _al.SourceUnqueueBuffers(s.Id, played);
        // Our record of the queue only changes once OpenAL has really let the buffers go.
        if (_al.GetError() != AudioError.NoError) throw new InvalidOperationException("unqueueing stream buffers failed");
        foreach (var buffer in played)
        {
            _al.DeleteBuffer(buffer);
            stream.Buffers.Dequeue();
        }
    }

    public void QueueStream(int source, ReadOnlySpan<short> samples)
    {
        var s = _sources[source];
        if (s.Stream is not { } stream || s.Buffer is not { } format) return;
        // A source that ran dry has stopped with the buffers it played still on its queue (those that finished after
        // the last StreamSpace), and OpenAL starts a stopped source again from the head of its queue: they are let go
        // first, so that only what is new plays.
        _al.GetSourceProperty(s.Id, GetSourceInteger.SourceState, out var before);
        if ((SourceState)before == SourceState.Stopped) UnqueuePlayed(s, stream);
        _al.GetError();
        var id = _al.GenBuffer();
        if (_al.GetError() != AudioError.NoError) throw new InvalidOperationException("alGenBuffers failed");
        fixed (short* data = samples)
            _al.BufferData(id, format.Channels == 2 ? BufferFormat.Stereo16 : BufferFormat.Mono16, data,
                samples.Length * sizeof(short), format.SampleRate);
        _al.SourceQueueBuffers(s.Id, [id]);
        if (_al.GetError() != AudioError.NoError)
        {
            _al.DeleteBuffer(id);
            throw new InvalidOperationException("queueing a stream buffer failed");
        }
        stream.Buffers.Enqueue(id);
        StreamBuffersQueued++;
        _al.GetSourceProperty(s.Id, GetSourceInteger.SourceState, out var state);
        if ((SourceState)state is SourceState.Initial or SourceState.Stopped && !s.Paused && !s.Frozen) _al.SourcePlay(s.Id);
    }

    public void EndStream(int source)
    {
        if (_sources[source].Stream is { } stream) stream.Ended = true;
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

    public void SetPan(int source, float pan)
    {
        var s = _sources[source];
        if (!s.Is3D) ApplyPan(s, pan);
    }

    public bool IsFinished(int source)
    {
        var s = _sources[source];
        _al.GetSourceProperty(s.Id, GetSourceInteger.SourceState, out var state);
        // A stream that has run dry before its end stops too: it is waiting for its next buffer, not finished.
        return (SourceState)state is SourceState.Stopped or SourceState.Initial && s.Stream is not { Ended: false };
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
        DisposeEffects();
        foreach (var source in _sources)
            if (source.Stream is { } stream)
                foreach (var buffer in stream.Buffers) _al.DeleteBuffer(buffer);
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
