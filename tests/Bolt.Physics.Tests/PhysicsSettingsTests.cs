namespace Bolt.Physics.Tests;

public class PhysicsSettingsTests
{
    [Theory]
    [InlineData(0f, 1f, 2f, 0.01f, 1f, 1, 30f)]      // no gravity
    [InlineData(9.81f, 1f, 2f, 0.01f, 1f, 1, 30f)]
    [InlineData(981f, 100f, 200f, 100f, 100f, 1, 30f)]   // ratio 9.81
    [InlineData(98.1f, 1f, 20f, 1f, 10f, 4, 120f)]       // ratio 98.1
    [InlineData(981f, 1f, 200f, 100f, 100f, 8, 240f)]    // ratio 981
    [InlineData(9.81f, 0f, 2f, 0.01f, 1f, 1, 30f)]       // no dynamic body
    public void Settings_follow_gravity(float g, float size, float recovery, float sleep, float bounce, int substeps, float hz)
    {
        var s = PhysicsSettings.For(g, size);

        Assert.Equal(recovery, s.MaxRecoveryVelocity, 3);
        Assert.Equal(sleep, s.SleepThreshold, 3);
        Assert.Equal(bounce, s.BounceThreshold, 3);
        Assert.Equal(substeps, s.Substeps);
        Assert.Equal(hz, s.ContactHz);
    }
}
