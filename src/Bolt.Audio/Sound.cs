namespace Bolt.Audio;

/// <summary>
/// A sound decoded into memory, ready to play any number of times at once. <see cref="Loop"/>, <see cref="Pitch"/>,
/// <see cref="Volume"/> and <see cref="Pan"/> are the settings each new channel starts with; changing them leaves
/// channels already playing alone. Dispose it when done: its channels stop.
/// </summary>
public sealed class Sound : IDisposable
{
    private readonly AudioDevice _device;
    private readonly int _buffer;
    private int _pitch;
    private float _volume = 1, _pan;
    private bool _loop, _disposed;

    private Sound(AudioDevice device, int buffer, PcmAudio audio)
    {
        _device = device;
        _buffer = buffer;
        SampleRate = audio.SampleRate;
        ChannelCount = audio.Channels;
        FrameCount = audio.FrameCount;
    }

    /// <summary>
    /// Loads a sound file on <see cref="AudioDevice.Default"/>, decoding it whole into memory: WAV (PCM, 8 or 16 bits,
    /// mono or stereo, or MPEG audio inside a WAV), MP3 (and MP2) and Ogg Vorbis, mono or stereo. The content decides
    /// the kind, the extension only when the content does not say. Returns null when the file is missing, unreadable,
    /// larger than 512 MB, or not a sound this library can decode; a file cut short loads up to where it ends. It
    /// never throws for a bad file.
    /// <paramref name="forceMono"/> mixes a stereo file down to one channel.
    /// </summary>
    public static Sound? Load(string path, bool forceMono = false)
    {
        try
        {
            var bytes = ReadFile(path);
            if (bytes is null) return null;
            if (AudioFile.Decode(bytes, path) is not { } audio) return null;
            return Create(AudioDevice.Default, forceMono ? audio.ToMono() : audio);
        }
        catch (OutOfMemoryException)
        {
            // A file under the cap can still decode to more than the process can hold: it fails to load.
            return null;
        }
    }

    /// <summary>The largest file <see cref="Load"/> reads: 512 MB. A larger one fails to load without being read.</summary>
    internal const long MaxFileBytes = 512L << 20;

    /// <summary>The whole file, or null when it is missing, unreadable or larger than <see cref="MaxFileBytes"/>.</summary>
    internal static byte[]? ReadFile(string path)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (file.Length > MaxFileBytes) return null;
            var bytes = new byte[file.Length];
            file.ReadExactly(bytes);
            return bytes;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>A sound from samples already decoded, on <see cref="AudioDevice.Default"/>.</summary>
    internal static Sound FromPcm(PcmAudio audio) =>
        Create(AudioDevice.Default, audio) ?? throw new InvalidOperationException("the audio backend could not make a buffer");

    private static Sound? Create(AudioDevice device, PcmAudio audio)
    {
        var buffer = device.CreateBuffer(audio);
        return buffer < 0 ? null : new Sound(device, buffer, audio);
    }

    /// <summary>Frames a second the sound was recorded at, in hertz.</summary>
    internal int SampleRate { get; }

    /// <summary>1 (mono) or 2 (stereo).</summary>
    internal int ChannelCount { get; }

    /// <summary>The length in frames (one sample a channel).</summary>
    internal int FrameCount { get; }

    internal int Buffer => _buffer;

    /// <summary>Whether new channels play the sound over and over until stopped. False to begin with.</summary>
    public bool Loop
    {
        get { ThrowIfDisposed(); return _loop; }
        set { ThrowIfDisposed(); _loop = value; }
    }

    /// <summary>The rate in hertz new channels play at; 0 (the start value), or any value not above 0, means the rate
    /// the sound was recorded at.</summary>
    public int Pitch
    {
        get { ThrowIfDisposed(); return _pitch; }
        set { ThrowIfDisposed(); _pitch = value; }
    }

    /// <summary>The volume new channels start at, 0 to 1 (1 to begin with); see <see cref="Channel.Volume"/>.</summary>
    public float Volume
    {
        get { ThrowIfDisposed(); return _volume; }
        set { ThrowIfDisposed(); _volume = Channel.ClampVolume(value); }
    }

    /// <summary>The pan new channels start at, -1 to 1 (0 to begin with); see <see cref="Channel.Pan"/>.</summary>
    public float Pan
    {
        get { ThrowIfDisposed(); return _pan; }
        set { ThrowIfDisposed(); _pan = Channel.ClampPan(value); }
    }

    /// <summary>Starts the sound on a new channel with this sound's settings. When every voice of the device is busy the
    /// oldest channel that does not loop is ended to make room; when all of them loop, the channel returned has already
    /// finished.</summary>
    public Channel Play()
    {
        ThrowIfDisposed();
        return _device.Play(this, new ChannelStart(_loop, _pitch > 0 ? _pitch : SampleRate, _volume, _pan));
    }

    /// <summary>Stops the sound's channels and frees it. Disposing twice does nothing.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _device.Free(this);
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
