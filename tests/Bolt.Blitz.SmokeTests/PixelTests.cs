using System.Runtime.CompilerServices;
using Bolt.Blitz.Oracle;
using Xunit.Abstractions;

namespace Bolt.Blitz.SmokeTests;

/// <summary>Fast pixels, locks, CopyPixel, CopyRect, files (SaveBuffer, SaveImage, LoadBuffer), pixel-exact collisions and
/// image transforms. Each program draws on a 320x240 windowed display and prints pixels and numbers. The expected outputs
/// in Pixel/*.txt were recorded from Blitz3D 1.98 itself (BOLT_RECORD_ORACLE=1 writes them from the oracle, never from
/// Bolt); with BOLT_ORACLE=1 every run is also compared with the oracle live. Each program also runs a second time on Bolt
/// with a pixel read first, so small shapes and image draws take the CPU-copy path.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class PixelTests(ITestOutputHelper log)
{
    static string AssetDir([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "assets") + Path.DirectorySeparatorChar;

    static string Header => $"""
        Graphics 320,240,0,2
        SetBuffer BackBuffer()
        Global outN
        Dim out$(3000)
        Global Asset$ = "{AssetDir()}"

        """;

    /// <summary>Prints what was noted and ends; Say, Dump/DumpB (rows of a buffer, one character a pixel), Hx$ (6 hex
    /// digits) and Px$ (. black, # white, r g b y m c, anything else as (HEX)).</summary>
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
            DumpB(GraphicsBuffer(), x0, y0, w, h)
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

        Function Hx$(p)
            Return Right$(Hex$(p), 6)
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
            End Select
            Return "(" + Hx$(p) + ")"
        End Function

        ; a 4x4 image of eight colours and black (the mask): rows "rgb." "y.mc" "#rgb" ".ybm"
        Function Pattern(img, frame)
            b = ImageBuffer(img, frame)
            Restore PatternData
            For y = 0 To 3 : For x = 0 To 3
                Read c
                WritePixel x, y, c, b
            Next : Next
        End Function

        .PatternData
        Data $FF0000, $00FF00, $0000FF, 0
        Data $FFFF00, 0, $FF00FF, $00FFFF
        Data $FFFFFF, $FF0000, $00FF00, $0000FF
        Data 0, $FFFF00, $0000FF, $FF00FF
        """;

    static void Check(string name, string body, [CallerFilePath] string thisFile = "")
    {
        var source = Header + body + Footer;
        var expectedPath = Path.Combine(Path.GetDirectoryName(thisFile)!, "Pixel", name + ".txt");
        if (Environment.GetEnvironmentVariable("BOLT_RECORD_ORACLE") == "1")
        {
            Assert.True(Blitz3DOracle.IsAvailable, "BOLT_RECORD_ORACLE=1 needs real Blitz3D (BOLT_BLITZ3D).");
            Directory.CreateDirectory(Path.GetDirectoryName(expectedPath)!);
            File.WriteAllText(expectedPath, Blitz3DOracle.Run(source, drawText: true));
        }
        var expected = File.ReadAllText(expectedPath).ReplaceLineEndings("\n");
        Assert.Equal(expected, GraphicsRun.Output(source));

        var (_, viaCpu) = GraphicsRun.Run(Header + "cpuWarm = ReadPixel(0,0)\n" + body + Footer);
        Assert.Equal(expected, viaCpu);

        // And with every shape, pixel write and image draw sent to the GPU (no CPU-copy shortcut), so the GPU paths run
        // even where the program reads pixels between its drawing.
        var (_, viaGpu) = GraphicsRun.Run(source, host => host.GpuDrawingOnly = true);
        Assert.Equal(expected, viaGpu);
    }

    // ----- Review Focus 2: GPU drawing and pixel reads mixed in one loop -----

    const string FocusBody = """
        i = CreateImage(4, 4) : Pattern(i, 0)
        For y = 0 To 63
            Color y * 4, 0, 255 - y * 4 : Rect 64, y, 8, 1
            For x = 0 To 63
                Color x * 4, y * 4, 128 : Plot x, y
                p = ReadPixel(x, y)
                WritePixel 72 + x, y, p Xor $FFFFFF
                q = ReadPixel(72 + x, y)
                If q <> (p Xor $FFFFFF) Or ReadPixel(64, y) <> ($FF000000 Or ((y * 4) Shl 16) Or (255 - y * 4)) Then Say("bad " + x + "," + y)
            Next
            sum = 0
            For x = 0 To 135
                sum = (sum * 31 + (ReadPixel(x, y) And $FFFFFF)) And $FFFFFF
            Next
            Say(y + " " + Hx$(sum))
        Next
        ; WritePixel, then DrawImage over it, then ReadPixel, in a loop
        s$ = ""
        For k = 0 To 39
            WritePixel k * 5, 100, $00FF00
            WritePixel k * 5 + 3, 100, $FF00FF
            DrawImage i, k * 5, 100
            s$ = s$ + Px$(ReadPixel(k * 5, 100)) + Px$(ReadPixel(k * 5 + 3, 100)) + Px$(ReadPixel(k * 5 + 1, 101))
        Next
        Say(s$)
        Dump(0, 62, 136, 2)
        """;

    [Fact] public void Focus2_plot_read_write_and_rect_in_one_loop_and_drawimage_between_writes_and_reads() =>
        Check("focus2", FocusBody);

    [Fact]
    public void Focus2_costs_one_readback_and_no_more_than_a_few_uploads()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var (_, output) = GraphicsRun.Run(Header + "Cls\n" + FocusBody + "\nFlip\nSay(ProbeReadbacks() + \" \" + ProbeUploads())\n" + Footer,
            null, typeof(DrawProbe));
        watch.Stop();
        var last = output.TrimEnd('\n').Split('\n')[^1];
        Assert.Equal("1 1", last);
        Assert.InRange(watch.ElapsedMilliseconds, 0, 5000);
        log.WriteLine($"Review Focus 2 program: {watch.ElapsedMilliseconds} ms including the window");
    }

    // ----- locks and fast pixels -----

    // Unlocking more often than locked leaves Blitz3D's lock count negative, after which its locks do nothing and the
    // fast commands crash unless the surface happens to stay put; so the over-unlock comes last and only the ordinary
    // ReadPixel and WritePixel follow it (they work in Blitz3D 1.98 and in Bolt, where locks are hints).
    [Fact] public void Fast_pixels_ignore_origin_and_viewport_and_locks_nest() => Check("fast", """
        Color 255, 0, 0 : Rect 0, 0, 10, 10
        Color 0, 0, 255 : Plot 3, 3
        LockBuffer : LockBuffer
        WritePixelFast 1, 1, $1200FF00
        UnlockBuffer
        Say(Hex$(ReadPixelFast(1, 1)))
        UnlockBuffer
        Say(Hex$(ReadPixel(1, 1)))
        WritePixel 2, 2, $00FFFF
        LockBuffer
        Say(Hex$(ReadPixelFast(2, 2)))
        Origin 3, 3
        Viewport 5, 5, 4, 4
        Say(Hx$(ReadPixel(0, 0)) + " " + Hx$(ReadPixelFast(0, 0)) + " " + Hx$(ReadPixelFast(3, 3)))
        WritePixelFast 0, 0, $FFFFFF
        WritePixel 0, 0, $FFFF00
        Say(Hx$(ReadPixelFast(0, 0)) + " " + Hx$(ReadPixelFast(3, 3)))
        UnlockBuffer
        Origin 0, 0 : Viewport 0, 0, 320, 240
        i = CreateImage(4, 4) : Pattern(i, 0)
        LockBuffer ImageBuffer(i)
        WritePixelFast 3, 3, $FFFFFF, ImageBuffer(i)
        Say(Hx$(ReadPixelFast(0, 0, ImageBuffer(i))) + " " + Hx$(ReadPixelFast(3, 3, ImageBuffer(i))))
        UnlockBuffer ImageBuffer(i)
        Cls
        DrawImage i, 20, 20
        Dump(20, 20, 4, 4)
        Dump(0, 0, 4, 4)
        ; unlocking more than locked
        LockBuffer
        UnlockBuffer : UnlockBuffer : UnlockBuffer
        WritePixel 5, 5, $FF00FF
        Say(Hx$(ReadPixel(5, 5)) + " " + Hx$(ReadPixel(21, 20)))
        """);

    // The fast commands index the buffer's memory as y * width + x: one past the end of a row is the first pixel of the
    // next, minus one is the last pixel of the previous. Only indices inside the buffer are probed here.
    [Fact] public void Fast_pixels_past_a_row_end_wrap_to_the_neighbouring_row() => Check("fastwrap", """
        WritePixel 0, 5, $112233
        WritePixel 319, 4, $445566
        WritePixel 319, 5, $DDEEFF
        WritePixel 0, 9, $0A0B0C
        LockBuffer
        a = ReadPixelFast(320, 4)
        b = ReadPixelFast(-1, 6)
        c = ReadPixelFast(-1, 5)
        WritePixelFast 320, 6, $778899
        WritePixelFast -1, 8, $AABBCC
        CopyPixelFast 320, 8, BackBuffer(), -1, 12
        UnlockBuffer
        Say(Hx$(a) + " " + Hx$(b) + " " + Hx$(c))
        Say(Hx$(ReadPixel(0, 7)) + " " + Hx$(ReadPixel(319, 7)) + " " + Hx$(ReadPixel(319, 11)))
        For w = 8 To 12 Step 2
            i = CreateImage(w, 8)
            ib = ImageBuffer(i)
            WritePixel 0, 3, $112233, ib
            WritePixel w - 1, 2, $445566, ib
            WritePixel 0, 5, $0A0B0C, ib
            LockBuffer ib
            a = ReadPixelFast(w, 2, ib)
            b = ReadPixelFast(-1, 3, ib)
            WritePixelFast w, 4, $778899, ib
            WritePixelFast -1, 6, $AABBCC, ib
            CopyPixelFast w, 4, ib, -1, 4, ib
            UnlockBuffer ib
            Say(w + ": " + Hx$(a) + " " + Hx$(b) + " " + Hx$(ReadPixel(0, 5, ib)) + " " + Hx$(ReadPixel(w - 1, 5, ib)) + " " + Hx$(ReadPixel(w - 1, 3, ib)))
            FreeImage i
        Next
        """);

    // The loop of the LockBuffer example bundled with Blitz3D (help/commands/2d_examples/LockBuffer.bb), at half size:
    // x runs to the width, so x = width reads and writes the first pixel of the next row. The example's last rows write
    // past the end of the buffer; they are left out here (y stops where x = width still lands inside). One lock around the
    // loops instead of one per pixel: Blitz3D takes seconds for that many locks.
    [Fact] public void The_LockBuffer_example_loop_runs_to_the_width_and_wraps() => Check("lockbufferloop", """
        For y = 0 To 239
            Color y, 255 - y, (y * 7) And 255 : Rect 0, y, 320, 1
            WritePixel 0, y, (y * 3) Shl 16 Or y
        Next
        LockBuffer BackBuffer()
        For x = 1 To 320
            For y = 1 To 117
                WritePixelFast x, y + 121, ReadPixelFast(x, y)
            Next
        Next
        UnlockBuffer BackBuffer()
        For y = 119 To 125 : Say(y + " " + Hx$(ReadPixel(0, y)) + " " + Hx$(ReadPixel(1, y)) + " " + Hx$(ReadPixel(319, y))) : Next
        For y = 237 To 239 : Say(y + " " + Hx$(ReadPixel(0, y)) + " " + Hx$(ReadPixel(1, y)) + " " + Hx$(ReadPixel(319, y))) : Next
        sum = 0
        LockBuffer BackBuffer()
        For y = 0 To 239 : For x = 0 To 319 : sum = (sum * 31 + (ReadPixelFast(x, y) And $FFFFFF)) And $FFFFFF : Next : Next
        UnlockBuffer BackBuffer()
        Say(Hx$(sum))
        """);

    // Rows written on the CPU are uploaded only after the quads already waiting to sample that surface were drawn: each
    // copy keeps what the source held when it was made.
    [Fact] public void Copies_keep_what_the_source_held_when_its_pixels_change_between_them() => Check("pendingupload", """
        i = CreateImage(10, 1)
        For k = 0 To 9
            WritePixel k, 0, $FFFFFF, ImageBuffer(i)
            CopyRect 0, 0, 10, 1, 0, k * 2, ImageBuffer(i), BackBuffer()
        Next
        Dump(0, 0, 10, 19)
        ; a grab drawn on the GPU, then a write on the display and a Flip before the grab reaches the image
        Color 255, 0, 0 : Rect 0, 30, 300, 100
        g = CreateImage(200, 100)
        SetBuffer ImageBuffer(g) : Color 0, 0, 255 : Rect 0, 0, 200, 100 : SetBuffer BackBuffer()
        p = ReadPixel(0, 30)
        GrabImage g, 0, 30
        WritePixel 0, 30, $00FF00
        WritePixel 1, 31, $00FF00
        Flip
        DumpB(ImageBuffer(g), 0, 0, 3, 3)
        Dump(0, 30, 3, 3)
        """);

    [Fact] public void CopyPixel_takes_origin_and_viewport_on_both_sides_and_the_fast_one_does_not() => Check("copypixel", """
        i = CreateImage(4, 4) : Pattern(i, 0)
        b = ImageBuffer(i)
        CopyPixel 0, 0, b, 10, 10
        CopyPixel 1, 0, b, 11, 10, BackBuffer()
        CopyPixel 3, 1, b, 12, 10
        CopyPixel 5, 0, b, 13, 10
        Origin 2, 1
        CopyPixel 2, 0, b, 10, 10
        Viewport 0, 0, 13, 20
        CopyPixel 0, 2, b, 11, 10
        Origin 0, 0 : Viewport 0, 0, 320, 240
        SetBuffer b : Origin 1, 1 : SetBuffer BackBuffer()
        CopyPixel 0, 0, b, 14, 10
        CopyPixel 0, 0, 0, 15, 10
        Color 255, 255, 0 : Plot 30, 30
        CopyPixel 30, 30, 0, 16, 10
        LockBuffer b : LockBuffer
        CopyPixelFast 2, 3, b, 17, 10
        CopyPixelFast 30, 30, BackBuffer(), 18, 10
        UnlockBuffer : UnlockBuffer b
        Origin 5, 5
        LockBuffer b : LockBuffer
        CopyPixelFast 2, 2, b, 19, 10
        UnlockBuffer : UnlockBuffer b
        Origin 0, 0
        Dump(9, 9, 12, 3)
        """);

    // ----- CopyRect -----

    [Fact] public void CopyRect_overlapping_in_one_buffer_between_buffers_and_with_origins_handles_and_clips() => Check("copyrect", """
        i = CreateImage(4, 4) : Pattern(i, 0)
        DrawBlock i, 0, 0 : DrawBlock i, 4, 0 : DrawBlock i, 0, 4 : DrawBlock i, 4, 4
        ; overlapping, right and down
        CopyRect 0, 0, 8, 8, 2, 1
        Dump(0, 0, 11, 10)
        Cls
        DrawBlock i, 0, 0 : DrawBlock i, 4, 0 : DrawBlock i, 0, 4 : DrawBlock i, 4, 4
        ; overlapping, left and up
        CopyRect 1, 2, 7, 6, 0, 0
        Dump(0, 0, 9, 9)
        ; between buffers: display to image, image to display
        Cls
        DrawBlock i, 0, 0 : DrawBlock i, 4, 0
        j = CreateImage(6, 3)
        CopyRect 1, 1, 6, 3, 0, 0, BackBuffer(), ImageBuffer(j)
        DumpB(ImageBuffer(j), 0, 0, 6, 3)
        CopyRect 0, 0, 6, 3, 20, 20, ImageBuffer(j)
        Dump(20, 20, 6, 3)
        ; from an image with a handle: the destination moves by minus the source's handle
        HandleImage i, 1, 2
        CopyRect 0, 0, 4, 4, 30, 30, ImageBuffer(i), BackBuffer()
        Dump(28, 27, 6, 7)
        HandleImage i, 0, 0
        ; negative source coordinates, source partly outside, zero and negative sizes
        Cls
        CopyRect -2, -1, 4, 4, 40, 40, ImageBuffer(i)
        CopyRect 2, 2, 5, 5, 50, 40, ImageBuffer(i)
        CopyRect 0, 0, 0, 4, 60, 40, ImageBuffer(i)
        CopyRect 0, 0, 4, -1, 60, 40, ImageBuffer(i)
        CopyRect 0, 0, -3, -3, 60, 40, ImageBuffer(i)
        Dump(38, 38, 26, 6)
        ; origins on both buffers: the destination's counts, the source's does not
        SetBuffer ImageBuffer(i) : Origin 1, 1 : SetBuffer BackBuffer()
        Origin 3, 2
        CopyRect 0, 0, 4, 4, 70, 40, ImageBuffer(i)
        ; destination partly outside the viewport, and at negative positions
        Viewport 72, 42, 3, 3
        CopyRect 0, 0, 4, 4, 71, 40, ImageBuffer(i)
        Viewport 0, 0, 320, 240
        Origin 0, 0
        CopyRect 0, 0, 4, 4, -2, -2, ImageBuffer(i)
        Dump(0, 0, 3, 3)
        Dump(70, 40, 16, 8)
        ; with the image as the current buffer and the display as the source
        Color 0, 255, 255 : Rect 100, 100, 3, 3
        SetBuffer ImageBuffer(i)
        CopyRect 100, 100, 2, 2, 1, 1, BackBuffer()
        SetBuffer BackBuffer()
        DumpB(ImageBuffer(i), 0, 0, 4, 4)
        """);

    // ----- files -----

    [Fact] public void SaveBuffer_and_SaveImage_round_trip_and_LoadBuffer_scales_to_the_buffer() => Check("files", """
        i = CreateImage(4, 4, 2) : Pattern(i, 0) : Pattern(i, 1)
        WritePixel 0, 0, $123456, ImageBuffer(i, 1)
        DrawBlock i, 0, 0
        Say(SaveBuffer(BackBuffer(), "bolt-px-a.png"))
        Say(SaveImage(i, "bolt-px-b.bmp", 1))
        Say(SaveImage(i, "no-such-dir\x.bmp"))
        Say(SaveBuffer(BackBuffer(), ""))
        a = LoadImage("bolt-px-a.png")
        Say(ImageWidth(a) + "x" + ImageHeight(a))
        DumpB(ImageBuffer(a), 0, 0, 5, 5)
        b = LoadImage("bolt-px-b.bmp")
        Say(ImageWidth(b) + "x" + ImageHeight(b) + " " + Hx$(ReadPixel(0, 0, ImageBuffer(b))))
        ; LoadBuffer: a 4x4 file into a 10x6 image, nearest then bilinear; the buffer's origin is reset
        f = CreateImage(4, 4) : Pattern(f, 0)
        Say(SaveImage(f, "bolt-px-c.bmp"))
        t = CreateImage(10, 6)
        TFormFilter False
        Say(LoadBuffer(ImageBuffer(t), "bolt-px-c.bmp"))
        DumpB(ImageBuffer(t), 0, 0, 10, 6)
        TFormFilter True
        Say(LoadBuffer(ImageBuffer(t), "bolt-px-c.bmp"))
        For y = 0 To 5
            s$ = ""
            For x = 0 To 9 : s$ = s$ + Hx$(ReadPixel(x, y, ImageBuffer(t))) + " " : Next
            Say(s$)
        Next
        Say(LoadBuffer(ImageBuffer(t), "missing.bmp"))
        Origin 5, 5
        Viewport 2, 2, 3, 3
        Cls
        Say(LoadBuffer(BackBuffer(), "bolt-px-c.bmp"))
        Plot 0, 0
        Viewport 0, 0, 320, 240
        Say(Hx$(ReadPixel(0, 0)) + " " + Hx$(ReadPixel(2, 2)) + " " + Hx$(ReadPixel(5, 5)) + " " + Hx$(ReadPixel(1, 1)))
        DeleteFile "bolt-px-a.png" : DeleteFile "bolt-px-b.bmp" : DeleteFile "bolt-px-c.bmp"
        """);

    // ----- collisions -----

    [Fact] public void ImagesCollide_and_ImageRectCollide_are_pixel_exact() => Check("collide", """
        ; L and J 3x3 shapes as in CollisionTests, as frames 0 and 1 of one image, and a second image
        l = CreateImage(3, 3, 2)
        SetBuffer ImageBuffer(l, 0) : Color 255, 0, 0 : Rect 0, 0, 1, 3 : Rect 0, 2, 3, 1
        SetBuffer ImageBuffer(l, 1) : Color 0, 255, 0 : Rect 0, 0, 3, 1 : Rect 2, 0, 1, 3
        SetBuffer BackBuffer()
        j = CopyImage(l)
        Say(ImagesCollide(l, 0, 0, 0, j, 1, -1, 1) + " " + ImagesOverlap(l, 0, 0, j, 1, -1))
        Say(ImagesCollide(l, 0, 0, 0, j, 0, 0, 1) + " " + ImagesCollide(l, 0, 0, 0, j, 0, 0, 0))
        Say(ImagesCollide(l, 0, 0, 1, j, 1, -1, 0))
        ; touching by one pixel edge: never; overlapping by one pixel: yes
        f = CreateImage(2, 2) : SetBuffer ImageBuffer(f) : Color 255, 255, 255 : Rect 0, 0, 2, 2 : SetBuffer BackBuffer()
        Say(ImagesCollide(f, 0, 0, 0, f, 2, 0, 0) + " " + ImagesCollide(f, 0, 0, 0, f, 1, 1, 0) + " " + ImagesCollide(f, 0, 0, 0, f, -2, 1, 0))
        ; handles
        HandleImage l, 5, 5
        Say(ImagesCollide(l, 5, 5, 0, j, 0, 0, 1) + " " + ImagesCollide(l, 5, 5, 0, j, 1, -1, 1))
        HandleImage l, 0, 0
        ; mask colours: with red as the mask, the red L is transparent
        MaskImage l, 255, 0, 0
        Say(ImagesCollide(l, 0, 0, 0, j, 0, 0, 1) + " " + ImagesCollide(l, 0, 0, 1, j, 0, 0, 1))
        MaskImage l, 0, 0, 0
        Say(ImagesCollide(l, 0, 0, 0, j, 0, 0, 1))
        ; a fully transparent image
        e = CreateImage(8, 8)
        Say(ImagesCollide(e, 0, 0, 0, f, 1, 1, 0) + " " + ImagesOverlap(e, 0, 0, f, 1, 1))
        ; changing a frame's pixels after a test
        WritePixel 4, 4, $FFFFFF, ImageBuffer(e)
        Say(ImagesCollide(e, 0, 0, 0, f, 3, 3, 0) + " " + ImagesCollide(e, 0, 0, 0, f, 5, 5, 0))
        SetBuffer ImageBuffer(e) : Color 0, 0, 0 : Rect 0, 0, 8, 8 : SetBuffer BackBuffer()
        Say(ImagesCollide(e, 0, 0, 0, f, 3, 3, 0))
        ; wide images crossing 32-pixel words
        w1 = CreateImage(70, 3) : SetBuffer ImageBuffer(w1) : Color 255, 255, 255 : Plot 69, 1 : Plot 33, 0 : SetBuffer BackBuffer()
        w2 = CreateImage(40, 3) : SetBuffer ImageBuffer(w2) : Color 255, 255, 255 : Plot 0, 1 : Plot 39, 2 : SetBuffer BackBuffer()
        s$ = ""
        For dx = -42 To 72
            s$ = s$ + ImagesCollide(w1, 0, 0, 0, w2, dx, 0, 0) + ImagesCollide(w1, 0, 0, 0, w2, dx, -1, 0)
        Next
        Say(s$)
        ; ImageRectCollide
        Say(ImageRectCollide(l, 0, 0, 0, 1, 0, 2, 2) + " " + ImageRectCollide(l, 0, 0, 0, 1, 1, 2, 2) + " " + ImageRectCollide(l, 0, 0, 1, 1, 0, 2, 2))
        Say(ImageRectCollide(l, 10, 10, 0, 7, 7, 3, 3) + " " + ImageRectCollide(l, 10, 10, 0, 7, 7, 4, 4) + " " + ImageRectCollide(l, 10, 10, 0, 13, 10, 5, 5))
        s$ = ""
        For rx = -2 To 71
            s$ = s$ + ImageRectCollide(w1, 0, 0, 0, rx, 0, 1, 3) + ImageRectCollide(w1, 0, 0, 0, rx, 1, 3, 1)
        Next
        Say(s$)
        ; degenerate rectangles: zero width at a 32-pixel word boundary, negative widths
        Say(ImageRectCollide(w1, 0, 0, 0, 32, 0, 0, 3) + " " + ImageRectCollide(w1, 0, 0, 0, 40, 0, -5, 3) + " " + ImageRectCollide(w1, 0, 0, 0, 33, 0, -2, 3) + " " + ImageRectCollide(w1, 0, 0, 0, 10, 0, 0, 3))
        """);

    // ----- transforms -----

    [Fact] public void Transforms_nearest_are_exact_and_bilinear_keeps_size_and_handle() => Check("transform", """
        For filt = 0 To 1
            TFormFilter filt
            For k = 0 To 7
                i = CreateImage(4, 4, 2) : Pattern(i, 0) : Pattern(i, 1)
                WritePixel 0, 0, $123456, ImageBuffer(i, 1)
                Select k
                    Case 0 : ScaleImage i, 2, 2
                    Case 1 : ScaleImage i, .5, .5
                    Case 2 : ScaleImage i, 1.5, 1.5
                    Case 3 : ScaleImage i, -1, 1
                    Case 4 : ResizeImage i, 4, 4
                    Case 5 : ResizeImage i, 1, 1
                    Case 6 : RotateImage i, 90
                    Case 7 : MidHandle i : RotateImage i, 270
                End Select
                Say("k" + k + " f" + filt + " " + ImageWidth(i) + "x" + ImageHeight(i) + " " + ImageXHandle(i) + "," + ImageYHandle(i))
                For fr = 0 To 1
                    For y = 0 To ImageHeight(i) - 1
                        s$ = ""
                        For x = 0 To ImageWidth(i) - 1 : s$ = s$ + Hx$(ReadPixel(x, y, ImageBuffer(i, fr))) + " " : Next
                        Say(s$)
                    Next
                Next
                FreeImage i
            Next
        Next
        ; the transformed image draws with its mask at its new handle
        TFormFilter False
        i = CreateImage(4, 4) : Pattern(i, 0)
        RotateImage i, 90
        Color 255, 0, 255 : Rect 0, 0, 20, 20
        DrawImage i, 10, 10
        Dump(4, 4, 12, 12)
        ; the current buffer was a frame: it falls back to the front buffer
        SetBuffer ImageBuffer(i)
        ScaleImage i, 2, 2
        Say(GraphicsBuffer() = FrontBuffer())
        SetBuffer BackBuffer()
        ; a drawn-into image transforms what was drawn
        k = CreateImage(3, 2)
        SetBuffer ImageBuffer(k) : Color 0, 0, 255 : Rect 0, 0, 2, 2 : SetBuffer BackBuffer()
        ScaleImage k, 1, 2
        DumpB(ImageBuffer(k), 0, 0, 3, 4)
        """);

    // ----- Bolt only -----

    static (WindowHost Host, string Output) RunBolt(string body) =>
        GraphicsRun.Run(Header + body + Footer, null, typeof(DrawProbe), typeof(ImageProbe), typeof(PixelProbe));

    /// <summary>Outside the buffer (the linear index y * width + x outside it; Blitz3D reads or writes memory it does not
    /// own there, so this is never sent to the oracle): a read gives what ReadPixel gives outside, a write does nothing.</summary>
    [Fact]
    public void Fast_pixels_whose_linear_index_leaves_the_buffer_read_the_outside_colour_and_write_nothing()
    {
        var (_, output) = RunBolt("""
            Color 255, 0, 0 : Rect 0, 0, 320, 240
            i = CreateImage(4, 4) : Pattern(i, 0) : MaskImage i, 0, 0, 255
            ib = ImageBuffer(i)
            Say(Hex$(ReadPixelFast(0, -1)) + " " + Hex$(ReadPixelFast(-1, 0)) + " " + Hex$(ReadPixelFast(0, 240)) + " " + Hex$(ReadPixelFast(320, 239)))
            Say(Hex$(ReadPixelFast(4, 3, ib)) + " " + Hex$(ReadPixelFast(-1, 0, ib)) + " " + Hex$(ReadPixelFast($7FFFFFFF, $7FFFFFFF, ib)) + " " + Hex$(ReadPixelFast($80000000, 1, ib)))
            WritePixelFast -1, 0, $FFFFFF : WritePixelFast 320, 239, $FFFFFF : WritePixelFast 0, 240, $FFFFFF, FrontBuffer()
            WritePixelFast 4, 3, $FFFFFF, ib : WritePixelFast 0, -1, $FFFFFF, ib : WritePixelFast $80000000, $80000000, $FFFFFF, ib
            CopyPixelFast 0, -1, ib, 5, 5
            CopyPixelFast 0, 0, ib, 320, 239
            CopyPixelFast 0, 0, ib, -1, 0
            Say(Px$(ReadPixel(5, 5)) + " " + Px$(ReadPixel(319, 239)) + " " + Px$(ReadPixel(0, 0)))
            DumpB(ib, 0, 0, 4, 4)
            """);
        Assert.Equal("""
            FF000000 FF000000 FF000000 FF000000
            FF0000FF FF0000FF FF0000FF FF0000FF
            b r r
            rgb.
            y.mc
            #rgb
            .ybm


            """.ReplaceLineEndings("\n"), output);
    }

    [Theory]
    [InlineData("LockBuffer 12345", "Buffer does not exist")]
    [InlineData("UnlockBuffer 12345", "Buffer does not exist")]
    [InlineData("p = ReadPixelFast(0, 0, 777)", "Buffer does not exist")]
    [InlineData("CopyRect 0, 0, 1, 1, 0, 0, 999", "Buffer does not exist")]
    [InlineData("CopyPixel 0, 0, 999, 0, 0", "Buffer does not exist")]
    [InlineData("r = SaveBuffer(0, \"x.bmp\")", "Buffer does not exist")]
    [InlineData("r = LoadBuffer(4242, \"x.bmp\")", "Buffer does not exist")]
    [InlineData("r = SaveImage(0, \"x.bmp\")", "Image does not exist")]
    [InlineData("i = CreateImage(4,4) : r = SaveImage(i, \"x.bmp\", 1)", "Image frame out of range")]
    [InlineData("i = CreateImage(4,4) : r = ImagesCollide(i, 0, 0, 1, i, 0, 0, 0)", "Image frame out of range")]
    [InlineData("i = CreateImage(4,4) : r = ImageRectCollide(i, 0, 0, -1, 0, 0, 1, 1)", "Image frame out of range")]
    [InlineData("RotateImage 5, 10", "Image does not exist")]
    [InlineData("i = CreateImage(4,4) : ScaleImage i, 0, 0", "Memory access violation")]
    [InlineData("i = CreateImage(4,4) : ScaleImage i, 1, 0", "Memory access violation")]
    [InlineData("i = CreateImage(4,4) : ScaleImage i, 100000, 100000", "Memory access violation")]
    [InlineData("i = CreateImage(4,4) : b = ImageBuffer(i) : RotateImage i, 90 : SetBuffer b", "Buffer does not exist")]
    public void Errors_are_the_Blitz_errors(string body, string message) =>
        Assert.Equal(message, GraphicsRun.Fails(Header + body).BlitzMessage);

    [Fact]
    public void A_640x480_locked_fast_fill_and_read_is_well_under_two_seconds()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var (_, output) = GraphicsRun.Run("""
            Graphics 640, 480, 0, 2
            SetBuffer BackBuffer()
            Color 255, 0, 0 : Rect 0, 0, 640, 480
            t = MilliSecs()
            LockBuffer
            For y = 0 To 479 : For x = 0 To 639
                WritePixelFast x, y, (x Shl 8) Or y
            Next : Next
            UnlockBuffer
            Flip
            LockBuffer
            sum = 0
            For y = 0 To 479 : For x = 0 To 639
                sum = sum + (ReadPixelFast(x, y) And $FFFFFF)
            Next : Next
            UnlockBuffer
            Print MilliSecs() - t
            Print sum
            """);
        watch.Stop();
        var lines = output.Split('\n');
        long expected = 0;
        for (var y = 0; y < 480; y++)
            for (var x = 0; x < 640; x++)
                expected += ((x << 8) | y) & 0xFFFFFF;
        Assert.Equal(unchecked((int)expected).ToString(), lines[1]);
        log.WriteLine($"fill and read: {lines[0]} ms in the program, {watch.ElapsedMilliseconds} ms with the window");
        Assert.InRange(int.Parse(lines[0]), 0, 2000);
    }

    [Fact]
    public void A_display_scroll_with_CopyRect_stays_on_the_GPU_and_a_read_after_it_reads_back_once()
    {
        var (_, output) = RunBolt("""
            Color 255, 0, 0 : Rect 0, 0, 320, 120
            Color 0, 0, 255 : Rect 0, 120, 320, 120
            r0 = ProbeReadbacks()
            For k = 1 To 10 : CopyRect 0, 1, 320, 239, 0, 0 : Next
            r1 = ProbeReadbacks()
            Say((r1 - r0) + " " + ProbeGpuSelfCopies())
            Say(Px$(ReadPixel(5, 109)) + Px$(ReadPixel(5, 110)) + " " + (ProbeReadbacks() - r1))
            ; with the CPU copy valid, a copy is done there: no GPU self-copy, no further readback
            CopyRect 0, 1, 320, 239, 0, 0
            Say(Px$(ReadPixel(5, 108)) + Px$(ReadPixel(5, 109)) + " " + ProbeGpuSelfCopies() + " " + (ProbeReadbacks() - r1))
            """);
        Assert.Equal("0 10\nrb 1\nrb 10 1\n", output);
    }

    [Fact]
    public void Collision_masks_are_built_once_and_rebuilt_only_after_a_change()
    {
        var (_, output) = RunBolt("""
            a = CreateImage(8, 8) : SetBuffer ImageBuffer(a) : Color 255, 255, 255 : Rect 2, 2, 4, 4 : SetBuffer BackBuffer()
            b = CopyImage(a)
            For k = 1 To 50 : r = ImagesCollide(a, 0, 0, 0, b, k Mod 7, 3, 0) : Next
            Say(ProbeCollisionBuilds(a) + " " + ProbeCollisionBuilds(b))
            r = ImagesCollide(a, 0, 0, 0, b, 100, 100, 0)
            WritePixel 0, 0, $FF0000, ImageBuffer(a)
            r = ImagesCollide(a, 0, 0, 0, b, 1, 1, 0)
            Say(ProbeCollisionBuilds(a) + " " + ProbeCollisionBuilds(b))
            MaskImage b, 255, 255, 255
            r = ImagesCollide(a, 0, 0, 0, b, 1, 1, 0)
            Say(r + " " + ProbeCollisionBuilds(a) + " " + ProbeCollisionBuilds(b))
            c = CreateImage(8, 8)
            r = ImageRectCollide(c, 500, 500, 0, 0, 0, 10, 10)
            Say(ProbeCollisionBuilds(c))
            """);
        Assert.Equal("1 1\n2 1\n1 2 2\n0\n", output);   // with white as the mask, the black of b is solid
    }

    [Fact]
    public void Transforms_free_the_old_frames_and_keep_the_image_count()
    {
        var (_, output) = RunBolt("""
            live = ProbeLiveImages()
            i = CreateImage(16, 16, 3)
            SetBuffer ImageBuffer(i, 1) : Color 255, 0, 0 : Rect 0, 0, 16, 16 : Text 0, 0, "x" : SetBuffer BackBuffer()
            DrawImage i, 0, 0, 1
            n = ProbeTrack(i)
            RotateImage i, 30
            DrawImage i, 50, 50, 2
            Say(n + " " + ProbeTrackedAlive() + " " + (ProbeLiveImages() - live) + " " + ImageWidth(i) + "x" + ImageHeight(i))
            """);
        Assert.Equal("2 0 1 22x22\n", output);
    }

    [Fact]
    public void Extreme_arguments_never_throw()
    {
        var (_, output) = RunBolt("""
            Dim v(7)
            v(0) = $80000000 : v(1) = $7FFFFFFF : v(2) = -1 : v(3) = 0 : v(4) = 1 : v(5) = 100000 : v(6) = -100000 : v(7) = 31
            i = CreateImage(40, 6, 2) : Pattern(i, 0)
            j = CreateImage(3, 3)
            ib = ImageBuffer(i, 1)
            For a = 0 To 7 : For b = 0 To 7 : For c = 0 To 7
                Origin v(a), v(b)
                CopyRect v(a), v(b), v(c), v(7 - a), v(b), v(c)
                CopyRect v(c), v(a), v(b), v(c), v(7 - c), v(a), ib, BackBuffer()
                CopyRect v(b), v(c), v(a), v(b), v(c), v(a), BackBuffer(), ib
                CopyRect v(a), v(a), v(c), v(c), v(b), v(b), ib, ib
                CopyPixel v(a), v(b), ib, v(c), v(7 - a)
                CopyPixel v(c), v(b), 0, v(a), v(7 - c), ib
                HandleImage i, v(c), v(a)
                r = ImagesCollide(i, v(a), v(b), 1, j, v(c), v(7 - a), 0) + ImagesCollide(j, v(b), v(c), 0, i, v(a), v(7 - b), 0)
                r = ImageRectCollide(i, v(a), v(b), 0, v(c), v(7 - a), v(7 - b), v(7 - c))
                MaskImage i, v(a), v(b), v(c)
                Viewport v(c), v(a), v(b), v(7 - c)
            Next : Next : Next
            Origin 0, 0 : Viewport 0, 0, 320, 240
            Say("ok")
            """);
        Assert.Equal("ok\n", output);
    }

    [Theory]
    [InlineData("big, 0, 0, 1")]
    [InlineData("0, 0, 0, 0")]
    [InlineData("-0.0000001, 0, 0, 1")]
    [InlineData("1, tiny, tiny, 1")]
    [InlineData("tiny, 1, 1, tiny")]
    [InlineData("100000, 100000, 1, 1")]
    public void Extreme_transforms_give_an_image_or_the_Blitz_error(string matrix)
    {
        try
        {
            var (_, output) = RunBolt($"big# = 1000000.0 : big = big * big * big * big * big : tiny# = 1.0 / big : i = CreateImage(4, 3, 2) : Pattern(i, 0) : HandleImage i, 2, 1 : TFormImage i, {matrix} : Say(ImageWidth(i) > 0)");
            Assert.Equal("1\n", output);
        }
        catch (BlitzRuntimeException e)
        {
            Assert.Equal("Memory access violation", e.BlitzMessage);
        }
    }

    /// <summary>Not a gate: the four numbers of the report (Debug build).</summary>
    [PerfFact]
    public void Speed_of_fast_pixels_collisions_and_a_rotation()
    {
        var (_, output) = GraphicsRun.Run("""
            Graphics 640, 480, 0, 2
            SetBuffer BackBuffer()
            t = MilliSecs()
            For f = 1 To 30
                LockBuffer
                For y = 0 To 479 : For x = 0 To 639 : WritePixelFast x, y, x * y + f : Next : Next
                UnlockBuffer
                Flip False
            Next
            Print "write: " + ((MilliSecs() - t) / 30.0) + " ms a frame"
            t = MilliSecs()
            For f = 1 To 30
                Color f, 0, 0 : Rect 0, 0, 640, 480
                LockBuffer
                For y = 0 To 479 : For x = 0 To 639 : s = s + ReadPixelFast(x, y) : Next : Next
                UnlockBuffer
                Flip False
            Next
            Print "read: " + ((MilliSecs() - t) / 30.0) + " ms a frame"
            a = CreateImage(64, 64) : SetBuffer ImageBuffer(a) : Color 255, 255, 255 : Oval 0, 0, 64, 64 : SetBuffer BackBuffer()
            b = CopyImage(a)
            t = MilliSecs()
            For k = 1 To 100000 : r = ImagesCollide(a, 0, 0, 0, b, 60, 60, 0) : Next
            Print "100000 ImagesCollide: " + (MilliSecs() - t) + " ms"
            c = CreateImage(128, 128) : SetBuffer ImageBuffer(c) : Color 0, 255, 0 : Oval 0, 0, 128, 128 : SetBuffer BackBuffer()
            TFormFilter True
            t = MilliSecs()
            RotateImage c, 33
            Print "RotateImage 128x128 bilinear: " + (MilliSecs() - t) + " ms"
            """);
        log.WriteLine(output);
        Assert.Contains("RotateImage", output);
    }
}

/// <summary>Looks at the pixel paths, for tests.</summary>
public static class PixelProbe
{
    [BlitzCommand] public static int ProbeGpuSelfCopies(BlitzRuntime runtime) => (int)runtime.Graphics.GpuSelfCopies;

    [BlitzCommand] public static int ProbeCpuImageDraws(BlitzRuntime runtime) => (int)runtime.Graphics.CpuImageDraws;

    [BlitzCommand] public static int ProbeCollisionBuilds(BlitzRuntime runtime, int image) =>
        ImageCommands.Image(runtime, image, 0).CollisionBuilds;
}
