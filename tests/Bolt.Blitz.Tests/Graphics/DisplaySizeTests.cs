namespace Bolt.Blitz.Tests.Graphics;

/// <summary>The sizes Graphics accepts: 1 to 16384 a side, and no more than the GPU's largest texture.</summary>
public sealed class DisplaySizeTests
{
    [Theory]
    [InlineData(640, 480, 16384, true)]
    [InlineData(16384, 16384, 16384, true)]
    [InlineData(16384, 1, 32768, true)]
    [InlineData(16385, 1, 32768, false)]
    [InlineData(1, 16385, 32768, false)]
    [InlineData(10000, 10000, 8192, false)]
    [InlineData(8192, 8192, 8192, true)]
    [InlineData(8193, 100, 8192, false)]
    [InlineData(100, 8193, 8192, false)]
    [InlineData(0, 480, 16384, false)]
    [InlineData(640, -1, 16384, false)]
    [InlineData(int.MinValue, int.MaxValue, 16384, false)]
    public void A_display_fits_when_both_sides_are_positive_and_within_the_smaller_limit(int width, int height, int gpuMax,
        bool fits) =>
        Assert.Equal(fits, GraphicsCommands.DisplayFits(width, height, gpuMax));
}
