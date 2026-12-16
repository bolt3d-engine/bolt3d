using System.Runtime.CompilerServices;
using Bolt.Blitz.Oracle;
using Xunit.Abstractions;
using Bolt.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>Plot, Line, Rect, Oval, Origin, Viewport, ReadPixel, WritePixel and GetColor, pixel for pixel. Each program
/// draws on a 320x240 windowed display, reads regions back with ReadPixel (one character per pixel, see
/// <see cref="Footer"/>) into an array and prints it at the end (so nothing printed can land on the pixels read). The
/// expected outputs in Draw/*.txt were recorded from Blitz3D 1.98 itself (BOLT_RECORD_ORACLE=1 writes them from the
/// oracle, never from Bolt); with BOLT_ORACLE=1 every run is also compared with the oracle live.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class DrawTests(ITestOutputHelper log)
{
    const string Header = """
        Graphics 320,240,0,2
        SetBuffer BackBuffer()
        Global outN
        Dim out$(2000)

        """;

    /// <summary>Prints what was noted, ends, and defines Dump (one character per pixel: . black, # white, r g b y the pure
    /// colours, anything else as (HEX)), Say and Whole (origin 0,0 and the whole buffer as viewport).</summary>
    const string Footer = """

        For i = 0 To outN - 1
            Print out$(i)
        Next
        End

        Function Say(s$)
            out$(outN) = s$
            outN = outN + 1
        End Function

        Function Whole()
            Origin 0,0
            Viewport 0,0,GraphicsWidth(),GraphicsHeight()
        End Function

        Function Dump(x0, y0, w, h)
            For y = y0 To y0 + h - 1
                s$ = ""
                For x = x0 To x0 + w - 1
                    s$ = s$ + Px$(ReadPixel(x, y) And $FFFFFF)
                Next
                Say(s$)
            Next
            Say("")
        End Function

        Function Px$(p)
            Select p
                Case 0 : Return "."
                Case $FFFFFF : Return "#"
                Case $FF0000 : Return "r"
                Case $00FF00 : Return "g"
                Case $0000FF : Return "b"
                Case $FFFF00 : Return "y"
            End Select
            Return "(" + Hex$(p) + ")"
        End Function
        """;

    static void Check(string name, string body, [CallerFilePath] string thisFile = "")
    {
        var source = Header + body + Footer;
        var expectedPath = Path.Combine(RepositoryFolders.SourceFolder(thisFile), "Draw", name + ".txt");
        if (Environment.GetEnvironmentVariable("BOLT_RECORD_ORACLE") == "1")
        {
            Assert.True(Blitz3DOracle.IsAvailable, "BOLT_RECORD_ORACLE=1 needs real Blitz3D (BOLT_BLITZ3D).");
            Directory.CreateDirectory(Path.GetDirectoryName(expectedPath)!);
            File.WriteAllText(expectedPath, Blitz3DOracle.Run(source));
        }
        var expected = File.ReadAllText(expectedPath).ReplaceLineEndings("\n");
        Assert.Equal(expected, GraphicsRun.Output(source));

        // The same program with a pixel read first, so that every small shape goes into the CPU copy instead of the GPU.
        var (_, viaCpu) = GraphicsRun.Run(Header + "cpuWarm = ReadPixel(0,0)\n" + body + Footer);
        Assert.Equal(expected, viaCpu);

        // And with every shape, pixel write and image draw sent to the GPU (no CPU-copy shortcut), so the GPU paths run
        // even where the program reads pixels between its drawing.
        var (_, viaGpu) = GraphicsRun.Run(source, host => host.GpuDrawingOnly = true);
        Assert.Equal(expected, viaGpu);
    }

    // Lines from the centre of 13x13 cells to 16 points on the border (every octant and both diagonals), then the same
    // lines drawn inwards; then 20 short lines with exact ties, reversed, and single points.
    [Fact] public void Lines_in_every_octant_both_ways_and_with_ties() => Check("lines", """
        Color 255,255,255
        Restore Ends
        For i = 0 To 15
            Read ex, ey
            cx = (i Mod 8) * 14 : cy = (i / 8) * 14
            Line cx + 6, cy + 6, cx + ex, cy + ey
            cy = (i / 8 + 2) * 14
            Line cx + ex, cy + ey, cx + 6, cy + 6
        Next
        Dump 0,0,112,56
        Restore Ties
        For i = 0 To 19
            Read x1, y1, x2, y2
            cx = (i Mod 10) * 11 : cy = 60 + (i / 10) * 11
            Line cx + x1, cy + y1, cx + x2, cy + y2
        Next
        Dump 0,60,110,22
        Goto Done
        .Ends
        Data 12,6, 12,9, 12,12, 9,12, 6,12, 3,12, 0,12, 0,9, 0,6, 0,3, 0,0, 3,0, 6,0, 9,0, 12,0, 12,3
        .Ties
        Data 0,0,2,1, 2,1,0,0, 0,0,4,2, 4,2,0,0, 0,0,6,3, 6,3,0,0, 0,0,1,2, 1,2,0,0, 0,0,3,6, 3,6,0,0
        Data 0,9,2,8, 2,8,0,9, 0,9,8,5, 8,5,0,9, 9,0,0,3, 0,3,9,0, 5,5,5,5, 0,0,9,9, 9,0,0,9, 3,3,4,3
        .Done
        """);

    // A 40x30 viewport at (20,20): lines partly outside on each side (some where clipping first moves the start
    // with integer division), through two corners, wholly outside, very long, and points inside and outside.
    [Fact] public void Lines_are_clipped_to_the_viewport_before_stepping() => Check("lineclip", """
        Color 255,255,255
        Viewport 20,20,40,30
        Line 10,25,30,28
        Line 50,22,70,26
        Line 25,10,28,30
        Line 40,40,45,60
        Line 0,0,80,70
        Line 17,35,22,36
        Line 58,45,63,46
        Line 35,17,36,22
        Line 30,47,31,53
        Line 5,5,15,15
        Line 60,20,80,40
        Line 20,49,10,60
        Line -100000,30,100000,31
        Line 30,-100000,31,100000
        Line 59,-5,59,100
        Line 22,22,22,22
        Line 19,30,19,30
        Line 15,15,25,25
        Line 66,55,55,44
        Whole()
        Dump 10,10,60,50
        """);

    // 2-billion coordinates make gxCanvas's clip arithmetic wrap; Bolt wraps the same way.
    [Fact] public void Lines_with_huge_coordinates_wrap_like_Blitz() => Check("linehuge", """
        Color 255,255,255
        Viewport 10,10,30,20
        Line -2000000000,15,2000000000,16
        Line 20,-2000000000,21,2000000000
        Line -2000000000,-2000000000,2000000000,2000000000
        Line 2147483647,12,-2147483647,13
        Whole()
        Dump 5,5,40,30
        """);

    // Every width and height from -1 to 3, solid (left block) and outline (right block); a 5x4 outline; rects cut by a
    // viewport on each side; a viewport partly outside the buffer and one wholly outside it.
    [Fact] public void Rects_of_small_zero_and_negative_sizes() => Check("rects", """
        Color 255,255,255
        For w = -1 To 3
            For h = -1 To 3
                Rect (w + 1) * 7, (h + 1) * 7, w, h, 1
                Rect 40 + (w + 1) * 7, (h + 1) * 7, w, h, 0
            Next
        Next
        Rect 80,0,5,4,0
        Rect 88,0,5,4
        Dump 0,0,95,35
        Viewport 100,40,20,20
        Rect 95,35,10,10,0
        Rect 115,55,10,10,0
        Rect 105,45,10,10,1
        Rect 112,30,4,40,0
        Whole()
        Dump 90,30,40,40
        Viewport -10,-10,30,25
        Color 255,0,0
        Rect 0,0,320,240,1
        Viewport 400,0,10,10
        Color 0,255,0
        Rect 0,0,320,240,1
        Cls
        Whole()
        Dump 0,0,25,20
        """);

    // Ovals 1..12 square, solid then outline; 16x8, 8x16, 13x7, 1x9, 9x1, 2x40 solid then outline.
    [Fact] public void Ovals_of_every_small_size_solid_and_outline() => Check("ovals", """
        Color 255,255,255
        x = 0
        For s = 1 To 12
            Oval x, 0, s, s, 1
            Oval x, 14, s, s, 0
            x = x + s + 2
        Next
        Dump 0,0,102,27
        Restore Sizes
        x = 0
        For i = 0 To 5
            Read w, h
            Oval x, 30, w, h, 1
            Oval x, 72, w, h, 0
            x = x + w + 2
        Next
        Dump 0,30,61,82
        Goto Done
        .Sizes
        Data 16,8, 8,16, 13,7, 1,9, 9,1, 2,40
        .Done
        """);

    // Ovals cut by a viewport on every side, solid and outline (the outline restarts one row outside a cut top or bottom).
    [Fact] public void Ovals_are_clipped_to_the_viewport() => Check("ovalclip", """
        Color 255,255,255
        Viewport 200,100,40,30
        Oval 190,95,20,20,0
        Oval 230,118,20,20,0
        Oval 212,90,15,15,1
        Oval 205,122,25,12,0
        Oval 195,108,10,9,1
        Oval 233,100,14,11,1
        Oval 180,80,80,70,0
        Whole()
        Dump 185,85,70,60
        Viewport 200,100,40,30
        Cls
        Oval 150,60,140,110,1
        Oval 210,110,0,5,1
        Oval 210,110,5,-5,0
        Whole()
        Dump 185,85,70,60
        """);

    // Origin moves Plot, Line, Rect, Oval, ReadPixel, WritePixel and GetColor but not Cls or Viewport; a zero-length Line
    // adds it twice; SetBuffer resets it; the front and back buffers keep their own origin and viewport.
    [Fact] public void Origin_applies_to_drawing_but_not_to_Cls_or_Viewport() => Check("origin", """
        Color 255,0,0
        Origin 10,5
        Plot 0,0
        Line 2,2,8,4
        Rect 0,10,5,3,1
        Oval 10,10,6,6,1
        Rect 20,0,3,3,0
        Line 3,15,3,15
        Whole()
        Dump 0,0,40,30
        Cls
        Origin 10,5
        Viewport 5,5,20,10
        ClsColor 0,0,255
        Cls
        Plot -10,-5
        Plot 0,0
        WritePixel 1,1,$00FF00
        Say(Hex$(ReadPixel(1,1)) + " " + Hex$(ReadPixel(-10,-5)) + " " + Hex$(ReadPixel(-6,-1)))
        GetColor 1,1
        Say(ColorRed() + " " + ColorGreen() + " " + ColorBlue())
        Plot 2,1
        Say(Hex$(ReadPixel(5,5,FrontBuffer())) + " " + Hex$(ReadPixel(12,6,FrontBuffer())))
        SetBuffer BackBuffer()
        Say(Hex$(ReadPixel(0,0)) + " " + Hex$(ReadPixel(12,6)))
        Plot 0,0
        Whole()
        Dump 0,0,30,20
        ClsColor 0,0,0
        Cls
        Origin -5,-5
        Color 255,0,0
        Rect 0,0,8,8,1
        SetBuffer FrontBuffer()
        Color 0,255,0
        Rect 0,0,2,2,1
        Viewport 1,1,30,30
        Plot 0,0
        Plot 5,5
        SetBuffer BackBuffer()
        Whole()
        Dump 0,0,10,10
        """);

    // ReadPixel and WritePixel at the buffer edges and outside it, through a viewport, on both buffers; the value
    // read unmasked (alpha $FF, so negative); Color values above 255 and negative; GetColor then ColorRed/Green/Blue.
    [Fact] public void Pixels_colours_and_GetColor() => Check("pixels", """
        Say(ReadPixel(5,5))
        Say(Hex$(ReadPixel(5,5)))
        WritePixel 5,5,$12345678
        Say(ReadPixel(5,5) + " " + Hex$(ReadPixel(5,5)))
        WritePixel 0,0,$FFFFFF : WritePixel 319,239,$FFFFFF : WritePixel -1,0,$FFFFFF : WritePixel 320,0,$FFFFFF
        WritePixel 0,240,$FFFFFF : WritePixel 100000,-100000,$FFFFFF
        Say(Hex$(ReadPixel(0,0)) + " " + Hex$(ReadPixel(319,239)) + " " + Hex$(ReadPixel(-1,0)) + " " + Hex$(ReadPixel(320,0)))
        Say(Hex$(ReadPixel(0,240)) + " " + Hex$(ReadPixel(-2147483647,2147483647)) + " " + Hex$(ReadPixel(318,239)))
        Color 256,0,0 : Plot 10,5 : Say(Hex$(ReadPixel(10,5)) + " " + ColorRed() + " " + ColorGreen() + " " + ColorBlue())
        Color -1,0,0 : Plot 11,5 : Say(Hex$(ReadPixel(11,5)) + " " + ColorRed() + " " + ColorGreen() + " " + ColorBlue())
        Color 0,0,-5 : Plot 12,5 : Say(Hex$(ReadPixel(12,5)) + " " + ColorRed() + " " + ColorGreen() + " " + ColorBlue())
        Color 0,300,0 : Plot 13,5 : Say(Hex$(ReadPixel(13,5)) + " " + ColorRed() + " " + ColorGreen() + " " + ColorBlue())
        Color 1000,1000,1000 : Plot 14,5 : Say(Hex$(ReadPixel(14,5)))
        Color 10,20,30 : Plot 15,5
        Color 0,0,0
        GetColor 15,5 : Say(ColorRed() + " " + ColorGreen() + " " + ColorBlue())
        Plot 16,5 : Say(Hex$(ReadPixel(16,5)))
        GetColor -1,5 : Say(ColorRed() + " " + ColorGreen() + " " + ColorBlue())
        WritePixel 20,20,$ABCDEF,FrontBuffer()
        Say(Hex$(ReadPixel(20,20,BackBuffer())) + " " + Hex$(ReadPixel(20,20,FrontBuffer())) + " " + Hex$(ReadPixel(20,20)))
        Viewport 30,30,5,5
        WritePixel 29,30,$FFFFFF : WritePixel 30,30,$FF0000 : WritePixel 34,34,$FF0000 : WritePixel 35,34,$FFFFFF
        Say(Hex$(ReadPixel(29,30)) + " " + Hex$(ReadPixel(30,30)) + " " + Hex$(ReadPixel(34,34)) + " " + Hex$(ReadPixel(35,34)))
        Say(Hex$(ReadPixel(29,30,FrontBuffer())) + " " + Hex$(ReadPixel(35,34,FrontBuffer())))
        Viewport 400,400,10,10
        Plot 400,400 : Say(Hex$(ReadPixel(400,400)) + " " + Hex$(ReadPixel(5,5)))
        Whole()
        Dump 28,28,9,9
        """);

    // ----- Bolt only: the CPU copy, errors, extreme arguments, speed -----

    [Fact] public void A_plot_and_read_loop_reads_back_and_uploads_only_a_handful_of_times()
    {
        var (_, output) = GraphicsRun.Run("""
            Graphics 320,240,0,2
            SetBuffer BackBuffer()
            Cls
            Rect 0,0,64,64,1
            For y = 0 To 63
                For x = 0 To 63
                    Plot x,y
                    p = ReadPixel(x,y)
                    WritePixel x,y,(x*4) Shl 16 Or (y*4)
                    q = ReadPixel(x,y)
                    If q <> ((x*4) Shl 16 Or (y*4) Or $FF000000) Then Print "bad " + x + "," + y
                Next
            Next
            Flip
            Print Hex$(ReadPixel(63,63)) + " " + ProbeReadbacks() + " " + ProbeUploads()
            """, null, typeof(DrawProbe));
        var parts = output.Trim().Split(' ');
        Assert.Equal("FFFC00FC", parts[0]);
        Assert.InRange(int.Parse(parts[1]), 1, 3);
        Assert.InRange(int.Parse(parts[2]), 1, 3);
    }

    [Fact] public void Shapes_after_a_read_go_into_the_CPU_copy_and_show_after_Flip()
    {
        var (_, output) = GraphicsRun.Run("""
            Graphics 320,240,0,2
            p = ReadPixel(0,0)
            Color 255,0,0
            Rect 10,10,20,20,1
            Line 0,50,100,60
            Oval 50,50,30,30,0
            Flip
            Print Hex$(ProbeDisplay(15,15)) + " " + Hex$(ReadPixel(15,15)) + " " + ProbeReadbacks() + " " + ProbeUploads()
            Rect 0,0,320,240,1
            Print Hex$(ReadPixel(1,1)) + " " + ProbeReadbacks()
            """, null, typeof(DrawProbe), typeof(DisplayProbe));
        Assert.Equal("00FF0000 FFFF0000 1 1\nFFFF0000 2\n", output);
    }

    [Theory]
    [InlineData("p = ReadPixel(0,0,12345)")]
    [InlineData("WritePixel 0,0,0,12345")]
    [InlineData("p = ReadPixel(0,0,-1)")]
    public void Bad_buffer_handles_raise_the_Blitz_error(string source) =>
        Assert.Equal("Buffer does not exist", GraphicsRun.Fails(source).BlitzMessage);

    [Fact] public void Extreme_arguments_never_throw()
    {
        var (_, output) = GraphicsRun.Run("""
            Graphics 320,240,0,2
            Dim v(6)
            v(0) = $80000000 : v(1) = $7FFFFFFF : v(2) = -1 : v(3) = 0 : v(4) = 1 : v(5) = 100000 : v(6) = -100000
            For a = 0 To 6 : For b = 0 To 6 : For c = 0 To 6
                Origin v(a), v(b)
                Plot v(c), v(a)
                Line v(a), v(b), v(c), v(6 - a)
                Rect v(a), v(b), v(c), v(6 - b), 1
                Rect v(a), v(b), v(c), v(6 - b), 0
                Oval v(a), v(b), v(c), v(6 - c), 1
                Oval v(c), v(b), v(a), v(c), 0
                WritePixel v(a), v(c), v(b)
                p = ReadPixel(v(b), v(c))
                GetColor v(c), v(a)
                Viewport v(a), v(b), v(c), v(6 - a)
                Cls
            Next : Next : Next
            Print "ok"
            """);
        Assert.Equal("ok\n", output);
    }

    /// <summary>Not a gate: the numbers go into the task report.</summary>
    [Fact] public void Speed_of_lines_and_ovals()
    {
        var (_, output) = GraphicsRun.Run("""
            Graphics 640,480,0,2
            SetBuffer BackBuffer()
            SeedRnd 1
            q0 = ProbeQuads()
            t = MilliSecs()
            For i = 1 To 10000
                Color Rnd(255),Rnd(255),Rnd(255)
                Line Rnd(640),Rnd(480),Rnd(640),Rnd(480)
            Next
            p = ReadPixel(0,0)
            Print "lines " + (MilliSecs() - t) + " ms, quads " + (ProbeQuads() - q0)
            Cls
            q0 = ProbeQuads()
            t = MilliSecs()
            For i = 1 To 2000
                Color Rnd(255),Rnd(255),Rnd(255)
                Oval Rnd(600),Rnd(440),40,40,1
            Next
            p = ReadPixel(0,0)
            Print "ovals " + (MilliSecs() - t) + " ms, quads " + (ProbeQuads() - q0)
            """, null, typeof(DrawProbe));
        log.WriteLine(output);
        Assert.Contains("lines", output);
    }
}

/// <summary>Counters of the display surface's CPU copy and of the GPU quads drawn, for tests.</summary>
public static class DrawProbe
{
    [BlitzCommand] public static int ProbeReadbacks(BlitzRuntime runtime) => runtime.Graphics.Display.Surface.Readbacks;
    [BlitzCommand] public static int ProbeUploads(BlitzRuntime runtime) => runtime.Graphics.Display.Surface.Uploads;
    [BlitzCommand] public static int ProbeQuads(BlitzRuntime runtime) => (int)runtime.Graphics.QuadsDrawn;
}
