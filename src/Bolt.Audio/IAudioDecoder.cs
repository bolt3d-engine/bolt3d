namespace Bolt.Audio;

/// <summary>A sound being decoded piece by piece into signed 16-bit samples, interleaved when there are two channels.</summary>
internal interface IAudioDecoder : IDisposable
{
    /// <summary>1 or 2.</summary>
    int Channels { get; }

    /// <summary>Frames a second, in hertz; above 0.</summary>
    int SampleRate { get; }

    /// <summary>Decodes into <paramref name="samples"/> (whose length is a whole number of frames) and returns how many
    /// samples it wrote, always whole frames; 0 at the end. Throws on data it cannot decode.</summary>
    int Read(Span<short> samples);

    /// <summary>Goes back to the beginning, for looping. Throws when that is not possible.</summary>
    void Rewind();
}

/// <summary>Samples already in memory (a WAV file), handed out as a decoder.</summary>
internal sealed class PcmDecoder(PcmAudio audio) : IAudioDecoder
{
    private int _position;

    public int Channels => audio.Channels;

    public int SampleRate => audio.SampleRate;

    public int Read(Span<short> samples)
    {
        var n = Math.Min(samples.Length, audio.Samples.Length - _position);
        audio.Samples.AsSpan(_position, n).CopyTo(samples);
        _position += n;
        return n;
    }

    public void Rewind() => _position = 0;

    public void Dispose() { }
}

/// <summary>What the managed decoders share: float samples from the library, turned into 16-bit ones.</summary>
internal static class FloatSamples
{
    public static void ToInt16(ReadOnlySpan<float> source, Span<short> target)
    {
        for (var i = 0; i < source.Length; i++)
        {
            var value = source[i] * 32767f;
            // NaN from a damaged frame becomes silence.
            target[i] = float.IsNaN(value) ? (short)0 : (short)Math.Clamp(MathF.Round(value), short.MinValue, short.MaxValue);
        }
    }
}
