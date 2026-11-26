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

    /// <summary>
    /// Why the latest <see cref="Play"/> returned null, for example "tracker music (.xm) is not supported", "MIDI is not
    /// supported", ".wma is not supported", "cannot open …" or "not a sound file Bolt can decode"; null after a
    /// <see cref="Play"/> that returned a channel. One value for the whole process (it describes the latest call from
    /// any thread), not one per device: there is one device that music plays on, <see cref="AudioDevice.Default"/>.
    /// </summary>
    public static string? LastError { get; private set; }

    /// <summary>
    /// Starts streaming the file on <see cref="AudioDevice.Default"/> and returns its channel, which is controlled as
    /// any other (<see cref="Channel.Stop"/>, <see cref="Channel.Pause"/>, <see cref="Channel.Volume"/>, …) and plays at
    /// the file's own rate. With <paramref name="loop"/> the file starts over each time it ends, until stopped. A file
    /// that breaks part way through ends there, quietly. Returns null, with <see cref="LastError"/> saying why, when the
    /// name is of a kind Bolt does not play, or the file is missing or not a sound it decodes. Never throws for a bad
    /// file.
    /// </summary>
    public static Channel? Play(string path, bool loop = false)
    {
        LastError = Unsupported(path);
        if (LastError is not null) return null;
        var device = AudioDevice.Default;
        if (device.IsClosed)
        {
            LastError = "the audio device is closed";
            return null;
        }
        var decoder = AudioFile.OpenFile(path, out var error);
        if (decoder is null)
        {
            LastError = error;
            return null;
        }
        var channel = Play(device, decoder, loop);
        if (channel is null) LastError = "not a sound file Bolt can decode";
        return channel;
    }

    /// <summary>Starts streaming what <paramref name="decoder"/> gives, which the stream then owns; null (the decoder
    /// disposed) when it gives nothing at all.</summary>
    internal static Channel? Play(AudioDevice device, IAudioDecoder decoder, bool loop) =>
        device.PlayStream(new MusicStream(decoder, loop, device.StreamChunkSeconds));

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
        var frames = Math.Max(1, (int)Math.Round(decoder.SampleRate * chunkSeconds));
        _chunk = new short[frames * decoder.Channels];
    }

    public bool Loop { get; }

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
