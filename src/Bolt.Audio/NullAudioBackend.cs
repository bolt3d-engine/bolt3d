using System.Numerics;

namespace Bolt.Audio;

internal enum NullSourceState { Stopped, Playing, Paused }

/// <summary>What the null backend was last told about one source.</summary>
internal sealed class NullSource
{
    public int Buffer { get; set; } = -1;
    public bool Loop { get; set; }
    public int Pitch { get; set; }
    public float Volume { get; set; }
    public float Pan { get; set; }
    public float LowPass { get; set; }
    public float HighPass { get; set; }
    public float Reverb { get; set; } = 1;
    public NullSourceState State { get; set; }

    /// <summary>How far through its buffer (or the first queued buffer of a stream) the source is, in frames.</summary>
    public double Position { get; set; }

    /// <summary>True while the source plays a stream (from <see cref="NullAudioBackend.StartStream"/> until stopped or
    /// started on a buffer).</summary>
    public bool Streaming { get; set; }

    public int Channels { get; set; } = 1;

    /// <summary>The frame count of each queued stream buffer not yet played, oldest first.</summary>
    public Queue<int> Pending { get; } = new();

    public int QueuedBuffers => Pending.Count;

    /// <summary>All the frames queued since the stream started.</summary>
    public long FramesQueued { get; set; }

    public bool StreamEnded { get; set; }

    /// <summary>True for a source started by <see cref="NullAudioBackend.Start3D"/>, until it is started again in 2D.</summary>
    public bool Is3D { get; set; }

    /// <summary>Positioned relative to the listener (a 2D source); false for a 3D one.</summary>
    public bool Relative { get; set; } = true;

    public float Rolloff { get; set; }

    public float ReferenceDistance { get; set; } = Spatial.ReferenceDistance;

    public float MaxDistance { get; set; } = float.MaxValue;

    /// <summary>The source's position in OpenAL coordinates: a 3D source's own, a 2D source's place on the pan arc.</summary>
    public Vector3 SpatialPosition { get; set; }

    /// <summary>The source's velocity in OpenAL coordinates.</summary>
    public Vector3 SpatialVelocity { get; set; }
}

/// <summary>
/// Silence: keeps track of what would be playing and moves it on with a clock, so that sounds still end when they would
/// have. The clock is either real time (when no device can be opened, or the program asked for silence) or manual:
/// time then moves only when <see cref="Advance"/> is called, so tests check sound logic without waiting.
/// </summary>
internal sealed class NullAudioBackend : IAudioBackend
{
    private readonly System.Diagnostics.Stopwatch? _wall;
    private double _wallSeconds;

    /// <summary>OpenAL Soft's default number of sources.</summary>
    public const int DefaultMaxSources = 256;

    private readonly Dictionary<int, (int Frames, int Channels)> _buffers = new();
    private readonly List<NullSource> _sources = new();
    private int _nextBuffer = 1;

    /// <param name="manualClock">True: time moves only through <see cref="Advance"/>. False: it follows real time.</param>
    public NullAudioBackend(bool manualClock)
    {
        if (!manualClock) _wall = System.Diagnostics.Stopwatch.StartNew();
    }

    /// <summary>How many sources <see cref="CreateSource"/> hands out before it says there are no more.</summary>
    public int MaxSources { get; set; } = DefaultMaxSources;

    public int SourcesCreated => _sources.Count;

    public int LiveBuffers => _buffers.Count;

    public bool Muted { get; set; }

    public NullSource GetSource(int source) => _sources[source];

    public bool HasEffects { get; set; } = true;

    /// <summary>The world reverb last set: its preset ("" none) and loudness.</summary>
    public string ReverbPreset { get; private set; } = "";

    public float ReverbMix { get; private set; }

    public void SetReverb(string preset, float mix) => (ReverbPreset, ReverbMix) = (preset, mix);

    public void SetEffects(int source, float lowPass, float highPass, float reverb)
    {
        var s = _sources[source];
        (s.LowPass, s.HighPass, s.Reverb) = (lowPass, highPass, reverb);
    }

    /// <summary>On the real-time clock, moves every source on by the time since the last call.</summary>
    private void CatchUp()
    {
        if (_wall is null) return;
        var now = _wall.Elapsed.TotalSeconds;
        Advance(now - _wallSeconds);
        _wallSeconds = now;
    }

    /// <summary>Moves every playing source on by <paramref name="seconds"/> at its pitch, ending those that reach the end
    /// of their buffer without looping.</summary>
    public void Advance(double seconds)
    {
        foreach (var source in _sources)
        {
            if (source.State != NullSourceState.Playing || source.Pitch <= 0) continue;
            if (source.Streaming)
            {
                AdvanceStream(source, seconds);
                continue;
            }
            var frames = _buffers.GetValueOrDefault(source.Buffer).Frames;
            source.Position += seconds * source.Pitch;
            if (source.Position < frames) continue;
            if (source.Loop && frames > 0) source.Position %= frames;
            else source.State = NullSourceState.Stopped;
        }
    }

    private static void AdvanceStream(NullSource source, double seconds)
    {
        var position = source.Position + seconds * source.Pitch;
        while (source.Pending.Count > 0 && position >= source.Pending.Peek()) position -= source.Pending.Dequeue();
        if (source.Pending.Count == 0)
        {
            position = 0; // run dry: waits for more, or is done
            if (source.StreamEnded) source.State = NullSourceState.Stopped;
        }
        source.Position = position;
    }

    public void StartStream(int source, int channels, int sampleRate, ChannelStart start)
    {
        Start(source, -1, start);
        var s = _sources[source];
        s.Loop = false;
        s.Streaming = true;
        s.Channels = channels;
        s.FramesQueued = 0;
    }

    public int StreamSpace(int source)
    {
        CatchUp();
        var s = _sources[source];
        return s.Streaming ? AudioDevice.StreamQueueLength - s.Pending.Count : 0;
    }

    public void QueueStream(int source, ReadOnlySpan<short> samples)
    {
        var s = _sources[source];
        var frames = samples.Length / s.Channels;
        s.Pending.Enqueue(frames);
        s.FramesQueued += frames;
    }

    public void EndStream(int source)
    {
        CatchUp();
        var s = _sources[source];
        s.StreamEnded = true;
        if (s.Pending.Count == 0) s.State = NullSourceState.Stopped;
    }

    public int CreateBuffer(PcmAudio audio)
    {
        var id = _nextBuffer++;
        _buffers[id] = (audio.FrameCount, audio.Channels);
        return id;
    }

    public void DeleteBuffer(int buffer)
    {
        foreach (var source in _sources)
        {
            if (source.Buffer != buffer) continue;
            source.State = NullSourceState.Stopped;
            source.Buffer = -1;
        }
        _buffers.Remove(buffer);
    }

    public int CreateSource()
    {
        if (_sources.Count >= MaxSources) return -1;
        _sources.Add(new NullSource());
        return _sources.Count - 1;
    }

    public void Start(int source, int buffer, ChannelStart start)
    {
        CatchUp();
        var s = _sources[source];
        s.Buffer = buffer;
        s.Loop = start.Loop;
        s.Pitch = start.Pitch;
        s.Volume = start.Volume;
        s.Pan = start.Pan;
        (s.LowPass, s.HighPass, s.Reverb) = (0, 0, start.Reverb);
        s.Position = 0;
        s.Streaming = false;
        s.StreamEnded = false;
        s.Pending.Clear();
        s.State = NullSourceState.Playing;
        s.Is3D = false;
        s.Relative = true;
        s.Rolloff = 0;
        s.ReferenceDistance = Spatial.ReferenceDistance;
        s.MaxDistance = float.MaxValue;
        s.SpatialPosition = PanPosition(s, start.Pan);
        s.SpatialVelocity = Vector3.Zero;
    }

    /// <summary>Where the OpenAL backend puts a 2D source panned to <paramref name="pan"/>: on a half circle in front
    /// of the listener, relative to it.</summary>
    private static Vector3 PanPlace(float pan)
    {
        var angle = pan * MathF.PI / 2;
        return new Vector3(MathF.Sin(angle), 0, -MathF.Cos(angle));
    }

    /// <summary>Where a 2D source plays: a mono one on the pan half circle, a stereo one at the listener (OpenAL never
    /// places a stereo source; pan moves its channel angles instead).</summary>
    private Vector3 PanPosition(NullSource s, float pan) =>
        _buffers.GetValueOrDefault(s.Buffer).Channels == 2 ? Vector3.Zero : PanPlace(pan);

    /// <summary>The listener last set, in OpenAL coordinates.</summary>
    public AlListener Listener { get; private set; }

    public void SetListener(AlListener listener)
    {
        Listener = listener;
        foreach (var source in _sources)
            if (source.Is3D) source.Rolloff = listener.Rolloff;
    }

    public void Start3D(int source, int buffer, ChannelStart start, Vector3 position, Vector3 velocity)
    {
        Start(source, buffer, start with { Pan = 0 });
        var s = _sources[source];
        s.Pan = 0;
        s.Is3D = true;
        s.Relative = false;
        s.Rolloff = Listener.Rolloff;
        s.ReferenceDistance = Spatial.ReferenceDistance;
        s.MaxDistance = Spatial.MaxDistance;
        s.SpatialPosition = position;
        s.SpatialVelocity = velocity;
    }

    public void SetPosition(int source, Vector3 position, Vector3 velocity)
    {
        var s = _sources[source];
        if (!s.Is3D) return;
        s.SpatialPosition = position;
        s.SpatialVelocity = velocity;
    }

    /// <summary>Where the source is as the listener hears it: relative to the listener's position (a 2D source already
    /// is), in OpenAL coordinates.</summary>
    private Vector3 Offset(NullSource s) => s.Relative ? s.SpatialPosition : s.SpatialPosition - Listener.Position;

    /// <summary>
    /// The gain distance gives the source under OpenAL's AL_INVERSE_DISTANCE_CLAMPED model, from what the backend was
    /// told: <c>ref / (ref + rolloff * (clamp(distance, ref, max) - ref))</c> (the source's own volume not included).
    /// </summary>
    public float DistanceGain(int source)
    {
        var s = _sources[source];
        var distance = Math.Clamp(Offset(s).Length(), s.ReferenceDistance, s.MaxDistance);
        return s.ReferenceDistance / (s.ReferenceDistance + s.Rolloff * (distance - s.ReferenceDistance));
    }

    /// <summary>How far to the listener's right the source is heard, from -1 (straight left) through 0 (ahead, behind,
    /// above or on the listener) to 1 (straight right): the direction to the source along the listener's right, which
    /// in OpenAL's right-handed space is at × up (for a 2D source, listener-relative +X).</summary>
    public float Side(int source)
    {
        var s = _sources[source];
        var offset = Offset(s);
        if (offset.Length() < 1e-6f) return 0;
        var right = s.Relative ? Vector3.UnitX : Vector3.Normalize(Vector3.Cross(Listener.At, Listener.Up));
        return Vector3.Dot(Vector3.Normalize(offset), right);
    }

    /// <summary>The frame count of a buffer that exists.</summary>
    public int BufferFrames(int buffer) => _buffers[buffer].Frames;

    /// <summary>The channel count of a buffer that exists.</summary>
    public int BufferChannels(int buffer) => _buffers[buffer].Channels;

    public void Stop(int source)
    {
        var s = _sources[source];
        s.State = NullSourceState.Stopped;
        s.Streaming = false;
        s.Pending.Clear();
    }

    public void Pause(int source)
    {
        CatchUp();
        if (_sources[source].State == NullSourceState.Playing) _sources[source].State = NullSourceState.Paused;
    }

    public void Resume(int source)
    {
        CatchUp();
        if (_sources[source].State == NullSourceState.Paused) _sources[source].State = NullSourceState.Playing;
    }

    public void SetPitch(int source, int hertz)
    {
        CatchUp();
        _sources[source].Pitch = hertz;
    }

    public void SetVolume(int source, float volume) => _sources[source].Volume = volume;

    public void SetPan(int source, float pan)
    {
        var s = _sources[source];
        if (s.Is3D) return;
        s.Pan = pan;
        s.SpatialPosition = PanPosition(s, pan);
    }

    /// <summary>How many times <see cref="IsFinished"/> was asked.</summary>
    public int IsFinishedCalls { get; private set; }

    public bool IsFinished(int source)
    {
        IsFinishedCalls++;
        CatchUp();
        return _sources[source].State == NullSourceState.Stopped;
    }

    public void Dispose()
    {
        foreach (var source in _sources) source.State = NullSourceState.Stopped;
        _buffers.Clear();
    }
}
