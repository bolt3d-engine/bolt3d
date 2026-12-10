namespace Bolt.Video.Tests;

public class MpegAudioStreamTests
{
    [Fact]
    public void Audio_of_sound30_reads_back_as_the_reference()
    {
        var expected = Clips.Bytes("sound30.mp2");
        using var stream = MpegAudioStream.Open(Clips.Path("sound30.mpg"));
        Assert.NotNull(stream);
        Assert.True(stream.CanRead);
        Assert.False(stream.CanSeek);
        var actual = new byte[expected.Length];
        stream.ReadExactly(actual);
        Assert.Equal(expected, actual);
        Assert.Equal(expected.Length, stream.Position);
        Assert.Equal(0, stream.Read(new byte[10], 0, 10));
    }

    [Fact]
    public void Small_reads_return_the_same_bytes()
    {
        var expected = Clips.Bytes("sound30.mp2");
        using var stream = MpegAudioStream.Open(new MemoryStream(Clips.Bytes("sound30.mpg")));
        Assert.NotNull(stream);
        var all = new MemoryStream();
        var piece = new byte[7];
        int n;
        while ((n = stream.Read(piece, 0, piece.Length)) > 0) all.Write(piece, 0, n);
        Assert.Equal(expected, all.ToArray());
    }

    [Fact]
    public void Seeking_and_length_are_not_supported()
    {
        using var stream = MpegAudioStream.Open(Clips.Path("sound30.mpg"))!;
        Assert.Throws<NotSupportedException>(() => stream.Length);
        Assert.Throws<NotSupportedException>(() => stream.Position = 0);
        Assert.Throws<NotSupportedException>(() => stream.Seek(0, SeekOrigin.Begin));
        Assert.Throws<NotSupportedException>(() => stream.Write(new byte[1], 0, 1));
    }

    [Fact]
    public void A_movie_without_sound_gives_null()
    {
        Assert.Null(MpegAudioStream.Open(Clips.Path("ipb25.mpg")));
        Assert.Null(MpegAudioStream.Open(Clips.Path("bare.m1v")));
    }

    [Fact]
    public void Missing_file_folder_and_non_mpeg_give_null()
    {
        Assert.Null(MpegAudioStream.Open(Path.Combine(AppContext.BaseDirectory, "no-such-movie.mpg")));
        Assert.Null(MpegAudioStream.Open(AppContext.BaseDirectory));
        Assert.Null(MpegAudioStream.Open(new MemoryStream(Enumerable.Repeat((byte)0x55, 64).ToArray())));
    }

    [Fact]
    public void Audio_after_the_probe_range_gives_null_without_reading_the_whole_file()
    {
        var video = Clips.Bytes("ipb25.mpg");
        var sound = Clips.Bytes("sound30.mpg");
        var data = new MemoryStream();
        for (var i = 0; i < 120; i++) data.Write(video);
        Assert.True(data.Length > MpegAudioStream.ProbeBytes);
        data.Write(sound);
        var source = new CountingStream(data.ToArray());
        Assert.Null(MpegAudioStream.Open(source));
        Assert.InRange(source.Count, 1, MpegAudioStream.ProbeBytes + 2 * MpegDemuxer.ReadBufferBytes);
    }

    [Fact]
    public void Reading_one_byte_at_a_time_gives_the_sound_unchanged_to_its_last_byte()
    {
        var expected = Clips.Bytes("sound30.mp2");
        using var stream = MpegAudioStream.Open(Clips.Path("sound30.mpg"))!;
        var actual = new List<byte>();
        var one = new byte[1];
        while (stream.Read(one, 0, 1) == 1) actual.Add(one[0]);
        Assert.Equal(expected, actual.ToArray());
        Assert.Equal(expected.Length, stream.Position);
    }

    /// <summary>A program stream of a pack header and one audio packet (stream C0, no time stamps) per payload.</summary>
    private static MemoryStream AudioOnly(params byte[][] payloads)
    {
        var data = new MemoryStream();
        data.Write([0, 0, 1, 0xBA, 0x21, 0x11, 0x11, 0x11, 0x11, 0x80, 0x11, 0x11]);
        foreach (var payload in payloads)
        {
            var length = payload.Length + 1;
            data.Write([0, 0, 1, 0xC0, (byte)(length >> 8), (byte)length, 0x0F]);
            data.Write(payload);
        }
        data.Position = 0;
        return data;
    }

    /// <summary>Bytes 0x55, with an ID3v2 tag header of the given syncsafe size at <paramref name="at"/>.</summary>
    private static byte[] WithTag(int length, int at, int size)
    {
        var bytes = Enumerable.Repeat((byte)0x55, length).ToArray();
        "ID3"u8.CopyTo(bytes.AsSpan(at));
        bytes[at + 3] = 4;
        bytes[at + 4] = 0;
        bytes[at + 5] = 0;
        for (var i = 0; i < 4; i++) bytes[at + 6 + i] = (byte)((size >> (7 * (3 - i))) & 0x7F);
        return bytes;
    }

    private static byte[] ReadAll(Stream stream, int piece)
    {
        var all = new MemoryStream();
        var buffer = new byte[piece];
        int n;
        while ((n = stream.Read(buffer, 0, piece)) > 0) all.Write(buffer, 0, n);
        return all.ToArray();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4096)]
    public void A_small_ID3_tag_passes_unchanged(int piece)
    {
        var sound = WithTag(300, 1, 100);
        using var stream = MpegAudioStream.Open(AudioOnly(sound))!;
        Assert.Equal(sound, ReadAll(stream, piece));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(7, 5)]
    [InlineData(150, 4096)]
    public void A_large_ID3_tag_loses_its_I_wherever_it_is(int at, int piece)
    {
        var sound = WithTag(300, at, MpegAudioStream.MaxTagBytes + 1);
        using var stream = MpegAudioStream.Open(AudioOnly(sound))!;
        var expected = (byte[])sound.Clone();
        expected[at] = 0;
        Assert.Equal(expected, ReadAll(stream, piece));
    }

    [Fact]
    public void A_large_ID3_tag_split_across_packets_loses_its_I()
    {
        var sound = WithTag(40, 10, 1 << 27);
        using var stream = MpegAudioStream.Open(AudioOnly(sound[..12], sound[12..13], sound[13..]))!;   // "ID" | "3" | rest
        var expected = (byte[])sound.Clone();
        expected[10] = 0;
        Assert.Equal(expected, ReadAll(stream, 7));
    }

    [Fact]
    public void A_tag_header_cut_short_by_the_end_passes_unchanged()
    {
        var sound = WithTag(22, 12, 1 << 27)[..21];   // the last size byte is missing
        using var stream = MpegAudioStream.Open(AudioOnly(sound))!;
        Assert.Equal(sound, ReadAll(stream, 2));
    }

    private sealed class CountingStream(byte[] data) : MemoryStream(data)
    {
        public long Count { get; private set; }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var n = base.Read(buffer, offset, count);
            Count += n;
            return n;
        }
    }
}
