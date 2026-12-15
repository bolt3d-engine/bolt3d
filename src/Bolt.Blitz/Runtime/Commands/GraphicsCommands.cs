namespace Bolt.Blitz;

/// <summary>The graphics modes a run has listed with CountGfxModes or CountGfxModes3D (bbgraphics.cpp gfx_modes), which
/// GfxModeWidth and the like read.</summary>
internal sealed class GfxModeState
{
    public List<(int Width, int Height, int Depth)> Listed { get; } = new();
}

/// <summary>The display, buffer, frame and mode commands of bbgraphics.cpp. Mode 1 covers the screen,
/// the others are windows (<see cref="FullscreenChoice"/>); one surface is both the front and the back buffer in all of
/// them (gxRuntime::openWindowedGraphics), so Flip presents and paces and copies nothing.
/// Values confirmed on Blitz3D 1.98 where noted in the tests (Bolt.Blitz.SmokeTests DisplayTests).</summary>
[BlitzCommands]
public static class GraphicsCommands
{
    /// <summary>The display modes every driver reports: fixed, sorted by width, height, depth (as DirectDraw lists them).</summary>
    internal static readonly IReadOnlyList<(int Width, int Height, int Depth)> Modes =
        new (int Width, int Height)[] { (640, 480), (800, 600), (1024, 768), (1280, 720), (1920, 1080) }
            .SelectMany(size => new[] { 16, 32 }.Select(depth => (size.Width, size.Height, depth)))
            .ToList();

    const string DriverName = "Primary Display Driver";
    const int Depth = 32;                       // the desktop depth GraphicsDepth reports
    const int VideoMemory = 256 * 1024 * 1024;  // TotalVidMem and AvailVidMem: fixed
    const int MaxSize = 16384;

    static BlitzGraphics G(BlitzRuntime runtime) => runtime.Graphics;

    // ----- opening the display -----

    [BlitzCommand] public static void Graphics(BlitzRuntime runtime, int width, int height, int depth = 0, int mode = 0)
    {
        if (mode is not (0 or 1 or 2 or 3 or 6 or 7))
            throw new BlitzRuntimeException("Illegal Graphics mode");
        Open(runtime, width, height, mode);
    }

    /// <summary>Graphics3D (bbGraphics3D): opens the display as Graphics does, with a depth buffer and the back buffer
    /// current, then creates the run's 3D world (blitz3d_open). Graphics, Graphics3D and EndGraphics free the world first.</summary>
    [BlitzCommand] public static void Graphics3D(BlitzRuntime runtime, int width, int height, int depth = 0, int mode = 0)
    {
        if (mode is not (0 or 1 or 2 or 3 or 6 or 7))
            throw new BlitzRuntimeException("Illegal Graphics3D mode");
        Open(runtime, width, height, mode, threeD: true);
    }

    [BlitzCommand] public static void EndGraphics(BlitzRuntime runtime) => Open(runtime, 400, 300, FullscreenChoices.WindowMode);

    /// <summary>graphics(): frees images and fonts (and the 3D world), reopens the display and resets the drawing state,
    /// creates the 3D world for Graphics3D, then checks the window.</summary>
    static void Open(BlitzRuntime runtime, int width, int height, int mode, bool threeD = false)
    {
        if (!DisplayFits(width, height, MaxSize))
            throw new BlitzRuntimeException("Unable to set graphics mode");
        var graphics = G(runtime);
        if (!DisplayFits(width, height, Texture.MaxSize))
            throw new BlitzRuntimeException("Unable to set graphics mode");
        try
        {
            graphics.Open(width, height, mode, threeD);
        }
        catch (OutOfMemoryException e)   // sizes are checked above; anything else is a bug and must show as one
        {
            throw new BlitzRuntimeException("Unable to set graphics mode", e);
        }
        if (threeD)
            Blitz3DState.Of(runtime).Open();
        Host(runtime).Pump();
    }

    /// <summary>Whether a display of width x height can be opened: both sides from 1 to 16384, and no larger than the
    /// largest texture of the GPU (<paramref name="gpuMax"/>, <see cref="Texture.MaxSize"/>), since the display is one
    /// render target.</summary>
    internal static bool DisplayFits(int width, int height, int gpuMax)
    {
        var max = Math.Min(MaxSize, gpuMax);
        return width >= 1 && height >= 1 && width <= max && height <= max;
    }

    static IDisplayHost Host(BlitzRuntime runtime) => (IDisplayHost)runtime.Host;   // runtime.Graphics exists only on one

    [BlitzCommand] public static int GraphicsWidth(BlitzRuntime runtime) => G(runtime).Display.Width;
    [BlitzCommand] public static int GraphicsHeight(BlitzRuntime runtime) => G(runtime).Display.Height;
    [BlitzCommand] public static int GraphicsDepth(BlitzRuntime runtime) { G(runtime); return Depth; }
    [BlitzCommand] public static int GraphicsLost(BlitzRuntime runtime) { G(runtime); return 0; }

    // ----- buffers -----

    [BlitzCommand] public static int FrontBuffer(BlitzRuntime runtime) => G(runtime).FrontHandle;
    [BlitzCommand] public static int BackBuffer(BlitzRuntime runtime) => G(runtime).BackHandle;
    [BlitzCommand] public static int GraphicsBuffer(BlitzRuntime runtime) => G(runtime).CurrentHandle;
    [BlitzCommand] public static void SetBuffer(BlitzRuntime runtime, int buffer) => G(runtime).SetBuffer(buffer);

    /// <summary>BufferDirty: a surface-lost backup in DirectDraw; nothing to do here beyond checking the handle.</summary>
    [BlitzCommand] public static void BufferDirty(BlitzRuntime runtime, int buffer) => G(runtime).Canvas(buffer);

    // ----- frames -----

    /// <summary>Flip: waits for the next tick unless vwait is 0, then presents the display (gxRuntime::flip, windowed),
    /// then saves the preferences if one changed (Bolt's own, <see cref="PreferencesCommands"/>). A GUI frame still open
    /// (GuiBegin without GuiEnd, <see cref="GuiCommands"/>) stops the program instead of showing a frame without it.</summary>
    [BlitzCommand] public static void Flip(BlitzRuntime runtime, int vwait = 1)
    {
        var graphics = G(runtime);
        if (runtime.HasState<GuiState>())                   // only a run that used the GUI
        {
            var gui = runtime.State<GuiState>();
            gui.CheckNoFrame();
            gui.Flipped();
        }
        var host = Host(runtime);
        host.FlipStarting();
        if (vwait != 0 && !host.FlipFollowsMonitor)
            host.WaitForTick();
        graphics.Present(force: true);
        if (runtime.HasState<PreferencesState>())          // only a run that used preferences
            runtime.State<PreferencesState>().SaveIfChanged(runtime);
        host.Flipped();
        host.Pump();
    }

    /// <summary>VWait: one tick whatever the argument (bbVWait ignores it), then a pump point.</summary>
    [BlitzCommand] public static void VWait(BlitzRuntime runtime, int frames = 1)
    {
        G(runtime);
        var host = Host(runtime);
        host.WaitForTick();
        host.Pump();
    }

    [BlitzCommand] public static int ScanLine(BlitzRuntime runtime) { G(runtime); return 0; }

    // ----- colours and Cls -----

    /// <summary>Cls: fills the viewport with the cls colour; the origin does not apply (gxCanvas::cls).</summary>
    [BlitzCommand] public static void Cls(BlitzRuntime runtime)
    {
        var graphics = G(runtime);
        var canvas = graphics.Current;
        var viewport = canvas.Viewport;
        if (viewport.IsEmpty)
            return;
        graphics.Runs.Add(new RasterRect(viewport.Left, viewport.Top, viewport.Width, viewport.Height));
        graphics.Fill(canvas, graphics.Runs, graphics.ClsColor);
    }

    [BlitzCommand] public static void ClsColor(BlitzRuntime runtime, int red, int green, int blue) =>
        G(runtime).ClsColor = (red << 16) | (green << 8) | blue;

    [BlitzCommand] public static void Color(BlitzRuntime runtime, int red, int green, int blue) =>
        G(runtime).Color = (red << 16) | (green << 8) | blue;

    [BlitzCommand] public static int ColorRed(BlitzRuntime runtime) => (G(runtime).Color >> 16) & 0xFF;
    [BlitzCommand] public static int ColorGreen(BlitzRuntime runtime) => (G(runtime).Color >> 8) & 0xFF;
    [BlitzCommand] public static int ColorBlue(BlitzRuntime runtime) => G(runtime).Color & 0xFF;

    /// <summary>A packed Blitz colour as an engine colour with alpha 0xFF (gxCanvas::setColor ORs 0xff000000).</summary>
    internal static Bolt.Color Opaque(int rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    // ----- gamma: the ramp is kept, it changes nothing on screen (in Blitz3D only fullscreen applied it) -----

    [BlitzCommand] public static void SetGamma(BlitzRuntime runtime, int src_red, int src_green, int src_blue,
        float dest_red, float dest_green, float dest_blue) =>
        G(runtime).SetGamma(src_red, src_green, src_blue, dest_red, dest_green, dest_blue);

    [BlitzCommand] public static void UpdateGamma(BlitzRuntime runtime, int calibrate = 0) => G(runtime);
    [BlitzCommand] public static float GammaRed(BlitzRuntime runtime, int red) => G(runtime).Gamma(0, red);
    [BlitzCommand] public static float GammaGreen(BlitzRuntime runtime, int green) => G(runtime).Gamma(1, green);
    [BlitzCommand] public static float GammaBlue(BlitzRuntime runtime, int blue) => G(runtime).Gamma(2, blue);

    [BlitzCommand] public static int TotalVidMem(BlitzRuntime runtime) { G(runtime); return VideoMemory; }
    [BlitzCommand] public static int AvailVidMem(BlitzRuntime runtime) { G(runtime); return VideoMemory; }

    // ----- drivers and modes: one driver, a fixed list of modes, all 3D capable, windowed 3D available -----

    static void CheckDriver(int driver)
    {
        if (driver != 1)
            throw new BlitzRuntimeException("Illegal graphics driver index");
    }

    static (int Width, int Height, int Depth) Listed(BlitzRuntime runtime, int mode)
    {
        var listed = runtime.State<GfxModeState>().Listed;
        return mode >= 1 && mode <= listed.Count ? listed[mode - 1] : throw new BlitzRuntimeException("Illegal graphics mode index");
    }

    static int List(BlitzRuntime runtime)
    {
        var listed = runtime.State<GfxModeState>().Listed;
        listed.Clear();
        listed.AddRange(Modes);
        return listed.Count;
    }

    [BlitzCommand] public static int CountGfxDrivers() => 1;

    [BlitzCommand] public static string GfxDriverName(int driver)
    {
        CheckDriver(driver);
        return DriverName;
    }

    [BlitzCommand] public static void SetGfxDriver(BlitzRuntime runtime, int driver)
    {
        CheckDriver(driver);
        runtime.State<GfxModeState>().Listed.Clear();
    }

    [BlitzCommand] public static int CountGfxModes(BlitzRuntime runtime) => List(runtime);
    [BlitzCommand] public static int GfxModeWidth(BlitzRuntime runtime, int mode) => Listed(runtime, mode).Width;
    [BlitzCommand] public static int GfxModeHeight(BlitzRuntime runtime, int mode) => Listed(runtime, mode).Height;
    [BlitzCommand] public static int GfxModeDepth(BlitzRuntime runtime, int mode) => Listed(runtime, mode).Depth;
    [BlitzCommand] public static int GfxModeExists(int width, int height, int depth) => Modes.Contains((width, height, depth)) ? 1 : 0;

    [BlitzCommand] public static int Windowed3D() => 1;

    [BlitzCommand] public static int GfxDriver3D(int driver)
    {
        CheckDriver(driver);
        return 1;
    }

    [BlitzCommand] public static int CountGfxModes3D(BlitzRuntime runtime) => List(runtime);

    [BlitzCommand] public static int GfxMode3D(BlitzRuntime runtime, int mode)
    {
        Listed(runtime, mode);
        return 1;
    }

    [BlitzCommand] public static int GfxMode3DExists(int width, int height, int depth) => GfxModeExists(width, height, depth);
}
