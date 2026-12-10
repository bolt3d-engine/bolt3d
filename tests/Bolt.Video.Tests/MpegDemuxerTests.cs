namespace Bolt.Video.Tests;

public class MpegDemuxerTests
{
    private static (byte[] Video, byte[] Audio) Demux(Stream source, out MpegDemuxer demuxer)
    {
        demuxer = new MpegDemuxer(source);
        var video = new MemoryStream();
        var audio = new MemoryStream();
        while (demuxer.TryReadPacket(out var stream, out var payload))
        {
            Assert.InRange(payload.Length, 1, 65535);
            if (stream == MpegDemuxer.VideoStream) video.Write(payload);
            else
            {
                Assert.Equal(MpegDemuxer.AudioStream, stream);
                audio.Write(payload);
            }
        }
        return (video.ToArray(), audio.ToArray());
    }

    private static (byte[] Video, byte[] Audio) Demux(byte[] data)
    {
        var result = Demux(new MemoryStream(data), out var demuxer);
        demuxer.Dispose();
        return result;
    }

    [Fact]
    public void Video_payloads_of_ipb25_equal_the_reference_stream()
    {
        var (video, audio) = Demux(Clips.Bytes("ipb25.mpg"));
        Assert.Equal(Clips.Bytes("ipb25.m1v"), video);
        Assert.Empty(audio);
    }

    [Fact]
    public void Video_and_audio_of_sound30_equal_the_reference_streams()
    {
        var (video, audio) = Demux(Clips.Bytes("sound30.mpg"));
        Assert.Equal(Clips.Bytes("sound30.m1v"), video);
        Assert.Equal(Clips.Bytes("sound30.mp2"), audio);
    }

    [Fact]
    public void A_bare_video_stream_comes_back_unchanged()
    {
        var data = Clips.Bytes("bare.m1v");
        using var demuxer = new MpegDemuxer(new MemoryStream(data));
        Assert.True(demuxer.IsBareVideo);
        Assert.True(demuxer.LooksLikeMpeg);
        var all = new MemoryStream();
        while (demuxer.TryReadPacket(out var stream, out var payload))
        {
            Assert.Equal(MpegDemuxer.VideoStream, stream);
            Assert.InRange(payload.Length, 1, MpegDemuxer.ReadBufferBytes);
            all.Write(payload);
        }
        Assert.Equal(data, all.ToArray());
    }

    [Fact]
    public void A_program_stream_is_not_bare_video()
    {
        using var demuxer = new MpegDemuxer(new MemoryStream(Clips.Bytes("ipb25.mpg")));
        Assert.False(demuxer.IsBareVideo);
        Assert.True(demuxer.LooksLikeMpeg);
    }

    [Fact]
    public void Not_mpeg_is_reported()
    {
        using var demuxer = new MpegDemuxer(new MemoryStream(Enumerable.Repeat((byte)0x55, 16).ToArray()));
        Assert.False(demuxer.LooksLikeMpeg);
        Assert.False(demuxer.IsBareVideo);
        Assert.False(demuxer.TryReadPacket(out _, out _));
    }

    [Fact]
    public void An_empty_source_is_not_mpeg()
    {
        using var demuxer = new MpegDemuxer(new MemoryStream());
        Assert.False(demuxer.LooksLikeMpeg);
        Assert.False(demuxer.TryReadPacket(out _, out _));
    }

    [Fact]
    public void Every_truncation_of_ipb25_ends_without_throwing()
    {
        var data = Clips.Bytes("ipb25.mpg");
        var whole = Demux(data).Video;
        for (var length = 0; length <= data.Length; length++)
        {
            var (video, _) = Demux(data[..length]);
            Assert.True(whole.AsSpan().StartsWith(video), $"length {length}");
        }
    }

    [Fact]
    public void Garbage_between_packets_is_skipped()
    {
        var data = Clips.Bytes("ipb25.mpg");
        var second = FindPackHeader(data, 1);
        var garbage = new byte[100];
        new Random(1).NextBytes(garbage);
        var damaged = data[..second].Concat(garbage).Concat(data[second..]).ToArray();
        Assert.Equal(Clips.Bytes("ipb25.m1v"), Demux(damaged).Video);
    }

    [Fact]
    public void A_source_that_throws_IOException_ends_the_stream()
    {
        var data = Clips.Bytes("ipb25.mpg");
        var (video, _) = Demux(new FailingStream(data, 4096), out var demuxer);
        demuxer.Dispose();
        Assert.True(video.Length > 0);
        Assert.True(Clips.Bytes("ipb25.m1v").AsSpan().StartsWith(video));
    }

    /// <summary>The offset of the pack header with the given zero-based number.</summary>
    private static int FindPackHeader(byte[] data, int number)
    {
        var seen = 0;
        for (var i = 0; i + 3 < data.Length; i++)
        {
            if (data[i] == 0 && data[i + 1] == 0 && data[i + 2] == 1 && data[i + 3] == 0xBA && seen++ == number)
                return i;
        }
        throw new InvalidOperationException("pack header not found");
    }

    /// <summary>Serves the data, then throws IOException once the given number of bytes was handed out.</summary>
    private sealed class FailingStream(byte[] data, int failAfter) : Stream
    {
        private int _position;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => _position; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            if (_position >= failAfter) throw new IOException("disk gone");
            var n = Math.Min(Math.Min(buffer.Length, failAfter - _position), data.Length - _position);
            data.AsSpan(_position, n).CopyTo(buffer);
            _position += n;
            return n;
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
