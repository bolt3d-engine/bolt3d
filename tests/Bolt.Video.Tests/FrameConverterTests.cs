namespace Bolt.Video.Tests;

public class FrameConverterTests
{
    private static MpegFrame Constant(int width, int height, byte y, byte cb, byte cr)
    {
        var frame = new MpegFrame(width, height);
        frame.Y.AsSpan().Fill(y);
        frame.Cb.AsSpan().Fill(cb);
        frame.Cr.AsSpan().Fill(cr);
        return frame;
    }

    // pl_mpeg: y' = ((Y - 16) * 76309) >> 16, r = (cr * 104597) >> 16, g = (cb * 25674 + cr * 53278) >> 16,
    // b = (cb * 132201) >> 16 with cb, cr less 128; R = clamp(y' + r), G = clamp(y' - g), B = clamp(y' + b).
    //   (16, 128, 128):  y' = 0                                              -> (0, 0, 0)
    //   (235, 128, 128): y' = 16711671 >> 16 = 254 (16711680 would be 255)    -> (254, 254, 254)
    //   (128, 128, 128): y' = 8546608 >> 16 = 130                            -> (130, 130, 130)
    //   (81, 90, 240):   y' = 4960085 >> 16 = 75, cb = -38, cr = 112,
    //                    r = 11714864 >> 16 = 178, g = 4991524 >> 16 = 76,
    //                    b = -5023638 >> 16 = -77                            -> (253, 0, 0)
    [Theory]
    [InlineData(16, 128, 128, 0, 0, 0)]
    [InlineData(235, 128, 128, 254, 254, 254)]
    [InlineData(128, 128, 128, 130, 130, 130)]
    [InlineData(81, 90, 240, 253, 0, 0)]
    public void Grey_and_primary_colours_convert_as_pl_mpeg_does(int y, int cb, int cr, int r, int g, int b)
    {
        var frame = Constant(16, 16, (byte)y, (byte)cb, (byte)cr);
        var rgba = new byte[16 * 16 * 4];
        FrameConverter.ToRgba(frame, rgba);
        for (var i = 0; i < rgba.Length; i += 4)
        {
            Assert.Equal(r, rgba[i]);
            Assert.Equal(g, rgba[i + 1]);
            Assert.Equal(b, rgba[i + 2]);
            Assert.Equal(255, rgba[i + 3]);
        }
        if (y == 81) Assert.True(rgba[0] >= 250 && rgba[1] <= 5 && rgba[2] <= 5);
    }

    [Fact]
    public void Only_the_display_area_is_written()
    {
        var frame = Constant(50, 38, 128, 128, 128);
        var rgba = new byte[50 * 38 * 4 + 16];
        rgba.AsSpan().Fill(7);
        FrameConverter.ToRgba(frame, rgba.AsSpan(0, 50 * 38 * 4));
        for (var i = 0; i < 50 * 38 * 4; i += 4)
        {
            Assert.Equal(130, rgba[i]);
            Assert.Equal(255, rgba[i + 3]);
        }
        Assert.All(rgba[(50 * 38 * 4)..], value => Assert.Equal(7, value));
    }

    [Fact]
    public void Odd_sizes_write_every_pixel_with_the_chroma_of_its_2x2_cell()
    {
        var frame = new MpegFrame(17, 17);
        frame.Y.AsSpan().Fill(128);
        frame.Cb.AsSpan().Fill(128);
        frame.Cr.AsSpan().Fill(128);
        frame.Cr[8 * (frame.CodedWidth / 2) + 8] = 240; // the cell of the last row and column
        var rgba = new byte[17 * 17 * 4];
        FrameConverter.ToRgba(frame, rgba);
        var last = (16 * 17 + 16) * 4;
        Assert.Equal(255, rgba[last]);       // 130 + 178, clamped
        Assert.Equal(130, rgba[last - 4]);   // the pixel left of it belongs to another cell
        Assert.Equal(255, rgba[last + 3]);
    }

    [Fact]
    public void A_short_destination_is_refused()
    {
        var frame = Constant(16, 16, 128, 128, 128);
        Assert.ThrowsAny<ArgumentException>(() => FrameConverter.ToRgba(frame, new byte[16 * 16 * 4 - 1]));
    }
}
