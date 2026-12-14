using System.Numerics;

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
    private float _volume = 1, _pan, _reverb = 1;
    private bool _loop, _disposed;

    private Sound(AudioDevice device, int buffer, PcmAudio audio, Func<PcmAudio?>? reload)
    {
        _device = device;
        _buffer = buffer;
        SampleRate = audio.SampleRate;
        ChannelCount = audio.Channels;
        FrameCount = audio.FrameCount;
        if (audio.Channels == 2) Reload = reload;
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
            return Create(AudioDevice.Default, forceMono ? audio.ToMono() : audio, () => Redecode(path));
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

    /// <summary>The file decoded again, for a stereo sound's first 3D play; null when it is gone or no longer decodes.</summary>
    private static PcmAudio? Redecode(string path) => ReadFile(path) is { } bytes ? AudioFile.Decode(bytes, path) : null;

    /// <summary>A sound from samples already decoded, on <see cref="AudioDevice.Default"/>. The samples are not kept:
    /// <paramref name="reload"/> (if any) gives them again when a stereo sound first plays in 3D.</summary>
    internal static Sound FromPcm(PcmAudio audio, Func<PcmAudio?>? reload = null) =>
        Create(AudioDevice.Default, audio, reload) ?? throw new InvalidOperationException("the audio backend could not make a buffer");

    private static Sound? Create(AudioDevice device, PcmAudio audio, Func<PcmAudio?>? reload)
    {
        var buffer = device.CreateBuffer(audio);
        return buffer < 0 ? null : new Sound(device, buffer, audio, reload);
    }

    /// <summary>Frames a second the sound was recorded at, in hertz.</summary>
    internal int SampleRate { get; }

    /// <summary>1 (mono) or 2 (stereo).</summary>
    internal int ChannelCount { get; }

    /// <summary>The length in frames (one sample a channel).</summary>
    internal int FrameCount { get; }

    internal int Buffer => _buffer;

    /// <summary>Decodes a stereo sound's samples again, for the mono mix of its first 3D play (the samples are not kept
    /// after the upload); null for a mono sound, or one with no way back to its samples.</summary>
    internal Func<PcmAudio?>? Reload { get; }

    /// <summary>A stereo sound's mono mix for 3D play, made the first time it plays in 3D; -1 until then. Used under the
    /// device's lock.</summary>
    internal int MonoBuffer { get; set; } = -1;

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

    /// <summary>How much of new channels goes into the world reverb, 0 to 1 (1 to begin with); see
    /// <see cref="Channel.ReverbSend"/>.</summary>
    public float ReverbSend
    {
        get { ThrowIfDisposed(); return _reverb; }
        set { ThrowIfDisposed(); _reverb = Channel.ClampVolume(value); }
    }

    /// <summary>Starts the sound on a new channel with this sound's settings. When every voice of the device is busy the
    /// oldest channel that does not loop is ended to make room; when all of them loop, the channel returned has already
    /// finished.</summary>
    public Channel Play()
    {
        ThrowIfDisposed();
        return _device.Play(this, new ChannelStart(_loop, _pitch > 0 ? _pitch : SampleRate, _volume, _pan, _reverb));
    }

    /// <summary>
    /// Starts the sound on a new 3D channel at <paramref name="position"/>, moving at <paramref name="velocity"/> (units
    /// a second, for doppler), in Blitz3D's left-handed coordinates (+X right, +Y up, +Z forward); a NaN or infinite
    /// component counts as 0. It is heard through <see cref="AudioDevice.Listener"/>: louder near it, from its side
    /// (the formulas are on <see cref="Bolt.Audio.Listener"/>). The sound's <see cref="Loop"/>, <see cref="Pitch"/> and
    /// <see cref="Volume"/> apply; <see cref="Pan"/> does not. Move the channel with <see cref="Channel.SetPosition"/>.
    /// <para>
    /// OpenAL places only mono sound, so a stereo sound plays its two channels averaged: the mix is made the first time
    /// the sound plays in 3D, by decoding the file again, and kept with it (if the file is gone or no longer decodes, the
    /// channel returned has already finished). Loading with
    /// <c>forceMono</c>, as Blitz3D's <c>Load3DSound</c> does, avoids the second buffer.
    /// </para>
    /// When every voice is busy the oldest channel that does not loop is ended to make room; when all of them loop, the
    /// channel returned has already finished.
    /// </summary>
    public Channel Play3D(Vector3 position, Vector3 velocity)
    {
        ThrowIfDisposed();
        return _device.Play3D(this, new ChannelStart(_loop, _pitch > 0 ? _pitch : SampleRate, _volume, 0, _reverb), position, velocity);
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
