namespace Bolt.Audio.Tests;

/// <summary>
/// Pins what <see cref="VorbisDecoder"/> gives for the Ogg fixture: the same samples as plain NVorbis's own
/// <c>VorbisReader</c> on the same file (which is what Bolt.Audio used before the guard came between NVorbis's two
/// halves), whatever the size of the reads and also after a rewind, and a recorded count and checksum of them.
/// </summary>
public sealed class VorbisEqualityTests
{
    /// <summary>FNV-1a (64 bits) over the fixture's decoded samples, low byte first, recorded from the decoder as it
    /// stood when this test was written. Should NVorbis's floating-point results ever differ in a last bit on another
    /// machine, this number is what to look at; the comparison with VorbisReader below does not depend on it.</summary>
    private const ulong ToneChecksum = 12142067346059660409UL;

    private static ulong Checksum(ReadOnlySpan<short> samples)
    {
        var hash = 14695981039346656037UL;
        foreach (var sample in samples)
        {
            hash = (hash ^ (byte)sample) * 1099511628211UL;
            hash = (hash ^ (byte)(sample >> 8)) * 1099511628211UL;
        }
        return hash;
    }

    /// <summary>The whole file through plain NVorbis, converted to 16 bits as Bolt.Audio converts.</summary>
    private static short[] ThroughVorbisReader(byte[] file)
    {
        using var reader = new NVorbis.VorbisReader(new MemoryStream(file), closeOnDispose: true);
        var floats = new List<float>();
        var buffer = new float[4096 * reader.Channels];
        for (int n; (n = reader.ReadSamples(buffer, 0, buffer.Length)) > 0;) floats.AddRange(buffer.AsSpan(0, n));
        var samples = new short[floats.Count];
        FloatSamples.ToInt16(floats.ToArray(), samples);
        return samples;
    }

    private static short[] ReadToEnd(VorbisDecoder decoder, int framesARead)
    {
        var samples = new List<short>();
        var buffer = new short[framesARead * decoder.Channels];
        for (int n; (n = decoder.Read(buffer)) > 0;) samples.AddRange(buffer.AsSpan(0, n));
        return [.. samples];
    }

    [Fact]
    public void The_ogg_fixture_decodes_to_its_recorded_count_and_checksum()
    {
        var audio = AudioFile.Decode(File.ReadAllBytes(Tones.Ogg), Tones.Ogg)!;
        Assert.Equal((1, 22050, Tones.OggFrames), (audio.Channels, audio.SampleRate, audio.FrameCount));
        Assert.Equal(ToneChecksum, Checksum(audio.Samples));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(64)]
    [InlineData(1000)]
    [InlineData(4096)]
    [InlineData(8192)]
    [InlineData(100_000)]
    public void The_ogg_fixture_decodes_as_plain_NVorbis_decodes_it_in_reads_of_any_size_and_after_a_rewind(int framesARead)
    {
        var file = File.ReadAllBytes(Tones.Ogg);
        var expected = ThroughVorbisReader(file);
        Assert.Equal(Tones.OggFrames, expected.Length);

        using var decoder = VorbisDecoder.Open(new MemoryStream(file))!;
        Assert.Equal(expected, ReadToEnd(decoder, framesARead));
        Assert.Equal(0, decoder.Read(new short[16]));
        decoder.Rewind();
        Assert.Equal(expected, ReadToEnd(decoder, framesARead));
    }
}
