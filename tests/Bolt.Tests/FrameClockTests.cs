namespace Bolt.Tests;

public class FrameClockTests
{
    [Fact] public void First_tick_has_zero_delta() { var c = new FrameClock(); c.Tick(100); Assert.Equal(0f, c.DeltaTime); Assert.Equal(0d, c.Time); }
    [Fact] public void Delta_is_the_gap_between_ticks() { var c = new FrameClock(); c.Tick(100); c.Tick(100.016); Assert.Equal(0.016f, c.DeltaTime, 4); Assert.Equal(0.016, c.Time, 4); }
    [Fact] public void A_long_stall_is_clamped() { var c = new FrameClock(); c.Tick(0); c.Tick(5); Assert.Equal(0.25f, c.DeltaTime); }
    [Fact] public void Fps_counts_frames_per_whole_second() {
        var c = new FrameClock(); for (var i = 0; i <= 120; i++) c.Tick(i / 60.0);
        Assert.Equal(60, c.Fps);
    }
}
