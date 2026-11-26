using NLayer;

namespace Bolt.Audio;

/// <summary>MPEG audio (layers 1, 2 and 3: MP3 and MP2) through NLayer, read from a stream it owns.</summary>
internal sealed class Mp3Decoder : IAudioDecoder
{
    private readonly Stream _stream;
    private readonly long _start;
    private MpegFile _file;
    private float[] _floats = [];

    private Mp3Decoder(Stream stream)
    {
        _stream = stream;
        _start = stream.Position;
        _file = new MpegFile(stream);
        Channels = _file.Channels;
        SampleRate = _file.SampleRate;
    }

    /// <summary>A decoder over the stream, which it then owns; null (the stream disposed) when the stream holds no MPEG
    /// audio it can play.</summary>
    public static Mp3Decoder? Open(Stream stream)
    {
        Mp3Decoder? decoder = null;
        try
        {
            decoder = new Mp3Decoder(stream);
            if (AudioFile.SupportedChannels(decoder.Channels) && decoder.SampleRate > 0) return decoder;
        }
        catch (Exception)
        {
            // NLayer throws a variety of exceptions on data that is not MPEG audio: it simply is not an MP3.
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
        var n = _file.ReadSamples(_floats, 0, samples.Length);
        n -= n % Channels;
        FloatSamples.ToInt16(_floats.AsSpan(0, n), samples);
        return n;
    }

    public void Rewind()
    {
        _file.Dispose();
        _stream.Position = _start;
        _file = new MpegFile(_stream);
    }

    public void Dispose()
    {
        _file.Dispose();
        _stream.Dispose();
    }
}
