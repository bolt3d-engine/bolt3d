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
}
