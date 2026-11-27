namespace Bolt.Audio;

/// <summary>Decoded sound in memory: signed 16-bit samples, interleaved when there are two channels.</summary>
internal sealed class PcmAudio
{
    public PcmAudio(int channels, int sampleRate, short[] samples)
    {
        if (channels is not (1 or 2)) throw new ArgumentOutOfRangeException(nameof(channels), channels, "1 or 2 channels");
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        Channels = channels;
        SampleRate = sampleRate;
        Samples = samples;
    }

    /// <summary>1 (mono) or 2 (stereo: left, right).</summary>
    public int Channels { get; }

    /// <summary>Frames a second, in hertz.</summary>
    public int SampleRate { get; }

    public short[] Samples { get; }

    /// <summary>How many frames (one sample a channel) there are.</summary>
    public int FrameCount => Samples.Length / Channels;

    /// <summary>The same sound with its two channels averaged into one; a mono sound is returned as it is.</summary>
    public PcmAudio ToMono()
    {
        if (Channels == 1) return this;
        var mono = new short[FrameCount];
        for (var i = 0; i < mono.Length; i++) mono[i] = (short)((Samples[2 * i] + Samples[2 * i + 1]) >> 1);
        return new PcmAudio(1, SampleRate, mono);
    }
}
