using NVorbis;

namespace Bolt.Audio;

/// <summary>Ogg Vorbis through NVorbis, read from a stream it owns.</summary>
internal sealed class VorbisDecoder : IAudioDecoder
{
    private readonly Stream _stream;
    private readonly long _start;
    private VorbisReader _reader;
    private float[] _floats = [];

    private VorbisDecoder(Stream stream)
    {
        _stream = stream;
        _start = stream.Position;
        _reader = new VorbisReader(stream, closeOnDispose: false);
        Channels = _reader.Channels;
        SampleRate = _reader.SampleRate;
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
        if (_floats.Length < samples.Length) _floats = new float[samples.Length];
        var n = _reader.ReadSamples(_floats.AsSpan(0, samples.Length));
        n -= n % Channels;
        FloatSamples.ToInt16(_floats.AsSpan(0, n), samples);
        return n;
    }

    public void Rewind()
    {
        _reader.Dispose();
        _stream.Position = _start;
        _reader = new VorbisReader(_stream, closeOnDispose: false);
    }

    public void Dispose()
    {
        _reader.Dispose();
        _stream.Dispose();
    }
}
