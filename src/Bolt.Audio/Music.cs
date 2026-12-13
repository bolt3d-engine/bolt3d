namespace Bolt.Audio;

/// <summary>
/// Music streamed from a file while it plays, as Blitz3D's <c>PlayMusic</c> does: WAV, MP3 (and MP2) and Ogg Vorbis.
/// Only a short queue of decoded sound is held at a time, refilled in the background by a thread of the
/// <see cref="AudioDevice"/>. Blitz3D streams a file whose name contains ".raw", ".wav", ".mp2", ".mp3", ".ogg", ".wma"
/// or ".asf" and plays anything else as tracker music or MIDI; of those Bolt plays WAV, MP3 and OGG, and the rest
/// give null with the reason in <see cref="LastError"/>.
/// </summary>
public static class Music
{
    private static readonly string[] Streamed = [".wav", ".mp2", ".mp3", ".ogg"];
    private static readonly string[] StreamedUnsupported = [".raw", ".wma", ".asf"];
    private static readonly string[] Tracker = [".mod", ".s3m", ".xm", ".it"];
    private static readonly string[] Midi = [".mid", ".midi", ".rmi"];

    private static volatile string? s_lastError;

    /// <summary>
    /// Why the latest <see cref="Play"/> (or <see cref="PlayMpegAudio"/>) returned null, or a channel that has already
    /// finished: for example "tracker music (.xm) is not supported", "MIDI is not supported", ".wma is not supported", "cannot open …", "not a sound
    /// file Bolt can decode", "no free sound channel" (every voice is held by a looping channel) or "out of memory";
    /// null after a <see cref="Play"/> whose channel started. Written once, at the end of each call. One value for the
    /// whole process (it describes the latest call from any thread), not one per device: there is one device that music
    /// plays on, <see cref="AudioDevice.Default"/>.
    /// </summary>
    public static string? LastError => s_lastError;

    /// <summary>
    /// Starts streaming the file on <see cref="AudioDevice.Default"/> and returns its channel, which is controlled as
    /// any other (<see cref="Channel.Stop"/>, <see cref="Channel.Pause"/>, <see cref="Channel.Volume"/>, …) and plays at
    /// the file's own rate. With <paramref name="loop"/> the file starts over each time it ends, until stopped. A file
    /// that breaks part way through ends there, quietly. Returns null, with <see cref="LastError"/> saying why, when the
    /// name is of a kind Bolt does not play, or the file is missing or not a sound it decodes. When every voice of the
    /// device is held by a looping channel the channel returned has already finished, and <see cref="LastError"/> says
    /// so. Never throws for a bad file, and not when memory runs out either (null, "out of memory").
    /// </summary>
    public static Channel? Play(string path, bool loop = false) => Run(() =>
    {
        if (Unsupported(path) is { } unsupported) return (null, unsupported);
        var device = AudioDevice.Default;
        if (device.IsClosed) return (null, "the audio device is closed");
        var decoder = AudioFile.OpenFile(path, out var error);
        return decoder is null ? (null, error) : Start(device, decoder, loop);
    });

    /// <summary>
    /// Starts streaming MPEG audio (layer I, II or III) read from the stream on <see cref="AudioDevice.Default"/>, not
    /// looping: a movie's sound. The stream is owned from the call on; it is read forward only (it need not seek). Null
    /// (the stream disposed), with <see cref="LastError"/> saying why, when it holds no audio Bolt plays or the device is
    /// closed. A channel that has already finished is returned when no voice is free. Never throws for bad data.
    /// </summary>
    public static Channel? PlayMpegAudio(Stream stream) => Run(() =>
    {
        var device = AudioDevice.Default;
        if (device.IsClosed)
        {
            stream.Dispose();
            return (null, "the audio device is closed");
        }
        // A film's sound stays out of the world reverb.
        return Mp3Decoder.Open(stream) is { } decoder ? Start(device, decoder, loop: false, reverb: 0) : (null, NotDecodable);
    });

    /// <summary>Starts streaming what <paramref name="open"/> gives on <paramref name="device"/>, as
    /// <see cref="Play(string, bool)"/> does with a file (for tests).</summary>
    internal static Channel? Play(AudioDevice device, Func<IAudioDecoder?> open, bool loop) => Run(() =>
        open() is { } decoder ? Start(device, decoder, loop) : (null, NotDecodable));

    /// <summary>Starts streaming what <paramref name="decoder"/> gives, which the stream then owns; null (the decoder
    /// disposed) when it gives nothing at all.</summary>
    internal static Channel? Play(AudioDevice device, IAudioDecoder decoder, bool loop) => Play(device, () => decoder, loop);

    private const string NotDecodable = "not a sound file Bolt can decode";

    private static (Channel?, string?) Start(AudioDevice device, IAudioDecoder decoder, bool loop, float reverb = 1)
    {
        MusicStream stream;
        try
        {
            stream = new MusicStream(decoder, loop, device.StreamChunkSeconds) { Reverb = reverb };
        }
        catch (OutOfMemoryException)
        {
            decoder.Dispose();
            throw;
        }
        var channel = device.PlayStream(stream, out var failure);
        return (channel, channel is null ? NotDecodable : failure);
    }

    /// <summary>Runs one play, writes <see cref="LastError"/> once with its outcome, and turns running out of memory
    /// into null.</summary>
    private static Channel? Run(Func<(Channel? Channel, string? Error)> play)
    {
        (Channel? Channel, string? Error) result;
        try
        {
            result = play();
        }
        catch (OutOfMemoryException)
        {
            // A decoder or a buffer sized past what the process can hold: the music does not play.
            result = (null, "out of memory");
        }
        s_lastError = result.Error;
        return result.Channel;
    }

    /// <summary>Why the name is not one Bolt streams, following Blitz3D's test of the lower-cased name; null when it
    /// is.</summary>
    private static string? Unsupported(string path)
    {
        var name = path.ToLowerInvariant();
        if (Streamed.Any(name.Contains)) return null;
        if (StreamedUnsupported.FirstOrDefault(name.Contains) is { } other) return $"{other} is not supported";
        var extension = Path.GetExtension(name);
        if (Tracker.Contains(extension)) return $"tracker music ({extension}) is not supported";
        if (Midi.Contains(extension)) return "MIDI is not supported";
        return $"\"{extension}\" is not a kind of music Bolt can play (Blitz3D would try it as tracker music or MIDI)";
    }
}

/// <summary>
/// The decoding side of one music channel. Only one thread uses it at a time: the game thread while it is started,
/// then the device's refill (its thread, or an explicit pump), which also disposes it once the channel has finished.
/// </summary>
internal sealed class MusicStream : IDisposable
{
    private readonly IAudioDecoder _decoder;
    private readonly short[] _chunk;
    private bool _disposed;

    public MusicStream(IAudioDecoder decoder, bool loop, double chunkSeconds)
    {
        _decoder = decoder;
        Loop = loop;
        // Decoders only report rates in AudioFile's range, but the buffer is bounded here as well, whatever they say.
        var frames = (int)Math.Clamp(Math.Round((double)decoder.SampleRate * chunkSeconds), 1, MaxChunkFrames);
        _chunk = new short[frames * Math.Clamp(decoder.Channels, 1, 2)];
    }

    /// <summary>The most frames one chunk holds: about 0.37 s at the highest rate a file may claim.</summary>
    internal const int MaxChunkFrames = 1 << 18;

    /// <summary>The length of the chunk buffer, in samples.</summary>
    internal int ChunkSamples => _chunk.Length;

    public bool Loop { get; }

    /// <summary>How much of the music goes into the world reverb.</summary>
    public float Reverb { get; init; } = 1;

    public int Channels => _decoder.Channels;

    public int SampleRate => _decoder.SampleRate;

    /// <summary>The channel playing the stream, set when it starts.</summary>
    public Channel Channel { get; set; } = null!;

    /// <summary>True once the decoder has nothing more to give: the end of a file that does not loop, or an error.</summary>
    public bool Ended { get; private set; }

    /// <summary>The next piece of sound (one chunk, shorter at the end; empty once <see cref="Ended"/>). Valid until the
    /// next call. A looping stream starts the decoder over at its end; any decoder error ends the stream.</summary>
    public ReadOnlySpan<short> Next()
    {
        var filled = 0;
        var rewound = false;
        while (filled < _chunk.Length && !Ended)
        {
            try
            {
                var n = _decoder.Read(_chunk.AsSpan(filled));
                if (n > 0)
                {
                    filled += n;
                    rewound = false;
                }
                else if (Loop && !rewound)
                {
                    _decoder.Rewind();
                    rewound = true; // a file that gives nothing straight after starting over ends instead of spinning
                }
                else
                {
                    Ended = true;
                }
            }
            catch (Exception)
            {
                // Deliberately broad (third-party decoders on damaged data): the music ends quietly where it breaks.
                Ended = true;
            }
        }
        return _chunk.AsSpan(0, filled);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            _decoder.Dispose();
        }
        catch (Exception)
        {
            // Closing a file or a third-party decoder must not take the refill thread down.
        }
    }
}
