using System.Runtime.CompilerServices;
using Bolt.Blitz.Oracle;
using Xunit.Abstractions;
using Bolt.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>Images: loading (assets/ made by assets/make-assets.ps1), creating, masks, handles, drawing, tiles, grabbing,
/// drawing into images and the overlap tests, pixel for pixel. Each program draws on a 320x240 windowed display, notes
/// pixel rows read with ReadPixel (one character per pixel, see <see cref="Footer"/>) and prints them at the end. The
/// expected outputs in Image/*.txt were recorded from Blitz3D 1.98 itself (BOLT_RECORD_ORACLE=1 writes them from the
/// oracle, never from Bolt); with BOLT_ORACLE=1 every run is also compared with the oracle live. Programs find the asset
/// files through Asset$, an absolute path both Blitz3D and Bolt accept; only pixels and numbers are printed, never paths.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class ImageTests(ITestOutputHelper log)
{
    static string AssetDir([CallerFilePath] string thisFile = "") =>
        Path.Combine(RepositoryFolders.SourceFolder(thisFile), "assets") + Path.DirectorySeparatorChar;

    static string Header => $"""
        Graphics 320,240,0,2
        SetBuffer BackBuffer()
        Global outN
        Dim out$(2000)
        Global Asset$ = "{AssetDir()}"

        """;

    /// <summary>Prints what was noted and ends; defines Say, Dump (rows of the current buffer), DumpB (rows of a given
    /// buffer) and Px$ (. black, # white, r g b y m c o the pure colours and $804020, anything else as (HEX)).</summary>
    const string Footer = """

        For i = 0 To outN - 1
            Print out$(i)
        Next
        End

        Function Say(s$)
            out$(outN) = s$
            outN = outN + 1
        End Function

        Function Dump(x0, y0, w, h)
            For y = y0 To y0 + h - 1
                s$ = ""
                For x = x0 To x0 + w - 1
                    s$ = s$ + Px$(ReadPixel(x, y))
                Next
                Say(s$)
            Next
            Say("")
        End Function

        Function DumpB(buffer, x0, y0, w, h)
            For y = y0 To y0 + h - 1
                s$ = ""
                For x = x0 To x0 + w - 1
                    s$ = s$ + Px$(ReadPixel(x, y, buffer))
                Next
                Say(s$)
            Next
            Say("")
        End Function

        Function Px$(p)
            p = p And $FFFFFF
            Select p
                Case 0 : Return "."
                Case $FFFFFF : Return "#"
                Case $FF0000 : Return "r"
                Case $00FF00 : Return "g"
                Case $0000FF : Return "b"
                Case $FFFF00 : Return "y"
                Case $FF00FF : Return "m"
                Case $00FFFF : Return "c"
                Case $804020 : Return "o"
            End Select
            Return "(" + Hex$(p) + ")"
        End Function
        """;

    /// <summary>Four 20x20 background squares in a row: black, white, red, magenta (so a masked image shows over each).</summary>
    const string Backgrounds = """
        Function Backgrounds(y)
            Color 0,0,0 : Rect 0,y,20,20
            Color 255,255,255 : Rect 20,y,20,20
            Color 255,0,0 : Rect 40,y,20,20
            Color 255,0,255 : Rect 60,y,20,20
        End Function
        """;

    static void Check(string name, string body, [CallerFilePath] string thisFile = "")
    {
        var source = Header + body + Footer + "\n" + Backgrounds;
        var expectedPath = Path.Combine(RepositoryFolders.SourceFolder(thisFile), "Image", name + ".txt");
        if (Environment.GetEnvironmentVariable("BOLT_RECORD_ORACLE") == "1")
        {
            Assert.True(Blitz3DOracle.IsAvailable, "BOLT_RECORD_ORACLE=1 needs real Blitz3D (BOLT_BLITZ3D).");
            Directory.CreateDirectory(Path.GetDirectoryName(expectedPath)!);
            File.WriteAllText(expectedPath, Blitz3DOracle.Run(source, drawText: true));
        }
        var expected = File.ReadAllText(expectedPath).ReplaceLineEndings("\n");
        Assert.Equal(expected, GraphicsRun.Output(source));

        // The same program with a pixel read first, so that shapes on the display go into its CPU copy and image quads
        // go to the GPU in between: the order of drawing must still be kept.
        var (_, viaCpu) = GraphicsRun.Run(Header + "cpuWarm = ReadPixel(0,0)\n" + body + Footer + "\n" + Backgrounds);
        Assert.Equal(expected, viaCpu);

        // And with every shape, pixel write and image draw sent to the GPU (no CPU-copy shortcut), so the GPU paths run
        // even where the program reads pixels between its drawing.
        var (_, viaGpu) = GraphicsRun.Run(source, host => host.GpuDrawingOnly = true);
        Assert.Equal(expected, viaGpu);
    }

    // ----- loading -----

    [Fact] public void Files_load_with_alpha_discarded_and_unreadable_ones_give_0() => Check("files", """
        Restore Files
        For n = 0 To 8
            Read f$
            i = LoadImage(Asset$ + f$)
            If i Then Say(f$ + " " + ImageWidth(i) + "x" + ImageHeight(i) + " " + ImageXHandle(i) + "," + ImageYHandle(i)) Else Say(f$ + " 0")
        Next
        Say("missing.bmp " + LoadImage("missing.bmp"))
        Say("empty name " + LoadImage(""))
        Say("anim of missing " + LoadAnimImage("missing.bmp", 6, 5, 0, 1))
        Say("anim of corrupt " + LoadAnimImage(Asset$ + "corrupt.bmp", 6, 5, 0, 1))
        Say("anim of missing, zero cells " + LoadAnimImage("missing.bmp", 0, 0, 0, 1))
        i = LoadImage(Asset$ + "pattern.bmp")
        DrawBlock i, 0, 0
        Dump 0, 0, 7, 5
        i = LoadImage(Asset$ + "alpha.png")
        Cls
        DrawBlock i, 0, 0
        DrawImage i, 10, 0
        Dump 0, 0, 14, 2
        Goto Done
        .Files
        Data "pattern.bmp", "strip.bmp", "sheet.bmp", "alpha.png", "photo.jpg", "corrupt.bmp", "empty.png", "huge.bmp", "missing.bmp"
        .Done
        """);

    [Fact] public void LoadAnimImage_cuts_frames_row_major() => Check("anim", """
        strip = LoadAnimImage(Asset$ + "strip.bmp", 6, 5, 0, 4)
        Say(ImageWidth(strip) + "x" + ImageHeight(strip))
        For f = 0 To 3
            DrawBlock strip, f * 7, 0, f
        Next
        DrawBlock strip, 30, 0, 2
        DrawImage strip, 37, 0, 2
        Dump 0, 0, 43, 5
        sheet = LoadAnimImage(Asset$ + "sheet.bmp", 6, 5, 0, 6)
        For f = 0 To 5
            DrawBlock sheet, f * 7, 10, f
        Next
        part = LoadAnimImage(Asset$ + "sheet.bmp", 6, 5, 2, 3)
        For f = 0 To 2
            DrawBlock part, f * 7, 16, f
        Next
        Dump 0, 10, 41, 11
        """);

    // ----- masks -----

    [Fact] public void Masks_hide_their_colour_over_every_background() => Check("mask", """
        i = LoadImage(Asset$ + "pattern.bmp")
        Backgrounds(0)
        For k = 0 To 3
            DrawImage i, k * 20 + 2, 2
            DrawBlock i, k * 20 + 10, 10
        Next
        Dump 0, 0, 80, 20
        Backgrounds(30)
        MaskImage i, 255, 0, 255
        For k = 0 To 3
            DrawImage i, k * 20 + 2, 32
        Next
        Dump 0, 30, 80, 10
        Restore Masks
        For n = 0 To 5
            Read r, g, b
            Backgrounds(50)
            MaskImage i, r, g, b
            For k = 0 To 3
                DrawImage i, k * 20 + 2, 52
            Next
            Say(r + "," + g + "," + b)
            Dump 0, 52, 80, 5
        Next
        Goto Done
        .Masks
        Data 256,0,0, -1,0,0, 0,0,-1, 0,300,0, 255,255,0, 0,0,0
        .Done
        """);

    // ----- handles -----

    [Fact] public void Handles_move_drawing_and_mid_handles_round_down() => Check("handles", """
        i = LoadImage(Asset$ + "pattern.bmp")
        Say("load " + ImageXHandle(i) + "," + ImageYHandle(i))
        MidHandle i
        Say("mid " + ImageXHandle(i) + "," + ImageYHandle(i))
        DrawBlock i, 10, 10
        HandleImage i, -2, 1
        Say("set " + ImageXHandle(i) + "," + ImageYHandle(i))
        DrawBlock i, 20, 10
        Origin 5, 3
        DrawBlock i, 30, 10
        Origin 0, 0
        Dump 0, 0, 45, 20
        c = CreateImage(5, 3) : MidHandle c
        Say("create 5x3 mid " + ImageXHandle(c) + "," + ImageYHandle(c))
        c = CreateImage(1, 1) : MidHandle c
        Say("create 1x1 mid " + ImageXHandle(c) + "," + ImageYHandle(c))
        AutoMidHandle True
        a = LoadImage(Asset$ + "pattern.bmp")
        Say("auto load " + ImageXHandle(a) + "," + ImageYHandle(a))
        b = CreateImage(9, 4)
        Say("auto create " + ImageXHandle(b) + "," + ImageYHandle(b))
        s = LoadAnimImage(Asset$ + "strip.bmp", 6, 5, 0, 4)
        Say("auto anim " + ImageXHandle(s) + "," + ImageYHandle(s))
        HandleImage i, 4, 4
        k = CopyImage(i)
        Say("copy keeps " + ImageXHandle(k) + "," + ImageYHandle(k))
        AutoMidHandle False
        d = LoadImage(Asset$ + "pattern.bmp")
        Say("auto off " + ImageXHandle(d) + "," + ImageYHandle(d))
        Cls
        DrawBlock a, 10, 10
        DrawBlock s, 20, 10, 1
        Dump 0, 0, 30, 20
        """);

    // ----- sub-rectangles -----

    [Fact] public void Rect_forms_draw_part_of_a_frame_at_the_handle_position() => Check("rect", """
        i = LoadImage(Asset$ + "pattern.bmp")
        Color 0,0,255 : Rect 0,0,80,40
        DrawBlockRect i, 1, 1, 0, 0, 7, 5
        DrawBlockRect i, 10, 1, 2, 1, 3, 3
        DrawImageRect i, 16, 1, 1, 1, 4, 3
        DrawBlockRect i, 22, 1, -2, -1, 5, 4
        DrawBlockRect i, 30, 1, 5, 3, 6, 6
        DrawBlockRect i, 38, 1, 7, 0, 3, 3
        DrawBlockRect i, 38, 1, 0, 0, 0, 3
        HandleImage i, 2, 1
        DrawBlockRect i, 46, 2, 2, 1, 3, 3
        Viewport 52, 2, 4, 3
        DrawBlockRect i, 50, 1, 0, 0, 7, 5
        Viewport 0, 0, 320, 240
        Origin 3, 20
        DrawImageRect i, 0, 0, 1, 0, 5, 4
        Origin 0, 0
        Dump 0, 0, 60, 26
        """);

    // ----- tiles -----

    [Fact] public void Tiles_cover_the_viewport_with_offsets_origin_and_handle() => Check("tile", """
        i = LoadImage(Asset$ + "pattern.bmp")
        Restore Offsets
        For n = 0 To 4
            Read ox, oy
            Viewport n * 20, 0, 17, 12
            TileBlock i, ox, oy
        Next
        Viewport 0, 0, 320, 240
        Dump 0, 0, 100, 12
        Color 0,0,255 : Rect 0, 20, 60, 12
        Viewport 2, 21, 15, 9
        TileImage i, 0, 0
        Viewport 22, 21, 15, 9
        Origin 3, 1
        TileImage i, 5, -3
        Origin 0, 0
        HandleImage i, 2, 3
        Viewport 42, 21, 15, 9
        TileBlock i, 0, 0
        Viewport 0, 0, 320, 240
        Dump 0, 20, 60, 12
        Goto Done
        .Offsets
        Data 0,0, 5,0, -3,-3, 20,11, -100,-7
        .Done
        """);

    // ----- drawing into images (Review Focus 3) -----

    [DefaultFontPixelsFact] public void Drawing_into_an_image_shows_masked_and_leaves_the_display_state_alone() => Check("drawinto", """
        img = CreateImage(8, 6)
        SetBuffer FrontBuffer()
        Origin 3, 2
        Viewport 4, 4, 100, 80
        SetBuffer ImageBuffer(img)
        Origin 1, 0
        Color 255,0,0 : Rect 0, 0, 4, 3
        Color 0,255,0 : Plot 5, 4
        Color 0,0,0 : Plot 2, 1
        Color 255,0,255 : Rect 6, 0, 10, 10
        SetBuffer BackBuffer()
        Color 255,255,0 : Rect 0, 0, 20, 20
        Color 0,0,255 : Rect 20, 0, 20, 20
        DrawImage img, 2, 2
        DrawBlock img, 16, 10
        Dump 0, 0, 30, 18
        DumpB(ImageBuffer(img), -1, 0, 8, 6)
        Say("front origin and viewport kept: " + Px$(ReadPixel(2, 3, FrontBuffer())) + Px$(ReadPixel(5, 5)) + Px$(ReadPixel(-3, -2, FrontBuffer())))

        big = CreateImage(40, 20)
        SetBuffer ImageBuffer(big)
        Color 255,255,255 : Text 1, 2, "Hi"
        DrawImage img, 20, 4
        Color 0,255,255 : Rect 30, 12, 300, 300
        Color 0,0,0 : Rect 31, 13, 2, 2
        SetBuffer BackBuffer()
        Color 255,0,0 : Rect 0, 30, 60, 30
        DrawImage big, 5, 35
        Dump 0, 30, 50, 26
        DrawImage big, 5, 35
        SetBuffer ImageBuffer(big)
        Cls
        Color 0,0,255 : Rect 0, 0, 5, 5
        SetBuffer BackBuffer()
        DrawImage big, 50, 35
        Dump 48, 33, 10, 8
        """);

    [DefaultFontPixelsFact] public void Print_with_an_image_buffer_current_lands_on_the_display() => Check("printimage", """
        img = CreateImage(30, 20)
        Locate 100, 100
        SetBuffer ImageBuffer(img)
        Color 255,255,255
        Print "Hi"
        SetBuffer BackBuffer()
        Dump 0, 0, 16, 13
        DumpB(ImageBuffer(img), 0, 0, 16, 13)
        """);

    // ----- frames as buffers -----

    [Fact] public void A_frame_of_a_sheet_drawn_into_then_every_frame_drawn() => Check("framebuffer", """
        strip = LoadAnimImage(Asset$ + "strip.bmp", 6, 5, 0, 4)
        SetBuffer ImageBuffer(strip, 1)
        Color 0,0,0 : Rect 1, 1, 3, 2
        Color 0,255,255 : Plot 0, 4
        SetBuffer BackBuffer()
        Color 255,0,255 : Rect 0, 0, 40, 8
        For f = 0 To 2
            DrawImage strip, f * 7, 1, f
        Next
        Dump 0, 0, 22, 7
        Say(Px$(ReadPixel(0, 4, ImageBuffer(strip, 1))) + Px$(ReadPixel(0, 4, ImageBuffer(strip, 0))) + Px$(ReadPixel(-1, 0, ImageBuffer(strip, 1))))
        MaskImage strip, 0, 255, 0
        Say(Px$(ReadPixel(-1, 0, ImageBuffer(strip, 1))))
        """);

    // ----- grabbing -----

    [Fact] public void GrabImage_copies_from_the_current_buffer_at_the_handle_point() => Check("grab", """
        src = LoadImage(Asset$ + "pattern.bmp")
        DrawBlock src, 10, 10
        g = CreateImage(7, 5)
        GrabImage g, 10, 10
        DrawBlock g, 30, 10
        h = CreateImage(5, 4)
        HandleImage h, 1, 2
        GrabImage h, 12, 12
        Say(ImageXHandle(h) + "," + ImageYHandle(h))
        DrawBlock h, 41, 12
        Origin 2, 1
        e = CreateImage(4, 3)
        GrabImage e, 8, 9
        Origin 0, 0
        DrawBlock e, 50, 10
        edge = CreateImage(6, 6)
        Color 0,0,255 : Rect 0, 0, 6, 6
        SetBuffer ImageBuffer(edge) : Color 0,255,0 : Rect 0, 0, 6, 6 : SetBuffer BackBuffer()
        GrabImage edge, -3, -2
        DrawBlock edge, 60, 10
        k = CreateImage(4, 4)
        SetBuffer ImageBuffer(src)
        GrabImage k, 2, 1
        SetBuffer BackBuffer()
        DrawBlock k, 70, 10
        Dump 0, 8, 76, 9
        DrawImage g, 30, 20
        Dump 28, 18, 10, 8
        """);

    // ----- copies and freeing -----

    [Fact] public void Copies_are_independent_and_freeing_is_forgiving() => Check("copy", """
        i = LoadImage(Asset$ + "pattern.bmp")
        MaskImage i, 255, 0, 255
        HandleImage i, 1, 1
        c = CopyImage(i)
        SetBuffer ImageBuffer(c)
        Color 0,0,255 : Rect 0, 0, 3, 3
        SetBuffer BackBuffer()
        Color 255,255,0 : Rect 0, 0, 40, 10
        DrawImage i, 2, 2
        DrawImage c, 12, 2
        Dump 0, 0, 22, 8
        FreeImage c
        FreeImage c
        FreeImage 0
        FreeImage 123456
        Say("freed twice")
        t = CreateImage(4, 4)
        SetBuffer ImageBuffer(t)
        FreeImage t
        Say("current after freeing it is the front buffer: " + (GraphicsBuffer() = FrontBuffer()))
        Say("create 0,0 " + (CreateImage(0, 0) <> 0) + " 0,5 " + (CreateImage(0, 5) <> 0) + " -3,4 " + (CreateImage(-3, 4) <> 0))
        m = CreateImage(3, 3, 200)
        Say("200 frames " + ImageWidth(m) + "x" + ImageHeight(m))
        DrawBlock m, 0, 0, 199
        """);

    // ----- overlap tests -----

    [Fact] public void Overlap_tests_use_handles_and_half_open_boxes() => Check("overlap", """
        a = CreateImage(10, 8)
        b = CreateImage(5, 5)
        s$ = ""
        Restore Pairs
        For n = 0 To 7
            Read x1, y1, x2, y2
            s$ = s$ + ImagesOverlap(a, x1, y1, b, x2, y2)
        Next
        Say("images " + s$)
        HandleImage a, 3, 2
        HandleImage b, -1, 4
        s$ = ""
        Restore Pairs
        For n = 0 To 7
            Read x1, y1, x2, y2
            s$ = s$ + ImagesOverlap(a, x1, y1, b, x2, y2)
        Next
        Say("handles " + s$)
        s$ = ""
        Restore Rects
        For n = 0 To 7
            Read x, y, rx, ry, rw, rh
            s$ = s$ + ImageRectOverlap(a, x, y, rx, ry, rw, rh)
        Next
        Say("image rect " + s$)
        s$ = ""
        Restore Rects
        For n = 0 To 7
            Read x, y, rx, ry, rw, rh
            s$ = s$ + RectsOverlap(x, y, 10, 8, rx, ry, rw, rh)
        Next
        Say("rects " + s$)
        Say("empty " + RectsOverlap(0, 0, 0, 0, 0, 0, 5, 5) + RectsOverlap(2, 2, 0, 0, 0, 0, 5, 5) + RectsOverlap(0, 0, -5, 5, -3, 0, 5, 5))
        Goto Done
        .Pairs
        Data 0,0, 10,0,  0,0, 9,0,  0,0, 0,8,  0,0, 0,7,  0,0, -5,0,  0,0, -4,3,  0,0, 20,20,  0,0, 4,4
        .Rects
        Data 0,0, 10,0,5,5,  0,0, 9,7,5,5,  0,0, -5,-5,5,5,  0,0, -4,-4,5,5,  0,0, 3,3,1,1,  0,0, 0,8,10,1,  5,5, 0,0,6,6,  0,0, 2,2,0,3
        .Done
        """);

    // A frame changed between two draws in one display frame: the first draw keeps the old pixels, the second shows the new.
    [Fact] public void A_draw_before_a_change_to_the_image_keeps_the_old_contents() => Check("oldnew", """
        i = CreateImage(6, 4)
        SetBuffer ImageBuffer(i) : Color 255, 0, 0 : Rect 0, 0, 6, 4 : SetBuffer BackBuffer()
        Color 0, 0, 255 : Rect 0, 0, 80, 10
        DrawImage i, 0, 0
        WritePixel 1, 1, $00FF00, ImageBuffer(i)
        SetBuffer ImageBuffer(i) : Color 255, 255, 255 : Rect 3, 0, 2, 4 : Color 0, 0, 0 : Plot 0, 3 : SetBuffer BackBuffer()
        DrawImage i, 40, 0
        Dump(0, 0, 8, 5)
        Dump(40, 0, 8, 5)
        """);

    // ----- Bolt only: errors, freeing, batching, the storage model -----

    static (WindowHost Host, string Output) RunBolt(string body) =>
        GraphicsRun.Run(Header + body, null, typeof(ImageProbe));

    [Theory]
    [InlineData("Print ImageWidth(0)", "Image does not exist")]
    [InlineData("Print ImageHeight(12345)", "Image does not exist")]
    [InlineData("i = CreateImage(4,4) : FreeImage i : DrawImage i,0,0", "Image does not exist")]
    [InlineData("i = CreateImage(4,4) : FreeImage i : Print ImageXHandle(i)", "Image does not exist")]
    [InlineData("f = LoadFont(\"Arial\", 12) : DrawImage f,0,0", "Image does not exist")]
    [InlineData("i = CreateImage(4,4) : DrawImage i,0,0,1", "Image frame out of range")]
    [InlineData("i = CreateImage(4,4) : DrawBlock i,0,0,-1", "Image frame out of range")]
    [InlineData("i = CreateImage(4,4,3) : b = ImageBuffer(i,3)", "Image frame out of range")]
    [InlineData("i = CreateImage(4,4,3) : GrabImage i,0,0,7", "Image frame out of range")]
    [InlineData("i = CreateImage(4,4,3) : TileImage i,0,0,3", "Image frame out of range")]
    [InlineData("i = CreateImage(4,4,3) : DrawImageRect i,0,0,0,0,2,2,3", "Image frame out of range")]
    [InlineData("i = CreateImage(4,4,0) : Print ImageWidth(i)", "Image frame out of range")]
    [InlineData("i = CreateImage(4,4,-2) : MidHandle i", "Image frame out of range")]
    [InlineData("i = LoadAnimImage(Asset$ + \"strip.bmp\", 6, 5, 0, 0)", "Illegal frame count")]
    [InlineData("i = LoadAnimImage(\"missing.bmp\", 6, 5, 0, -1)", "Illegal frame count")]
    [InlineData("i = LoadAnimImage(Asset$ + \"strip.bmp\", 6, 5, -1, 1)", "Illegal first frame")]
    [InlineData("i = LoadAnimImage(Asset$ + \"strip.bmp\", 0, 5, 0, 1)", "Integer divide by zero")]
    [InlineData("i = LoadAnimImage(Asset$ + \"strip.bmp\", 6, 0, 0, 1)", "Integer divide by zero")]
    [InlineData("i = LoadAnimImage(Asset$ + \"strip.bmp\", 6, 5, 1, 4)", "Not enough frames in bitmap")]
    [InlineData("i = LoadAnimImage(Asset$ + \"strip.bmp\", 30, 5, 0, 1)", "Not enough frames in bitmap")]
    [InlineData("i = LoadAnimImage(Asset$ + \"strip.bmp\", -6, 5, 0, 1)", "Not enough frames in bitmap")]
    [InlineData("i = LoadAnimImage(Asset$ + \"strip.bmp\", 6, 5, 2147483647, 1)", "Not enough frames in bitmap")]
    [InlineData("i = CreateImage(4,4) : b = ImageBuffer(i) : FreeImage i : SetBuffer b", "Buffer does not exist")]
    public void Bad_images_and_frames_raise_the_Blitz_error(string body, string message) =>
        Assert.Equal(message, GraphicsRun.Fails(Header + body).BlitzMessage);

    // Millions of tiny frames are refused before anything is allocated: 0, as Blitz3D gives for an image it cannot make.
    [Fact]
    public void Too_many_frames_give_0_without_allocating_them() =>
        Assert.Equal("0 0 1 0 1\n", RunBolt("""
            big = CreateImage(2048, 1024)
            r = SaveImage(big, "bolt-many-cells.bmp")
            a = CreateImage(1, 1, 268435456)
            b = CreateImage(1, 1, 1048577)
            c = CreateImage(1, 1, 4096)
            d = LoadAnimImage("bolt-many-cells.bmp", 1, 1, 0, 2097152)
            e = LoadAnimImage("bolt-many-cells.bmp", 1, 1, 0, 4096)
            DeleteFile "bolt-many-cells.bmp"
            Print a + " " + b + " " + (c <> 0) + " " + d + " " + (e <> 0)
            """).Output);

    [Fact]
    public void Negative_cells_both_ways_pass_the_frame_check_and_give_0() =>
        Assert.Equal("0\n", RunBolt("Print LoadAnimImage(Asset$ + \"strip.bmp\", -6, -5, 0, 4)").Output);

    // Review Focus 4: a second Graphics frees every image: their textures and render targets are disposed, the image count
    // goes back, and the old handles raise the Blitz errors.
    [Fact]
    public void Graphics_frees_every_image_and_old_handles_raise_the_Blitz_error()
    {
        var (_, output) = RunBolt("""
            live = ProbeLiveImages()
            i = LoadImage(Asset$ + "pattern.bmp")
            s = LoadAnimImage(Asset$ + "strip.bmp", 6, 5, 0, 4)
            c = CreateImage(30, 20)
            SetBuffer ImageBuffer(c)
            Text 0, 0, "x"
            SetBuffer BackBuffer()
            DrawImage i, 0, 0 : DrawImage c, 0, 0 : DrawImage s, 0, 0, 2
            Print ProbeTrack(i) + ProbeTrack(s) + ProbeTrack(c)
            Print ProbeLiveImages() - live
            Graphics 400, 300, 0, 2
            Print ProbeLiveImages() - live
            Print ProbeTrackedAlive()
            """);
        Assert.Equal("4\n3\n0\n0\n", output);   // textures of i, s, c and c's render target
        foreach (var use in new[] { "Print ImageWidth(i)", "DrawImage s, 0, 0", "SetBuffer b", "MaskImage i, 1, 2, 3" })
        {
            var e = GraphicsRun.Fails(Header + """
                i = LoadImage(Asset$ + "pattern.bmp")
                s = LoadAnimImage(Asset$ + "strip.bmp", 6, 5, 0, 4)
                b = ImageBuffer(s, 1)
                Graphics 400, 300, 0, 2

                """ + use);
            Assert.Equal(use.StartsWith("SetBuffer") ? "Buffer does not exist" : "Image does not exist", e.BlitzMessage);
        }
        var end = GraphicsRun.Fails(Header + "i = LoadImage(Asset$ + \"pattern.bmp\")\nEndGraphics\nDrawImage i, 0, 0");
        Assert.Equal("Image does not exist", end.BlitzMessage);
    }

    [Fact]
    public void Drawing_a_plain_loaded_image_never_makes_a_render_target()
    {
        var (_, output) = RunBolt("""
            i = LoadImage(Asset$ + "pattern.bmp")
            s = LoadAnimImage(Asset$ + "sheet.bmp", 6, 5, 0, 6)
            DrawImage i, 0, 0 : DrawBlock i, 10, 0 : TileImage i : TileBlock s, 3, 3, 4
            DrawImageRect i, 0, 0, 1, 1, 2, 2 : MaskImage i, 255, 0, 255 : DrawImage i, 5, 5
            c = CopyImage(i) : DrawImage c, 0, 0
            p = ReadPixel(1, 1, ImageBuffer(i))
            WritePixel 1, 1, $FF0000, ImageBuffer(i)
            Cls
            DrawImage i, 20, 20
            Print ProbeTargets(i) + ProbeTargets(s) + ProbeTargets(c)
            Print Hex$(ReadPixel(21, 21) And $FFFFFF)
            """);
        Assert.Equal("0\n00FF0000\n", output);
    }

    [Fact]
    public void Drawing_into_an_image_on_the_GPU_reads_it_back_once_and_bakes_once()
    {
        var (_, output) = RunBolt("""
            c = CreateImage(40, 20)
            DrawImage c, 0, 0
            Print ProbeImageStats(c)
            SetBuffer ImageBuffer(c)
            Color 255, 255, 255 : Text 0, 0, "Hi"
            SetBuffer BackBuffer()
            For k = 1 To 5 : DrawImage c, k, 0 : Next
            Print ProbeImageStats(c)
            WritePixel 39, 19, $00FF00, ImageBuffer(c)
            For k = 1 To 5 : DrawImage c, k, 0 : Next
            Print ProbeImageStats(c)
            MaskImage c, 0, 255, 0
            DrawImage c, 0, 0 : DrawBlock c, 0, 0
            Print ProbeImageStats(c)
            """);
        // readbacks of the frame, bakes, has a render target
        Assert.Equal("0 1 0\n1 2 1\n1 3 1\n1 4 1\n", output);
    }

    // CopyImage straight after GPU drawing into the image (Text and a big Rect go to the GPU) copies the new pixels: the
    // readback of the frame includes the quads still pending in the open frame.
    [Fact]
    public void CopyImage_right_after_GPU_drawing_into_the_image_copies_the_new_pixels()
    {
        var (_, output) = RunBolt("""
            c = CreateImage(200, 100)
            SetBuffer ImageBuffer(c)
            Color 255, 0, 0 : Rect 0, 0, 200, 100
            Color 0, 255, 0 : Rect 10, 10, 150, 80
            SetBuffer BackBuffer()
            d = CopyImage(c)
            Print Hex$(ReadPixel(5, 5, ImageBuffer(d)) And $FFFFFF) + " " + Hex$(ReadPixel(50, 50, ImageBuffer(d)) And $FFFFFF) + " " + ProbeTargets(c)
            """);
        Assert.Equal("00FF0000 0000FF00 1\n", output);
    }

    // The batching guard (owner's direction: naive batching, never lost by accident).
    [Fact]
    public void A_hundred_draws_of_one_image_or_of_one_sheets_frames_are_one_batch()
    {
        var (_, output) = RunBolt("""
            i = LoadImage(Asset$ + "pattern.bmp")
            s = LoadAnimImage(Asset$ + "strip.bmp", 6, 5, 0, 4)
            Cls : DrawImage i, 0, 0 : DrawImage s, 0, 0 : DrawBlock i, 0, 0
            Flip
            Cls
            a = ProbeDrawCalls()
            For k = 1 To 100 : DrawImage i, k, k : Next
            b = ProbeDrawCalls()
            For k = 1 To 100 : DrawImage s, k, k, k Mod 4 : Next
            c = ProbeDrawCalls()
            For k = 1 To 100 : DrawBlock i, k, k : Next
            d = ProbeDrawCalls()
            Print (b - a) + " " + (c - b) + " " + (d - c)
            """);
        Assert.Equal("1 1 1\n", output);
    }

    /// <summary>Not a gate: 10,000 DrawImage of one 32x32 image a frame on 640x480, numbers for the report.</summary>
    [PerfFact]
    public void Speed_of_ten_thousand_draws_of_one_image()
    {
        var (_, output) = GraphicsRun.Run("""
            Graphics 640, 480, 0, 2
            SetBuffer BackBuffer()
            i = CreateImage(32, 32)
            SetBuffer ImageBuffer(i) : Color 255, 0, 0 : Oval 0, 0, 32, 32 : SetBuffer BackBuffer()
            SeedRnd 1
            For f = 1 To 5 : Cls : For k = 1 To 10000 : DrawImage i, Rnd(620), Rnd(460) : Next : Flip False : Next
            t = MilliSecs()
            For f = 1 To 30
                Cls
                For k = 1 To 10000 : DrawImage i, Rnd(620), Rnd(460) : Next
                calls = ProbeDrawCalls() : quads = ProbeFrameQuads()
                Flip False
            Next
            Print "10000 DrawImage: " + ((MilliSecs() - t) / 30.0) + " ms a frame, draw calls " + calls + ", quads " + quads
            """, null, typeof(ImageProbe));
        log.WriteLine(output);
        Assert.Contains("ms a frame", output);
    }

    /// <summary>A file of <paramref name="kind"/> whose header claims width x height and that holds no pixel data.</summary>
    static string HeaderOnlyFile(string dir, string kind, int width, int height)
    {
        var bytes = new List<byte>();
        void Le32(int v) => bytes.AddRange(BitConverter.GetBytes(v));
        void Be16(int v) { bytes.Add((byte)(v >> 8)); bytes.Add((byte)v); }
        void Be32(int v) { Be16(v >> 16); Be16(v); }
        switch (kind)
        {
            case "bmp":
                bytes.AddRange("BM"u8.ToArray()); Le32(54); Le32(0); Le32(54);
                Le32(40); Le32(width); Le32(height); bytes.AddRange(new byte[] { 1, 0, 24, 0 });
                for (var k = 0; k < 6; k++) Le32(0);
                break;
            case "png":
                bytes.AddRange(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10 });
                Be32(13); bytes.AddRange("IHDR"u8.ToArray()); Be32(width); Be32(height);
                bytes.AddRange(new byte[] { 8, 6, 0, 0, 0 }); Be32(0);
                Be32(0); bytes.AddRange("IDAT"u8.ToArray()); Be32(0);
                break;
            case "jpg":
                bytes.AddRange(new byte[] { 0xFF, 0xD8, 0xFF, 0xC0 }); Be16(17); bytes.Add(8); Be16(height); Be16(width);
                bytes.Add(3);
                for (var c = 1; c <= 3; c++) bytes.AddRange(new byte[] { (byte)c, 0x11, 0 });
                break;
        }
        var path = Path.Combine(dir, $"{kind}{width}x{height}.{kind}");
        File.WriteAllBytes(path, bytes.ToArray());
        return path;
    }

    // From the D5 review: a tiny file whose header claims a huge size is refused from the header (LoadImage,
    // LoadAnimImage and LoadBuffer all give 0) without allocating anything like its claimed size. That it also takes
    // under 300 ms of wall-clock time is checked only with BOLT_PERF_TESTS=1 (other load on the machine can fail it).
    [Fact]
    public void Files_claiming_huge_sizes_give_0_from_the_header_without_allocating()
    {
        var timed = Environment.GetEnvironmentVariable("BOLT_PERF_TESTS") == "1";
        var dir = Directory.CreateTempSubdirectory("bolt-huge-").FullName;
        try
        {
            var files = new[]
            {
                HeaderOnlyFile(dir, "bmp", 20000, 20000), HeaderOnlyFile(dir, "png", 16000, 16000),
                HeaderOnlyFile(dir, "jpg", 20000, 20000), HeaderOnlyFile(dir, "bmp", 9000, 9000),
                HeaderOnlyFile(dir, "png", 40000, 1),
            };
            var body = "i = LoadImage(Asset$ + \"pattern.bmp\") : FreeImage i\n";
            foreach (var f in files)
                body += $"""
                    a = ProbeAllocatedKb() : t = MilliSecs()
                    r = LoadImage("{f}") + LoadAnimImage("{f}", 6, 5, 0, 1) + LoadBuffer(BackBuffer(), "{f}")
                    Print r + " " + (ProbeAllocatedKb() - a < 4096){(timed ? " + \" \" + (MilliSecs() - t < 300)" : "")}

                    """;
            var (_, output) = GraphicsRun.Run(Header + body, null, typeof(ImageProbe));
            Assert.Equal(string.Concat(Enumerable.Repeat(timed ? "0 1 1\n" : "0 1\n", files.Length)), output);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void A_jpeg_decodes_close_to_its_flat_colours()
    {
        var (_, output) = RunBolt("""
            j = LoadImage(Asset$ + "photo.jpg")
            DrawBlock j, 0, 0
            Print Hex$(ReadPixel(3, 3) And $FFFFFF) + " " + Hex$(ReadPixel(12, 3) And $FFFFFF) + " " + Hex$(ReadPixel(3, 12) And $FFFFFF) + " " + Hex$(ReadPixel(12, 12) And $FFFFFF)
            """);
        var expected = new[] { 0xFF0000, 0x00FF00, 0x0000FF, 0xFFFFFF };
        var got = output.Trim().Split(' ').Select(h => Convert.ToInt32(h, 16)).ToArray();
        for (var k = 0; k < 4; k++)
            for (var shift = 0; shift <= 16; shift += 8)
                Assert.InRange(((got[k] >> shift) & 255) - ((expected[k] >> shift) & 255), -24, 24);
    }

    [Fact]
    public void Extreme_arguments_never_throw()
    {
        var (_, output) = RunBolt("""
            Dim v(6)
            v(0) = $80000000 : v(1) = $7FFFFFFF : v(2) = -1 : v(3) = 0 : v(4) = 1 : v(5) = 100000 : v(6) = -100000
            i = LoadImage(Asset$ + "pattern.bmp")
            s = LoadAnimImage(Asset$ + "strip.bmp", 6, 5, 0, 4)
            For a = 0 To 6 : For b = 0 To 6 : For c = 0 To 6
                Origin v(a), v(b)
                HandleImage i, v(c), v(a)
                DrawImage i, v(b), v(c)
                DrawBlock s, v(c), v(a), 3
                DrawImageRect i, v(a), v(b), v(c), v(6 - a), v(b), v(6 - c)
                DrawBlockRect s, v(c), v(b), v(a), v(c), v(6 - b), v(a), 1
                GrabImage i, v(a), v(c)
                r = ImagesOverlap(i, v(a), v(b), s, v(c), v(6 - a)) + ImageRectOverlap(i, v(a), v(b), v(c), v(6 - a), v(b), v(c))
                r = RectsOverlap(v(a), v(b), v(c), v(6 - a), v(6 - b), v(6 - c), v(a), v(c))
                MaskImage i, v(a), v(b), v(c)
                Viewport v(c), v(a), v(b), v(6 - c)
            Next : Next : Next
            Origin 0, 0 : Viewport 0, 0, 320, 240
            For a = 0 To 6 : For b = 0 To 6
                HandleImage s, v(a), v(b)
                TileImage s, v(a), v(b), 2
                TileBlock i, v(b), v(a)
                MidHandle i
            Next : Next
            For a = 0 To 6 : For b = 0 To 6
                n = CreateImage(v(a), v(b))
                If n Then FreeImage n
                n = CreateImage(4, 4, v(a))
                If n Then FreeImage n
            Next : Next
            n = CreateImage(20000, 4) : If n Then DrawImage n, 0, 0 : FreeImage n
            n = CreateImage(1, 1, 100000) : If n Then DrawImage n, 0, 0, 99999 : FreeImage n
            Print LoadImage(Asset$ + "huge.bmp") + LoadAnimImage(Asset$ + "huge.bmp", 6, 5, 0, 1)
            Print "ok"
            """);
        Assert.Equal("0\nok\n", output);
    }
}

/// <summary>Looks inside images and the open frame, for tests.</summary>
public static class ImageProbe
{
    static readonly List<GraphicsResource> Tracked = new();

    static BlitzImage Image(BlitzRuntime runtime, int handle) => ImageCommands.Image(runtime, handle, 0);

    [BlitzCommand] public static int ProbeLiveImages() => BlitzImage.Live;

    /// <summary>Remembers the image's GPU resources made so far; returns how many.</summary>
    [BlitzCommand] public static int ProbeTrack(BlitzRuntime runtime, int image)
    {
        var resources = Image(runtime, image).Resources().ToList();
        Tracked.AddRange(resources);
        return resources.Count;
    }

    /// <summary>How many tracked resources are not disposed; forgets them all.</summary>
    [BlitzCommand] public static int ProbeTrackedAlive()
    {
        var alive = Tracked.Count(r => !r.IsDisposed);
        Tracked.Clear();
        return alive;
    }

    /// <summary>How many frames of the image have a render target.</summary>
    [BlitzCommand] public static int ProbeTargets(BlitzRuntime runtime, int image)
    {
        var img = Image(runtime, image);
        var count = 0;
        for (var k = 0; k < img.FrameCount; k++)
            if (img.Frame(k).Canvas is { Surface.HasTarget: true })
                count++;
        return count;
    }

    /// <summary>"readbacks bakes target" of frame 0.</summary>
    [BlitzCommand] public static string ProbeImageStats(BlitzRuntime runtime, int image)
    {
        var img = Image(runtime, image);
        var canvas = img.Frame(0).Canvas;
        return $"{canvas?.Surface.Readbacks ?? 0} {img.BakeCount} {(canvas is { Surface.HasTarget: true } ? 1 : 0)}";
    }

    /// <summary>Draw calls of the frame open since the last present, its pending drawing sent first.</summary>
    [BlitzCommand] public static int ProbeDrawCalls(BlitzRuntime runtime)
    {
        var frame = ((WindowHost)runtime.Host).OpenFrameForTests;
        if (frame is null)
            return 0;
        frame.Flush();
        return frame.DrawCalls;
    }

    /// <summary>Bytes allocated on this thread so far, in KB.</summary>
    [BlitzCommand] public static int ProbeAllocatedKb() => (int)(GC.GetAllocatedBytesForCurrentThread() / 1024);

    [BlitzCommand] public static int ProbeFrameQuads(BlitzRuntime runtime) =>
        ((WindowHost)runtime.Host).OpenFrameForTests?.QuadsDrawn ?? 0;
}
