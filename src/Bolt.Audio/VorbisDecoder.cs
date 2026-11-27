using NVorbis;
using NVorbis.Ogg;

namespace Bolt.Audio;

/// <summary>Ogg Vorbis through NVorbis, read from a stream it owns: NVorbis's Ogg reader and its Vorbis decoder, with
/// <see cref="GuardedVorbisPackets"/> between them. The file's first logical stream is played, and it has to be
/// Vorbis; any others are passed over unread. The sound is cut where the stream's last page says it ends, here rather
/// than in NVorbis (see the guard for why).</summary>
internal sealed class VorbisDecoder : IAudioDecoder
{
    private readonly Stream _stream;
    private readonly long _start;
    private ContainerReader _container;
    private StreamDecoder _decoder;
    private GuardedVorbisPackets _packets;
    private bool _ended; // cut at the stream's end position: nothing more is given
    private readonly float[] _floats = new float[ChunkSamples];

    /// <summary>How many samples are decoded at a time (a whole number of frames, mono or stereo): the float buffer
    /// stays this size whatever the size of the destination.</summary>
    private const int ChunkSamples = 8192;

    private VorbisDecoder(Stream stream)
    {
        _stream = stream;
        _start = stream.Position;
        (_container, _decoder, _packets) = Begin(stream);
        Channels = _decoder.Channels;
        SampleRate = _decoder.SampleRate;
    }

    /// <summary>Reads the stream's headers from where it stands. Throws (NVorbis's exceptions, or the guard's) when it
    /// does not start with a Vorbis stream that can be decoded.</summary>
    private static (ContainerReader, StreamDecoder, GuardedVorbisPackets) Begin(Stream stream)
    {
        var container = new ContainerReader(stream, closeOnDispose: false);
        StreamDecoder? decoder = null;
        GuardedVorbisPackets? guarded = null;
        try
        {
            container.NewStreamCallback = packets =>
            {
                if (decoder is not null) return false; // a further stream in the file: not played, so not read either
                guarded = new GuardedVorbisPackets(packets);
                decoder = new StreamDecoder(guarded);
                return true;
            };
            if (!container.TryInit() || decoder is null || guarded is null) throw new InvalidDataException("no Vorbis stream");
            return (container, decoder, guarded);
        }
        catch
        {
            decoder?.Dispose();
            container.Dispose();
            throw;
        }
    }

    /// <summary>A decoder over the stream, which it then owns; null (the stream disposed) when the stream holds no
    /// mono or stereo Vorbis audio at a supported rate.</summary>
    public static VorbisDecoder? Open(Stream stream)
    {
        VorbisDecoder? decoder = null;
        try
        {
            decoder = new VorbisDecoder(stream);
            if (AudioFile.SupportedFormat(decoder.Channels, decoder.SampleRate)) return decoder;
        }
        catch (Exception)
        {
            // NVorbis throws a variety of exceptions on data that is not Ogg Vorbis: it simply is not one.
        }
        if (decoder is not null) decoder.Dispose();
        else stream.Dispose();
        return null;
    }

    public int Channels { get; }

    public int SampleRate { get; }

    public int Read(Span<short> samples)
    {
        var count = samples.Length - samples.Length % Channels;
        var total = 0;
        // In pieces of the float buffer's fixed size, however many samples are asked for at once.
        while (total < count && !_ended)
        {
            var n = _decoder.Read(_floats, 0, Math.Min(count - total, _floats.Length));
            n -= n % Channels;
            var read = n;
            // The decoder was not told where the stream's last page says the sound ends, and gives its last block whole:
            // what lies past that position (the encoder's padding) is dropped here, as the decoder itself would have.
            if (_packets.EndPosition is { } end && _decoder.SamplePosition > end)
            {
                n -= (int)Math.Min(_decoder.SamplePosition - end, n / Channels) * Channels;
                _ended = true;
            }
            FloatSamples.ToInt16(_floats.AsSpan(0, n), samples[total..]);
            total += n;
            if (read == 0) break; // the data has ended, or broken off
        }
        return total;
    }

    public void Rewind()
    {
        End();
        _stream.Position = _start;
        (_container, _decoder, _packets) = Begin(_stream);
        _ended = false;
    }

    private void End()
    {
        _decoder.Dispose();
        _container.Dispose();
    }

    public void Dispose()
    {
        End();
        _stream.Dispose();
    }
}
