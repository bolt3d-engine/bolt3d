namespace Bolt.Blitz.SmokeTests;

/// <summary>Fullscreen: Graphics' mode 1, the run's options and Alt+Enter. A small window stands in for the screen
/// (<see cref="WindowHost.ScreenForTests"/>), so nothing here covers the desktop except the last test, which is asked for
/// with BOLT_FULLSCREEN_TESTS=1.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class FullscreenTests
{
    static readonly Type Probe = typeof(DisplayProbe), Screen = typeof(FullscreenProbe);
    const int ScreenW = 900, ScreenH = 400;   // wider than 4:3: a 4:3 picture is 533 wide, from 183 to 715

    static readonly Color Red = new(255, 0, 0), Black = new(0, 0, 0);

    static (WindowHost Host, string Output) Run(string source, FullscreenChoice choice = FullscreenChoice.Program, Action<WindowHost>? setup = null) =>
        GraphicsRun.RunWith(source, o => { o.Fullscreen = choice; o.Commands.Add(Probe); o.Commands.Add(Screen); },
            h => { h.ScreenForTests = (ScreenW, ScreenH); h.CapturePresents = true; setup?.Invoke(h); });

    static Color At((int Width, int Height, Color[] Pixels)? picture, int x, int y)
    {
        var (width, _, pixels) = Assert.NotNull(picture);
        return pixels[y * width + x];
    }

    [Fact] public void Mode_1_covers_the_screen_and_the_program_keeps_its_own_size()
    {
        var (host, output) = Run("""
            Print ProbeFullscreen()
            Graphics 320,240,0,1
            ClsColor 255,0,0 : Cls : Flip
            WritePixel 319,239,$FF00FF00 : Flip
            Print ProbeFullscreen()+" "+GraphicsWidth()+"x"+GraphicsHeight()
            Print Hex(ReadPixel(319,239))
            Cls : Flip
            """);
        Assert.Equal("0\n1 320x240\nFF00FF00\n", output);
        Assert.Equal((ScreenW, ScreenH), (host.LastPresented!.Value.Width, host.LastPresented!.Value.Height));
        Assert.Equal(Black, At(host.LastPresented, 0, 200));
        Assert.Equal(Black, At(host.LastPresented, 182, 200));
        Assert.Equal(Red, At(host.LastPresented, 183, 0));
        Assert.Equal(Red, At(host.LastPresented, 715, 399));
        Assert.Equal(Black, At(host.LastPresented, 716, 200));
        Assert.Equal(Black, At(host.LastPresented, 899, 399));
    }

    [Fact] public void A_3D_picture_is_drawn_between_the_black_too()
    {
        var (host, _) = Run("""
            Graphics3D 320,240,0,1
            cam = CreateCamera() : CameraClsColor cam,255,0,0
            RenderWorld : Flip
            """);
        Assert.Equal(Black, At(host.LastPresented, 100, 200));
        Assert.Equal(Red, At(host.LastPresented, 450, 200));
    }

    [Theory]
    [InlineData(0)] [InlineData(2)] [InlineData(3)] [InlineData(6)] [InlineData(7)]
    public void Other_modes_and_EndGraphics_go_back_to_a_window_of_the_programs_size(int mode)
    {
        var (_, output) = Run($"""
            Graphics 320,240,0,1
            Print ProbeFullscreen()
            Graphics 320,240,0,{mode}
            Print ProbeFullscreen()+" "+ProbeLogicalWidth()
            Graphics 320,240,0,1
            EndGraphics
            Print ProbeFullscreen()+" "+ProbeLogicalWidth()
            """);
        Assert.Equal("1\n0 320\n0 400\n", output);
    }

    [Fact] public void The_options_overrule_the_mode()
    {
        const string source = "Graphics 320,240,0,2\nPrint ProbeFullscreen()\nGraphics 320,240,0,1\nPrint ProbeFullscreen()";
        Assert.Equal("1\n1\n", Run(source, FullscreenChoice.Always).Output);
        Assert.Equal("0\n0\n", Run(source, FullscreenChoice.Never).Output);
    }

    [Fact] public void The_mouse_reads_in_the_programs_pixels_and_stops_at_its_edges()
    {
        var (_, output) = Run("""
            Graphics 320,240,0,1
            Print ProbeMouseAt(183,0)
            Print ProbeMouseAt(715,399)
            Print ProbeMouseAt(449,200)
            """);
        Assert.Equal("0,0\n319,239\n159,120\n", output);
    }

    const string EnterLoop = """
        Graphics 320,240,0,2
        ClsColor 255,0,0 : Cls : Flip
        Print ProbeFullscreen()
        ProbeKey 56,1 : ProbeKey 28,1 : ProbeKey 28,0 : ProbeKey 56,0
        Delay 60
        Print ProbeFullscreen()+" "+KeyHit(28)+" "+KeyHit(56)+" "+Hex(ReadPixel(300,200))
        ProbeKey 56,1 : ProbeKey 156,1 : ProbeKey 156,0 : ProbeKey 56,0
        Delay 60
        Print ProbeFullscreen()+" "+ProbeLogicalWidth()
        ProbeKey 28,1 : ProbeKey 28,0
        Delay 60
        Print ProbeFullscreen()+" "+KeyHit(28)
        """;

    [Fact] public void Alt_Enter_switches_there_and_back_without_losing_the_picture_and_the_program_sees_no_Enter() =>
        Assert.Equal("0\n1 0 1 FFFF0000\n0 320\n0 1\n", Run(EnterLoop).Output);

    [Fact] public void With_Never_Alt_Enter_is_an_ordinary_key() =>
        Assert.Equal("0\n0 1 1 FFFF0000\n0 320\n0 1\n", Run(EnterLoop, FullscreenChoice.Never).Output);

    sealed class Looking(Func<bool> fullscreen) : IBlitzDebugger
    {
        public List<bool> Seen { get; } = [];
        public DebugAction Paused(DebugPause pause) { Seen.Add(fullscreen()); return DebugAction.Continue; }
    }

    [Fact] public void A_debugger_pause_goes_back_to_the_window_first()
    {
        Looking? debugger = null;
        WindowHost? host = null;
        var (_, output) = GraphicsRun.RunWith("""
            Graphics 320,240,0,1
            Print ProbeFullscreen()
            Stop
            Print ProbeFullscreen()
            """, o =>
            {
                o.Fullscreen = FullscreenChoice.Program;
                o.Commands.Add(Screen);
                o.Debugger = debugger = new Looking(() => host!.InFullscreen);
            }, h => { host = h; h.ScreenForTests = (ScreenW, ScreenH); });
        Assert.Equal("1\n0\n", output);
        Assert.Equal([false], debugger!.Seen);
    }

    [Fact] public void An_error_in_fullscreen_closes_the_window()
    {
        WindowHost? host = null;
        Assert.Throws<BlitzRuntimeException>(() => Run("Graphics 320,240,0,1\nCls : Flip\nRuntimeError \"stop\"", setup: h => host = h));
        Assert.Null(host!.OpenWindowForTests);
        Assert.False(host.InFullscreen);
    }

    /// <summary>The real screen: covered without changing its mode, left again. Passes without checking when no monitor is awake.</summary>
    [FullscreenFact] public void The_real_screen_is_covered_and_left_again()
    {
        var (host, output) = GraphicsRun.RunWith("""
            If ProbeMonitor() = "" Then End
            desktop$ = ProbeMonitor()+" "+ProbeScale()
            Graphics3D 640,480,0,1
            cam = CreateCamera() : CameraClsColor cam,255,0,0
            For i=1 To 30 : RenderWorld : Flip : Next
            Print ProbeFullscreen()+" "+ProbeCoversMonitor()
            Print (ProbeMonitor()+" "+ProbeScale() = desktop)
            Graphics 640,480,0,2
            For i=1 To 10 : Cls : Flip : Next
            Print ProbeFullscreen()+" "+ProbeLogicalWidth()
            Graphics 640,480,0,1
            ClsColor 0,0,255
            For i=1 To 10 : Cls : Flip : Next
            """, o => { o.Fullscreen = FullscreenChoice.Program; o.Commands.Add(Probe); o.Commands.Add(Screen); }, h => h.CapturePresents = true);
        if (output.Length == 0) return;
        Assert.Equal("1 1\n1\n0 640\n", output);
        var (width, height, _) = host.LastPresented!.Value;
        Assert.Equal(new Color(0, 0, 255), At(host.LastPresented, width / 2, height / 2));
        if (width * 3 > height * 4) Assert.Equal(Black, At(host.LastPresented, 0, height / 2));
    }
}

/// <summary>A fact that covers the desktop for a moment: it runs only when BOLT_FULLSCREEN_TESTS=1.</summary>
public sealed class FullscreenFactAttribute : FactAttribute
{
    public FullscreenFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("BOLT_FULLSCREEN_TESTS") != "1")
            Skip = "covers the whole screen for a moment: set BOLT_FULLSCREEN_TESTS=1 to run";
    }
}

/// <summary>Commands that look at fullscreen from a test program.</summary>
public static class FullscreenProbe
{
    static WindowHost Host(BlitzRuntime runtime) => (WindowHost)runtime.Host;

    [BlitzCommand] public static int ProbeFullscreen(BlitzRuntime runtime) => Host(runtime).InFullscreen ? 1 : 0;

    /// <summary>The window's width in logical pixels.</summary>
    [BlitzCommand] public static int ProbeLogicalWidth(BlitzRuntime runtime)
    {
        var window = Host(runtime).OpenWindowForTests!;
        return (int)MathF.Round(window.Width / window.ContentScale);
    }

    /// <summary>What MouseX and MouseY give with the pointer at a position of the window.</summary>
    [BlitzCommand] public static string ProbeMouseAt(BlitzRuntime runtime, int x, int y)
    {
        var host = Host(runtime);
        var (dx, dy) = host.DisplayPositionForTests(x, y);
        host.InjectMouseMove(dx, dy);
        return $"{host.MouseX},{host.MouseY}";
    }

    [BlitzCommand] public static void ProbeKey(BlitzRuntime runtime, int scancode, int down) => Host(runtime).InjectKey(scancode, down != 0);

    /// <summary>The monitor's size and refresh rate now; "" while none is awake.</summary>
    [BlitzCommand] public static string ProbeMonitor(BlitzRuntime runtime) =>
        Host(runtime).OpenWindowForTests!.MonitorArea() is var (_, _, width, height, rate, _) ? $"{width}x{height}@{rate}" : "";

    /// <summary>1 when the window's client area is the monitor's, at the desktop's own scale.</summary>
    [BlitzCommand] public static int ProbeCoversMonitor(BlitzRuntime runtime)
    {
        var window = Host(runtime).OpenWindowForTests!;
        var (position, size, _) = window.Placement();
        var (x, y, width, height, _, _) = window.MonitorArea()!.Value;
        return (!window.CanBePlaced || position == (x, y)) && size == (width, height) ? 1 : 0;
    }

    [BlitzCommand] public static float ProbeScale(BlitzRuntime runtime) => Host(runtime).OpenWindowForTests!.ContentScale;
}
