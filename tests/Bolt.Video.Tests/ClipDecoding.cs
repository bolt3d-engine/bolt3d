namespace Bolt.Video.Tests;

/// <summary>A video decoder over a clip, fed with the clip's video payloads through <see cref="MpegDemuxer"/>.</summary>
internal sealed class ClipDecoding : IDisposable
{
    private readonly MpegDemuxer _demuxer;

    /// <summary>A decoder over the named clip.</summary>
    public ClipDecoding(string clip, int maxSide = 2048) : this(Clips.Bytes(clip), maxSide) { }

    /// <summary>A decoder over the given file bytes.</summary>
    public ClipDecoding(byte[] data, int maxSide = 2048)
    {
        _demuxer = new MpegDemuxer(new MemoryStream(data));
        var buffer = new BitBuffer(2 << 20);
        buffer.Load = LoadVideo;
        Decoder = new MpegVideoDecoder(buffer, maxSide);
    }

    public MpegVideoDecoder Decoder { get; }

    public void Dispose() => _demuxer.Dispose();

    /// <summary>Copies of all frames of the clip in display order.</summary>
    public static List<MpegFrame> Frames(string clip)
    {
        using var decoding = new ClipDecoding(clip);
        Assert.True(decoding.Decoder.ReadHeader());
        var frames = new List<MpegFrame>();
        while (decoding.Decoder.Decode() is { } frame)
        {
            frames.Add(Copy(frame));
            Assert.True(frames.Count < 10_000, "the decoder does not end");
        }
        return frames;
    }

    /// <summary>A copy of the frame that later decoding does not change.</summary>
    public static MpegFrame Copy(MpegFrame frame)
    {
        var copy = new MpegFrame(frame.Width, frame.Height);
        frame.Y.CopyTo(copy.Y, 0);
        frame.Cb.CopyTo(copy.Cb, 0);
        frame.Cr.CopyTo(copy.Cr, 0);
        return copy;
    }

    /// <summary>Asserts that two frames have the same size and the same planes, byte for byte.</summary>
    public static void AssertSame(MpegFrame expected, MpegFrame actual, string because)
    {
        Assert.Equal(expected.Width, actual.Width);
        Assert.Equal(expected.Height, actual.Height);
        Assert.True(expected.Y.AsSpan().SequenceEqual(actual.Y), because + ": Y differs");
        Assert.True(expected.Cb.AsSpan().SequenceEqual(actual.Cb), because + ": Cb differs");
        Assert.True(expected.Cr.AsSpan().SequenceEqual(actual.Cr), because + ": Cr differs");
    }

    private bool LoadVideo(BitBuffer buffer)
    {
        while (_demuxer.TryReadPacket(out var stream, out var payload))
        {
            if (stream != MpegDemuxer.VideoStream) continue;
            buffer.Write(payload);
            return true;
        }
        buffer.SignalEnd();
        return false;
    }
}
