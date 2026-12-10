namespace Bolt.Video.Tests;

public class MoviePlayerTests
{
    private static byte[] Rgba(MpegFrame frame)
    {
        var rgba = new byte[frame.Width * frame.Height * 4];
        FrameConverter.ToRgba(frame, rgba);
        return rgba;
    }

    private static void AssertShows(MoviePlayer player, MpegFrame expected, string because) =>
        Assert.True(Rgba(expected).AsSpan().SequenceEqual(player.Pixels), because);

    private static MoviePlayer OpenClip(string clip, int maxSide = 2048) =>
        MoviePlayer.Open(Clips.Path(clip), maxSide) ?? throw new Xunit.Sdk.XunitException(clip + " did not open");

    [Fact]
    public void Open_reports_size_rate_and_shows_frame_zero()
    {
        var frames = ClipDecoding.Frames("ipb25.mpg");
        using var player = OpenClip("ipb25.mpg");
        Assert.Equal(64, player.Width);
        Assert.Equal(48, player.Height);
        Assert.Equal(25.0, player.FrameRate);
        Assert.Equal(0, player.Frame);
        Assert.False(player.Ended);
        AssertShows(player, frames[0], "frame 0");
    }

    [Fact]
    public void Advance_shows_the_frame_due()
    {
        var frames = ClipDecoding.Frames("ipb25.mpg");
        using var player = OpenClip("ipb25.mpg");
        foreach (var (time, frame) in new[] { (0.039, 0), (0.04, 1), (0.5, 12), (0.96, 24) })
        {
            Assert.True(player.Advance(time));
            Assert.Equal(frame, player.Frame);
            AssertShows(player, frames[frame], $"t={time}");
        }
    }

    [Fact]
    public void Advance_can_skip_frames()
    {
        var frames = ClipDecoding.Frames("ipb25.mpg");
        using var player = OpenClip("ipb25.mpg");
        Assert.True(player.Advance(0.8));
        Assert.Equal(20, player.Frame);
        AssertShows(player, frames[20], "frame 20");
    }

    [Fact]
    public void Thirty_frames_a_second()
    {
        using var player = OpenClip("sound30.mpg");
        Assert.Equal(30.0, player.FrameRate);
        Assert.True(player.Advance(0.5));
        Assert.Equal(15, player.Frame);
    }

    [Fact]
    public void The_movie_ends_after_its_last_frame()
    {
        var frames = ClipDecoding.Frames("ipb25.mpg");
        using var player = OpenClip("ipb25.mpg");
        Assert.True(player.Advance(0.96));
        Assert.False(player.Advance(1.0));
        Assert.True(player.Ended);
        Assert.Equal(24, player.Frame);
        AssertShows(player, frames[24], "last frame stays");
        Assert.False(player.Advance(0.1));
    }

    [Fact]
    public void A_long_stall_after_I_pictures_a_second_apart_jumps_to_an_intra_picture()
    {
        var frames = ClipDecoding.Frames("long.mpg");
        using var player = OpenClip("long.mpg");
        for (var n = 1; n <= 25; n++) Assert.True(player.Advance(n / 25.0));
        Assert.Equal(25, player.Frame);
        Assert.Equal(12, player.LargestIntraDistance);
        Assert.Equal(0, player.Jumps);

        Assert.True(player.Advance(3.5));
        Assert.Equal(1, player.Jumps);
        Assert.Equal(87, player.Frame);
        AssertShows(player, frames[87], "after the jump");
        Assert.True(player.Advance(88 / 25.0));
        Assert.Equal(88, player.Frame);
        AssertShows(player, frames[88], "the next frame");
    }

    [Fact]
    public void A_long_stall_right_after_Open_decodes_through()
    {
        // Only one I picture has been seen: nothing yet says they come at least once a second.
        var frames = ClipDecoding.Frames("long.mpg");
        using var player = OpenClip("long.mpg");
        Assert.Equal(0, player.LargestIntraDistance);
        Assert.True(player.Advance(3.0));
        Assert.Equal(0, player.Jumps);
        Assert.Equal(75, player.Frame);
        AssertShows(player, frames[75], "frame 75");
    }

    [Fact]
    public void A_long_stall_in_a_single_long_group_decodes_through()
    {
        var frames = ClipDecoding.Frames("longgroup.mpg");
        Assert.Equal(100, frames.Count);
        using var player = OpenClip("longgroup.mpg");
        Assert.True(player.Advance(3.0));
        Assert.Equal(0, player.Jumps);
        Assert.Equal(75, player.Frame);
        Assert.False(player.Ended);
        AssertShows(player, frames[75], "frame 75");
        Assert.True(player.Advance(3.96));
        Assert.Equal(99, player.Frame);
        AssertShows(player, frames[99], "the last frame");
    }

    [Fact]
    public void Time_going_backwards_negative_or_NaN_changes_nothing()
    {
        using var player = OpenClip("ipb25.mpg");
        Assert.True(player.Advance(0.5));
        Assert.True(player.Advance(0.1));
        Assert.True(player.Advance(-5));
        Assert.True(player.Advance(double.NaN));
        Assert.Equal(12, player.Frame);
        Assert.False(player.Ended);
    }

    [Fact]
    public void Infinite_time_ends_the_movie()
    {
        using var first = OpenClip("ipb25.mpg");
        Assert.False(first.Advance(double.PositiveInfinity));
        Assert.True(first.Ended);
        using var second = OpenClip("ipb25.mpg");
        Assert.False(second.Advance(1e300));
        Assert.True(second.Ended);
    }

    [Fact]
    public void A_bare_video_stream_plays()
    {
        var frames = ClipDecoding.Frames("bare.m1v");
        using var player = OpenClip("bare.m1v");
        AssertShows(player, frames[0], "frame 0");
        var last = frames.Count - 1;
        Assert.True(player.Advance(last / player.FrameRate));
        Assert.Equal(last, player.Frame);
        AssertShows(player, frames[last], "last frame");
    }

    [Fact]
    public void Dispose_twice_and_use_after_dispose()
    {
        var player = OpenClip("ipb25.mpg");
        Assert.False(player.Pixels.IsEmpty);
        player.Dispose();
        player.Dispose();
        Assert.False(player.Advance(0.5));
        Assert.True(player.Pixels.IsEmpty);
    }

    [Fact]
    public void A_read_error_while_playing_ends_the_movie()
    {
        using var player = MoviePlayer.Open(new FailingStream(Clips.Bytes("long.mpg"), 8000))!;
        Assert.NotNull(player);
        Assert.False(player.Advance(3.9));
        Assert.True(player.Ended);
        Assert.False(player.Pixels.IsEmpty);
    }

    [Fact]
    public void Any_other_failure_of_the_source_while_playing_ends_the_movie()
    {
        using var player = MoviePlayer.Open(new FailingStream(Clips.Bytes("long.mpg"), 8000, new InvalidOperationException("odd")))!;
        Assert.NotNull(player);
        Assert.False(player.Advance(3.9));
        Assert.True(player.Ended);
    }

    /// <summary>Reads like a memory stream until the given position, then every read fails.</summary>
    private sealed class FailingStream(byte[] data, int failAfter, Exception? failure = null) : MemoryStream(data)
    {
        public override int Read(byte[] buffer, int offset, int count)
        {
            if (Position >= failAfter) throw failure ?? new IOException("the disk went away");
            return base.Read(buffer, offset, Math.Min(count, failAfter - (int)Position));
        }

        public override int Read(Span<byte> buffer)
        {
            if (Position >= failAfter) throw failure ?? new IOException("the disk went away");
            return base.Read(buffer[..Math.Min(buffer.Length, failAfter - (int)Position)]);
        }
    }
}
