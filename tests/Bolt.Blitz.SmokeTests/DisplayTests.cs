using System.Diagnostics;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The window host, the display surface and the frame commands (Task D1). Outputs compared with the oracle were
/// confirmed on Blitz3D 1.98 (BOLT_ORACLE=1); the mode and driver lists are Bolt's own fixed list (the oracle reports the
/// real machine's modes, 32-bit only).</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class DisplayTests
{
    static readonly Type Probe = typeof(DisplayProbe);

    [Fact] public void Without_Graphics_the_display_is_400_by_300_by_32() =>
        Assert.Equal("400\n300\n32\n", GraphicsRun.Output("Print GraphicsWidth()\nPrint GraphicsHeight()\nPrint GraphicsDepth()"));

    [Fact] public void Graphics_sets_the_size_and_EndGraphics_returns_to_the_default() =>
        Assert.Equal("640\n480\n32\n400\n300\n", GraphicsRun.Output("""
            Graphics 640,480,0,2
            Print GraphicsWidth()
            Print GraphicsHeight()
            Graphics 320,200,16,2
            Print GraphicsDepth()
            EndGraphics
            Print GraphicsWidth()
            Print GraphicsHeight()
            """));

    [Fact] public void Front_and_back_are_two_handles_and_GraphicsBuffer_follows_SetBuffer() =>
        Assert.Equal("1\n1\n1\n1\n", GraphicsRun.Output("""
            Print BackBuffer()<>FrontBuffer()
            Print GraphicsBuffer()=FrontBuffer()
            SetBuffer BackBuffer()
            Print GraphicsBuffer()=BackBuffer()
            Graphics 320,200,0,2
            Print GraphicsBuffer()=FrontBuffer()
            """));

    [Fact] public void Color_packs_without_clamping_and_Graphics_resets_it_to_white() =>
        Assert.Equal("44 0 0\n1 2 3\n255 255 255\n", GraphicsRun.Output("""
            Color 300,0,0
            Print ColorRed()+" "+ColorGreen()+" "+ColorBlue()
            Color 1,2,3
            Print ColorRed()+" "+ColorGreen()+" "+ColorBlue()
            Graphics 320,200,0,2
            Print ColorRed()+" "+ColorGreen()+" "+ColorBlue()
            """));

    [Fact] public void The_gamma_ramp_is_kept_clamped_and_reset_by_Graphics() =>
        Assert.Equal("0.992218\n0.498054\n100.498\n255.0\n0.0\n0.0389105\n", GraphicsRun.Output("""
            Print GammaRed(255)
            Print GammaGreen(128)
            SetGamma 10,10,10,100.5,300,-4
            Print GammaRed(10)
            Print GammaGreen(10)
            Print GammaBlue(10)
            Graphics 320,200,0,2
            Print GammaRed(10)
            """));

    [Fact] public void Device_queries_answer_like_a_window() =>
        Assert.Equal("0\n0\n1\n1\n1\n", GraphicsRun.Output("""
            Print GraphicsLost()
            Print GfxModeExists(641,480,32)
            Print GfxModeExists(640,480,32)
            Print Windowed3D()
            Print GfxDriver3D(1)
            """));

    [Fact] public void The_mode_list_is_fixed_and_sorted()
    {
        var (_, output) = GraphicsRun.Run("""
            Print CountGfxDrivers()
            Print GfxDriverName(1)
            n=CountGfxModes()
            Print n
            For i=1 To n
            Print GfxModeWidth(i)+"x"+GfxModeHeight(i)+"x"+GfxModeDepth(i)
            Next
            Print CountGfxModes3D()
            Print GfxMode3D(1)
            Print GfxMode3DExists(800,600,16)
            Print GfxModeExists(640,480,24)
            Print ScanLine()
            Print TotalVidMem()>0
            """);
        Assert.Equal("""
            1
            Primary Display Driver
            10
            640x480x16
            640x480x32
            800x600x16
            800x600x32
            1024x768x16
            1024x768x32
            1280x720x16
            1280x720x32
            1920x1080x16
            1920x1080x32
            10
            1
            1
            0
            0
            1

            """.ReplaceLineEndings("\n"), output);
    }

    [Theory]
    [InlineData("Print GfxModeWidth(1)", "Illegal graphics mode index")]              // CountGfxModes was not called
    [InlineData("SetGfxDriver 2", "Illegal graphics driver index")]
    [InlineData("Print GfxDriverName(0)", "Illegal graphics driver index")]
    [InlineData("n=CountGfxModes() : Print GfxModeHeight(n+1)", "Illegal graphics mode index")]
    [InlineData("Graphics 320,200,0,4", "Illegal Graphics mode")]
    [InlineData("Graphics 0,200,0,2", "Unable to set graphics mode")]
    [InlineData("Graphics 16385,8,0,2", "Unable to set graphics mode")]
    [InlineData("Graphics 8,ProbeGpuMaxSize()+1,0,2", "Unable to set graphics mode")]   // past the GPU's largest texture
    [InlineData("SetBuffer 12345", "Buffer does not exist")]
    [InlineData("BufferDirty 0", "Buffer does not exist")]
    public void Bad_arguments_raise_Blitz_errors(string source, string message) =>
        Assert.Equal(message, GraphicsRun.Fails(source, typeof(DisplayProbe)).BlitzMessage);

    [Fact] public void Cls_fills_the_display_with_ClsColor_and_it_stays_after_Flip() =>
        Assert.Equal("000000\nFF0000\nFF0000\nFF0000\nFF0000\n", GraphicsRun.Run("""
            Print Right(Hex(ProbeDisplay(5,5)),6)
            ClsColor 255,0,0
            Cls
            Print Right(Hex(ProbeDisplay(5,5)),6)
            Print Right(Hex(ProbeDisplay(399,299)),6)
            Flip
            Print Right(Hex(ProbeDisplay(5,5)),6)
            SetBuffer BackBuffer()
            Flip False
            Print Right(Hex(ProbeDisplay(200,150)),6)
            """, null, Probe).Output);

    /// <summary>Review Focus 1: drawing on the front buffer without Flip reaches the window at a pump point.</summary>
    [Fact] public void A_red_Cls_without_Flip_is_presented_at_the_next_Delay()
    {
        var (host, _) = GraphicsRun.Run("ClsColor 255,0,0 : Cls : Delay 100", h => h.CapturePresents = true);
        var (width, height, pixels) = Assert.NotNull(host.LastPresented);
        foreach (var (x, y) in new[] { (0, 0), (width - 1, 0), (width / 2, height / 2), (0, height - 1), (width - 1, height - 1) })
            Assert.Equal(new Color(255, 0, 0), pixels[y * width + x]);
    }

    /// <summary>Changes made only in the display's CPU copy (after a pixel read) are presented at the next pump point too.</summary>
    [Theory]
    [InlineData("Color 255,0,0 : Rect 190,140,20,20")]
    [InlineData("LockBuffer : For y = 140 To 159 : For x = 190 To 209 : WritePixelFast x, y, $FF0000 : Next : Next : UnlockBuffer")]
    [InlineData("WritePixel 200, 150, $FF0000 : For y = 140 To 159 : For x = 190 To 209 : CopyPixelFast 200, 150, FrontBuffer(), x, y : Next : Next")]
    [InlineData("i = CreateImage(20,20) : SetBuffer ImageBuffer(i) : ClsColor 255,0,0 : Cls : SetBuffer FrontBuffer() : DrawBlock i, 190, 140")]
    [InlineData("Color 255,0,0 : Rect 0,0,20,20 : CopyRect 0,0,20,20,190,140")]
    [InlineData("i = CreateImage(4,4) : SetBuffer ImageBuffer(i) : ClsColor 255,0,0 : Cls : SetBuffer FrontBuffer() : r = SaveImage(i, \"bolt-dirty.bmp\") : r = LoadBuffer(FrontBuffer(), \"bolt-dirty.bmp\") : DeleteFile \"bolt-dirty.bmp\"")]
    public void A_change_made_in_the_CPU_copy_is_presented_at_the_next_Delay(string change)
    {
        var (host, _) = GraphicsRun.Run("p = ReadPixel(0, 0)\nDelay 50\n" + change + "\nDelay 100", h => h.CapturePresents = true);
        var (width, height, pixels) = Assert.NotNull(host.LastPresented);
        Assert.Equal(new Color(255, 0, 0), pixels[height / 2 * width + width / 2]);
    }

    [Fact] public void The_window_is_the_display_size_in_logical_pixels_and_the_present_fills_it()
    {
        var (host, output) = GraphicsRun.Run("""
            Print ProbeWindowSize()
            Graphics 320,200,0,2
            ClsColor 0,0,255 : Cls : Flip
            Print ProbeWindowSize()
            """, h => h.CapturePresents = true, Probe);
        var lines = output.Split('\n');
        var scale = float.Parse(lines[0].Split('@')[1], System.Globalization.CultureInfo.InvariantCulture);
        Assert.StartsWith($"{(int)MathF.Round(400 * scale)}x{(int)MathF.Round(300 * scale)}@", lines[0]);
        Assert.StartsWith($"{(int)MathF.Round(320 * scale)}x{(int)MathF.Round(200 * scale)}@", lines[1]);
        var (width, height, pixels) = Assert.NotNull(host.LastPresented);
        Assert.Equal((int)MathF.Round(320 * scale), width);
        Assert.Equal(new Color(0, 0, 255), pixels[(height - 1) * width + width - 1]);
    }

    /// <summary>Review Focus 4, display part: a second Graphics resizes the surface and the old buffer handles die.</summary>
    [Fact] public void A_second_Graphics_gives_a_new_surface_and_old_handles_raise_an_error()
    {
        var e = Assert.Throws<BlitzRuntimeException>(() => GraphicsRun.Run("""
            Graphics 640,480,0,2
            b = BackBuffer()
            Graphics 800,600,0,2
            Print ProbeDisplayWidth()+"x"+ProbeDisplayHeight()
            Print GraphicsWidth()+"x"+GraphicsHeight()
            SetBuffer BackBuffer()
            SetBuffer b
            """, null, Probe));
        Assert.Equal("Buffer does not exist", e.BlitzMessage);
        Assert.Equal(7, e.Position?.Line);
    }

    [Fact] public void Graphics_twice_prints_the_new_size() =>
        Assert.Equal("800x600\n", GraphicsRun.Run("""
            Graphics 640,480,0,2
            Graphics 800,600,0,2
            Print ProbeDisplayWidth()+"x"+ProbeDisplayHeight()
            """, null, Probe).Output);

    [Fact] public void Flip_paces_at_60_Hz()
    {
        var output = GraphicsRun.Run("""
            Flip
            t=MilliSecs()
            For i=1 To 60 : Flip : Next
            Print MilliSecs()-t
            """).Output;
        var ms = int.Parse(output.Trim());
        Assert.InRange(ms, 900, 1200);
    }

    [Fact] public void Flip_False_and_Flip_0_do_not_wait()
    {
        var output = GraphicsRun.Run("""
            t=MilliSecs()
            For i=1 To 60 : Flip False : Flip 0 : Next
            Print MilliSecs()-t
            """).Output;
        Assert.InRange(int.Parse(output.Trim()), 0, 400);
    }

    [Fact] public void VWait_waits_one_tick_whatever_its_argument()
    {
        var output = GraphicsRun.Run("""
            VWait
            t=MilliSecs()
            For i=1 To 30 : VWait 3 : Next
            Print MilliSecs()-t
            """).Output;
        Assert.InRange(int.Parse(output.Trim()), 450, 600);
    }

    [Fact] public void An_injected_close_ends_a_waiting_program_cleanly()
    {
        WindowHost? host = null;
        var closer = new Thread(() =>
        {
            Thread.Sleep(300);
            host!.InjectClose();
        });
        var watch = Stopwatch.StartNew();
        var (ran, output) = GraphicsRun.Run("Print \"waiting\"\nWaitKey()\nPrint \"not reached\"",
            h => { host = h; h.Script.When(HostActivity.WaitKey, _ => closer.Start()); });   // the close comes from another thread
        Assert.Equal("waiting\n", output);
        Assert.Null(ran.OpenWindowForTests);
        Assert.True(watch.ElapsedMilliseconds >= 250, $"Ended after {watch.ElapsedMilliseconds} ms");
    }

    [Fact] public void Closing_the_window_ends_the_program_at_the_next_host_call() =>
        Assert.Equal("1\n2\n", GraphicsRun.Run("Print 1\nProbeClose()\nPrint 2\nPrint 3\nRepeat : Delay 1 : Forever", null, Probe).Output);

    [Fact] public void WaitAtEnd_shows_the_end_and_waits_for_the_window_to_close()
    {
        WindowHost? host = null;
        var closer = new Thread(() =>
        {
            Thread.Sleep(400);
            host!.InjectClose();
        });
        var watch = Stopwatch.StartNew();
        var (ran, _) = GraphicsRun.Run("ClsColor 0,0,80 : Cls", h =>
        {
            host = h;
            h.WaitAtEnd = true;
            h.CapturePresents = true;
            closer.Start();
        });
        Assert.True(watch.ElapsedMilliseconds >= 350, $"Ended after {watch.ElapsedMilliseconds} ms");
        var (_, _, pixels) = Assert.NotNull(ran.LastPresented);
        Assert.Contains(pixels, p => p.R > 128 && p.G > 128);   // the white text on the dark blue display
    }

    [Fact] public void End_skips_the_wait_at_end()
    {
        var watch = Stopwatch.StartNew();
        var (ran, _) = GraphicsRun.Run("Cls : End", h => h.WaitAtEnd = true);
        Assert.Null(ran.OpenWindowForTests);
        Assert.True(watch.ElapsedMilliseconds < 3000);
    }

    [Fact] public void A_runtime_error_closes_the_window_without_waiting()
    {
        WindowHost? host = null;
        var e = Assert.Throws<BlitzRuntimeException>(() => GraphicsRun.Run("RuntimeError \"boom\"", h => { host = h; h.WaitAtEnd = true; }));
        Assert.Equal("boom", e.BlitzMessage);
        Assert.Null(host!.OpenWindowForTests);
    }

    [Fact] public void With_no_host_a_run_opens_and_closes_its_own_window()
    {
        GraphicsRun.OnGpu(() =>
        {
            var options = new BlitzRunOptions { Debug = false };
            BlitzProgram.LoadFromText(GraphicsRun.File, "If GraphicsWidth()<>400 Then RuntimeError \"no window\"\nCls : Flip", options).Run();
        });
    }

    [Fact] public void RequestPause_pauses_a_program_running_in_a_window()
    {
        var debugger = new QuitAtPause();
        BlitzProgram? program = null;
        var pauser = new Thread(() =>
        {
            Thread.Sleep(200);
            program!.RequestPause();
        });
        var output = "";
        GraphicsRun.OnGpu(() =>
        {
            var transcript = new StringWriter { NewLine = "\n" };
            using var host = new WindowHost(new BlitzRunOptions()) { Transcript = transcript, WaitAtEnd = false };
            var options = new BlitzRunOptions { Host = host, Debugger = debugger };
            program = BlitzProgram.LoadFromText(GraphicsRun.File, "Print \"looping\"\nRepeat : Delay 5 : Forever", options);
            pauser.Start();
            program.Run();
            output = transcript.ToString();
        });
        Assert.Equal("looping\n", output);
        Assert.Equal(1, debugger.Pauses);
        program!.RequestPause();   // not running: does nothing
    }

    sealed class QuitAtPause : IBlitzDebugger
    {
        public int Pauses;
        public DebugAction Paused(DebugPause pause)
        {
            Pauses++;
            return DebugAction.Quit;
        }
    }
}
