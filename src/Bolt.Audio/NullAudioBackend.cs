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
    public NullSourceState State { get; set; }

    /// <summary>How far through its buffer the source is, in frames.</summary>
    public double Position { get; set; }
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

    private readonly Dictionary<int, int> _buffers = new(); // id → frame count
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
            var frames = _buffers.GetValueOrDefault(source.Buffer);
            source.Position += seconds * source.Pitch;
            if (source.Position < frames) continue;
            if (source.Loop && frames > 0) source.Position %= frames;
            else source.State = NullSourceState.Stopped;
        }
    }

    public int CreateBuffer(PcmAudio audio)
    {
        var id = _nextBuffer++;
        _buffers[id] = audio.FrameCount;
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
        s.Position = 0;
        s.State = NullSourceState.Playing;
    }

    public void Stop(int source) => _sources[source].State = NullSourceState.Stopped;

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

    public void SetPan(int source, float pan) => _sources[source].Pan = pan;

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
