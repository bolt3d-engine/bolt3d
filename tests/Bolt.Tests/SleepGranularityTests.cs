namespace Bolt.Tests;

public class SleepGranularityTests
{
    [Fact]
    public void A_normal_sleep_becomes_the_estimate() =>
        Assert.Equal(0.0156, Timing.NextSleepGranularity(0.001, 0.0156), 6);

    [Fact]
    public void One_sleep_stretched_by_the_scheduler_is_capped() =>
        Assert.Equal(0.020, Timing.NextSleepGranularity(0.001, 0.250), 6);

    [Fact]
    public void A_shorter_sleep_lowers_the_estimate_only_slowly() =>
        Assert.Equal(0.0156 * 0.99, Timing.NextSleepGranularity(0.0156, 0.001), 6);

    [Fact]
    public void A_late_wake_up_becomes_the_lateness_estimate() =>
        Assert.Equal(0.002, Timing.NextLateness(0.0001, 0.002), 6);

    [Fact]
    public void A_wake_up_late_by_a_background_throttle_is_capped() =>
        Assert.Equal(0.004, Timing.NextLateness(0.002, 0.200), 6);

    [Fact]
    public void An_early_or_punctual_wake_up_lowers_the_estimate_only_slowly() =>
        Assert.Equal(0.002 * 0.98, Timing.NextLateness(0.002, -0.0001), 6);
}
