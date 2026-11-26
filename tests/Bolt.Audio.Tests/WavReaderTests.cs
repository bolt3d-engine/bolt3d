namespace Bolt.Audio.Tests;

public class WavReaderTests
{
    private static PcmAudio ReadPcm(byte[] file) => Assert.IsType<WavPcm>(WavReader.Read(file)).Audio;

    [Fact]
    public void Sixteen_bit_mono_samples_are_read_as_written()
    {
        var audio = ReadPcm(Wav.Pcm16(1, 22050, 0, 1000, -1000, short.MaxValue, short.MinValue));
        Assert.Equal(1, audio.Channels);
        Assert.Equal(22050, audio.SampleRate);
        Assert.Equal(new short[] { 0, 1000, -1000, short.MaxValue, short.MinValue }, audio.Samples);
        Assert.Equal(5, audio.FrameCount);
    }

    [Fact]
    public void Sixteen_bit_stereo_counts_frames_not_samples()
    {
        var audio = ReadPcm(Wav.Pcm16(2, 44100, 1, 2, 3, 4, 5, 6));
        Assert.Equal(2, audio.Channels);
        Assert.Equal(3, audio.FrameCount);
        Assert.Equal(new short[] { 1, 2, 3, 4, 5, 6 }, audio.Samples);
    }

    [Fact]
    public void Eight_bit_unsigned_samples_become_signed_sixteen_bit()
    {
        var audio = ReadPcm(Wav.Pcm(1, 11025, 8, [128, 0, 255, 129]));
        Assert.Equal(new short[] { 0, -32768, 127 * 256, 256 }, audio.Samples);
    }

    [Fact]
    public void Eight_bit_stereo_is_read()
    {
        var audio = ReadPcm(Wav.Pcm(2, 8000, 8, [128, 128, 0, 255]));
        Assert.Equal(2, audio.FrameCount);
    }

    [Fact]
    public void Chunks_may_come_in_any_order_with_unknown_ones_between()
    {
        var file = new Wav()
            .Chunk("LIST", [1, 2, 3]) // odd size: a pad byte follows
            .Chunk("data", [10, 0, 20, 0, 30, 0])
            .Chunk("junk", [9])
            .Fmt(1, 1, 8000, 16)
            .ToBytes();
        Assert.Equal(new short[] { 10, 20, 30 }, ReadPcm(file).Samples);
    }

    [Fact]
    public void An_odd_sized_data_chunk_is_padded_and_the_chunk_after_it_is_still_found()
    {
        var file = new Wav().Chunk("data", [128, 255, 0]).Fmt(1, 1, 8000, 8).ToBytes();
        Assert.Equal(3, ReadPcm(file).FrameCount);
    }

    [Fact]
    public void A_data_chunk_that_claims_more_than_the_file_holds_is_clamped()
    {
        var file = new Wav().Fmt(1, 1, 8000, 16).Chunk("data", [1, 0, 2, 0, 3, 0], declaredSize: 0x7FFF_FFF0).ToBytes();
        Assert.Equal(new short[] { 1, 2, 3 }, ReadPcm(file).Samples);
    }

    [Fact]
    public void A_partial_last_frame_is_dropped()
    {
        // Stereo 16-bit is 4 bytes a frame: 6 bytes of data is one whole frame.
        var file = new Wav().Fmt(1, 2, 8000, 16).Chunk("data", [1, 0, 2, 0, 3, 0]).ToBytes();
        Assert.Equal(1, ReadPcm(file).FrameCount);
    }

    [Fact]
    public void Extensible_format_with_a_pcm_subformat_is_read()
    {
        var file = new Wav().FmtExtensible(1, 2, 48000, 16).Chunk("data", [1, 0, 2, 0]).ToBytes();
        var audio = ReadPcm(file);
        Assert.Equal(2, audio.Channels);
        Assert.Equal(48000, audio.SampleRate);
        Assert.Equal(new short[] { 1, 2 }, audio.Samples);
    }

    [Fact]
    public void Mp3_in_wav_is_handed_on_as_the_data_chunk()
    {
        byte[] mp3 = [0xFF, 0xFB, 0x90, 0x44, 0, 0, 0];
        var file = new Wav().Fmt(0x55, 1, 22050, 0).Chunk("data", mp3).ToBytes();
        var content = Assert.IsType<WavMp3>(WavReader.Read(file));
        Assert.Equal(mp3, file.AsSpan(content.Offset, content.Length).ToArray());
    }

    [Theory]
    [InlineData(2, 1, 4)]   // Microsoft ADPCM
    [InlineData(3, 1, 32)]  // IEEE float
    [InlineData(1, 1, 24)]
    [InlineData(1, 1, 12)]
    [InlineData(1, 0, 16)]  // no channels
    [InlineData(1, 3, 16)]  // more than stereo
    public void Unsupported_formats_give_nothing(int tag, int channels, int bits)
    {
        var file = new Wav().Fmt(tag, channels, 22050, bits).Chunk("data", new byte[64]).ToBytes();
        Assert.Null(WavReader.Read(file));
    }

    [Fact]
    public void Extensible_with_a_non_pcm_subformat_gives_nothing()
    {
        var file = new Wav().FmtExtensible(3, 1, 22050, 32).Chunk("data", new byte[64]).ToBytes();
        Assert.Null(WavReader.Read(file));
    }

    [Fact]
    public void A_sample_rate_of_zero_gives_nothing()
    {
        Assert.Null(WavReader.Read(new Wav().Fmt(1, 1, 0, 16).Chunk("data", new byte[8]).ToBytes()));
    }

    [Fact]
    public void No_data_chunk_or_no_fmt_chunk_gives_nothing()
    {
        Assert.Null(WavReader.Read(new Wav().Fmt(1, 1, 8000, 16).ToBytes()));
        Assert.Null(WavReader.Read(new Wav().Chunk("data", new byte[8]).ToBytes()));
    }

    [Fact]
    public void An_empty_data_chunk_gives_nothing()
    {
        Assert.Null(WavReader.Read(new Wav().Fmt(1, 1, 8000, 16).Chunk("data", []).ToBytes()));
    }

    [Fact]
    public void Not_a_riff_wave_file_gives_nothing()
    {
        Assert.Null(WavReader.Read([]));
        Assert.Null(WavReader.Read("RIFF"u8.ToArray()));
        Assert.Null(WavReader.Read("RIFF\0\0\0\0AVI LIST\0\0\0\0"u8.ToArray()));
        Assert.Null(WavReader.Read(new byte[1000]));
    }

    [Fact]
    public void Every_truncation_of_a_valid_file_gives_nothing_or_a_shorter_sound()
    {
        var file = new Wav().Chunk("LIST", [1, 2, 3]).Fmt(1, 2, 22050, 16).Chunk("data", new byte[400]).ToBytes();
        for (var length = 0; length < file.Length; length++)
        {
            if (WavReader.Read(file.AsSpan(0, length)) is WavPcm pcm) Assert.True(pcm.Audio.FrameCount < 100);
        }
        Assert.Equal(100, ReadPcm(file).FrameCount);
    }

    [Fact]
    public void A_fmt_chunk_that_claims_more_than_the_file_holds_gives_nothing()
    {
        var file = new Wav().Chunk("fmt ", new byte[16], declaredSize: uint.MaxValue).ToBytes();
        Assert.Null(WavReader.Read(file));
    }

    [Fact]
    public void A_short_fmt_chunk_gives_nothing()
    {
        Assert.Null(WavReader.Read(new Wav().Chunk("fmt ", new byte[10]).Chunk("data", new byte[8]).ToBytes()));
    }

    [Fact]
    public void A_chunk_size_near_the_limit_does_not_wrap_around()
    {
        // A huge chunk before fmt: stepping past it must end the walk, not wrap round to an earlier offset.
        var file = new Wav().Chunk("junk", [], declaredSize: 0xFFFF_FFF8).Fmt(1, 1, 8000, 16).Chunk("data", [1, 0]).ToBytes();
        Assert.Null(WavReader.Read(file));
    }
}
