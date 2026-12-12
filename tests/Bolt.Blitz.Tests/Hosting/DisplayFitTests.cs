using System.Numerics;

namespace Bolt.Blitz.Tests.Hosting;

/// <summary>Where the display is drawn on a screen of another shape, and the mouse's way back; which modes cover the screen.</summary>
public class DisplayFitTests
{
    [Theory]
    [InlineData(3420, 2214, 640, 480, 234, 0, 2952, 2214)]      // a MacBook's screen, a 4:3 program: black left and right
    [InlineData(3420, 2214, 1920, 1080, 0, 145, 3420, 1924)]    // 16:9: black above and below
    [InlineData(1920, 1080, 1280, 720, 0, 0, 1920, 1080)]       // the same shape: no black
    [InlineData(1366, 768, 1920, 1080, 0, 0, 1365, 768)]        // a program larger than the screen is made smaller
    [InlineData(1080, 1920, 640, 480, 0, 555, 1080, 810)]       // a screen on its side
    public void The_display_is_as_large_as_fits_in_the_middle(int sw, int sh, int dw, int dh, int x, int y, int w, int h) =>
        Assert.Equal(new Rect(x, y, w, h), DisplayFit.Letterboxed(new Rect(0, 0, sw, sh), dw, dh).Area);

    [Fact] public void The_picture_stays_below_a_camera_housing() =>
        Assert.Equal(new Rect(276, 64, 2867, 2150), DisplayFit.Letterboxed(new Rect(0, 64, 3420, 2150), 640, 480).Area);

    [Fact] public void A_window_is_filled_whatever_its_shape() =>
        Assert.Equal(new Rect(0, 0, 601, 449), DisplayFit.Stretched(new Rect(0, 0, 601, 449), 400, 300).Area);

    [Fact] public void The_corners_of_the_picture_are_the_corners_of_the_display()
    {
        var fit = DisplayFit.Letterboxed(new Rect(0, 0, 1920, 1080), 640, 480);   // the picture is 1440 wide, from 240 to 1679
        Assert.Equal((0, 0), fit.ToDisplay(new Vector2(240, 0)));
        Assert.Equal((639, 479), fit.ToDisplay(new Vector2(1679, 1079)));
        Assert.Equal((320, 240), fit.ToDisplay(new Vector2(960, 540)));
        Assert.True(fit.ToDisplay(new Vector2(239, 0)).X < 0);         // over the black: beyond the edge,
        Assert.True(fit.ToDisplay(new Vector2(1680, 0)).X >= 640);     // which the input model cuts to the nearest pixel
    }

    [Theory]
    [InlineData(1920, 1080, 640, 480)]
    [InlineData(3420, 2214, 1280, 720)]
    [InlineData(1366, 768, 800, 600)]
    public void Every_pixel_reads_back_as_itself(int sw, int sh, int dw, int dh)
    {
        foreach (var fit in new[] { DisplayFit.Letterboxed(new Rect(0, 0, sw, sh), dw, dh), DisplayFit.Stretched(new Rect(0, 0, sw, sh), dw, dh) })
        {
            for (var x = 0; x < dw; x++) Assert.Equal((x, 0), fit.ToDisplay(fit.ToWindow(x, 0)));
            for (var y = 0; y < dh; y++) Assert.Equal((0, y), fit.ToDisplay(fit.ToWindow(0, y)));
        }
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(6)] [InlineData(7)]
    public void Only_mode_1_covers_the_screen_unless_the_user_says_otherwise(int mode)
    {
        Assert.Equal(mode == 1, FullscreenChoice.Program.Wants(mode));
        Assert.True(FullscreenChoice.Always.Wants(mode));
        Assert.False(FullscreenChoice.Never.Wants(mode));
    }

    [Fact] public void The_program_decides_by_default() => Assert.Equal(FullscreenChoice.Program, new BlitzRunOptions().Fullscreen);
}
