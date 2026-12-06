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
