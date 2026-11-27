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
    /// audio it can play (mono or stereo at a supported rate).</summary>
    public static Mp3Decoder? Open(Stream stream)
    {
        Mp3Decoder? decoder = null;
        try
        {
            if (!TagFits(stream))
            {
                stream.Dispose();
                return null;
            }
            decoder = new Mp3Decoder(stream);
            if (AudioFile.SupportedFormat(decoder.Channels, decoder.SampleRate)) return decoder;
        }
        catch (Exception)
        {
            // NLayer throws a variety of exceptions on data that is not MPEG audio: it simply is not an MP3.
        }
        if (decoder is not null) decoder.Dispose();
        else stream.Dispose();
        return null;
    }

    /// <summary>
    /// False when the stream starts with an ID3v2 tag whose size is not a valid syncsafe number or claims more than the
    /// stream holds. NLayer allocates by the tag's claimed size (two buffers of it), so a 20-byte file claiming a
    /// 256 MB tag would otherwise cost half a gigabyte; such a file has no audio after its tag anyway. The stream is
    /// left where it was.
    /// </summary>
    private static bool TagFits(Stream stream)
    {
        if (!stream.CanSeek) return true;
        var start = stream.Position;
        Span<byte> header = stackalloc byte[10];
        var read = stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
        stream.Position = start;
        if (read < header.Length || !header.StartsWith("ID3"u8)) return true;
        var sizeBytes = header[6..10];
        foreach (var b in sizeBytes)
            if (b >= 0x80) return false;
        long size = sizeBytes[0] << 21 | sizeBytes[1] << 14 | sizeBytes[2] << 7 | sizeBytes[3];
        var footer = (header[5] & 0x10) != 0 ? 10 : 0;
        return start + header.Length + size + footer <= stream.Length;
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
