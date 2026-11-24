namespace Bolt.Blitz.Tests.Graphics;

/// <summary>How an image's frames are laid out in its one texture, and which images are refused before anything is
/// allocated (CreateImage and LoadAnimImage then give 0).</summary>
public sealed class ImageLayoutTests
{
    [Theory]
    [InlineData(32, 32, 1, 16384, 1)]
    [InlineData(32, 32, 4, 16384, 4)]
    [InlineData(32, 32, 1000, 16384, 512)]       // 512 frames a row, two rows
    [InlineData(1, 1, 1 << 20, 16384, 16384)]    // the most frames: 16384 a row, 64 rows
    [InlineData(1, 1, (1 << 20) + 1, 16384, 0)]  // one frame too many
    [InlineData(1, 1, 268435456, 16384, 0)]      // CreateImage(1, 1, 268435456): refused before allocating
    [InlineData(1, 1, int.MaxValue, 16384, 0)]
    [InlineData(16384, 16384, 1, 16384, 1)]
    [InlineData(16385, 1, 1, 16384, 0)]          // wider than a texture
    [InlineData(8192, 8192, 5, 16384, 0)]        // more than 2^28 pixels
    [InlineData(4096, 4096, 16, 16384, 4)]
    [InlineData(100, 100, 200, 1000, 0)]         // 10 a row, 20 rows: taller than the texture
    [InlineData(0, 4, 1, 16384, 0)]
    [InlineData(4, -1, 1, 16384, 0)]
    [InlineData(4, 4, 0, 16384, 1)]              // no frames: allowed (every command but FreeImage refuses the image)
    public void Columns_lay_the_frames_out_or_refuse_the_image(long width, long height, int count, int gpuMax, int columns) =>
        Assert.Equal(columns, BlitzImage.Columns(width, height, count, gpuMax));
}
