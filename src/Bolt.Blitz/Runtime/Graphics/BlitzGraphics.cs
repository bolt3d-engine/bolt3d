using System.Diagnostics;

namespace Bolt.Blitz;

/// <summary>The graphics state of one run (gxGraphics plus the globals of bbgraphics.cpp): the display canvas, the current
/// buffer, the drawing colours, the text cursor, the gamma ramp and the images and fonts that Graphics frees. Made by
/// <see cref="BlitzRuntime.Graphics"/> on a host with a window; its members are used by the command classes.
///
/// Drawing: <see cref="DrawInto"/> hands out the host's open <see cref="Frame"/> aimed at a canvas; draw on it straight
/// away (a later present ends that frame). Presenting: <see cref="Present"/> applies the present rule; the host calls it at
/// its pump points and Flip calls it with force.
///
/// Parts: this file holds the state, the registry, drawing and presenting; BlitzGraphics.Blit.cs fills shapes and blits
/// pixels (the one image draw method, copies between canvases); BlitzGraphics.Text.cs draws text and Print's scroll.</summary>
public sealed partial class BlitzGraphics : IDisposable
{
    /// <summary>The least time between two presents made at pump points (the plan's present rule).</summary>
    internal const int PresentIntervalMs = 16;

    readonly BlitzRuntime runtime;
    readonly IDisplayHost host;
    readonly List<int> owned = new();               // handles of images and fonts, freed by Graphics
    readonly ushort[] gamma = new ushort[3 * 256];  // gxGraphics::_gammaRamp: red, green, blue
    readonly Stopwatch sinceStart = Stopwatch.StartNew();
    long lastPresentMs = long.MinValue / 2;
    int presentedVersion;        // the display surface's Version when it was last presented
    BlitzFont? defaultFont, font;
    RenderTarget? scrollSpare;   // the display's size: Print's scroll draws the shifted display here, then swaps
    RenderTarget? lineCopy;      // Input's copy of the line behind the typed text (bbInput p_canvas)
    RenderTarget? copySpare;     // CopyRect within one surface on the GPU goes through here
    bool disposed;

    internal BlitzGraphics(BlitzRuntime runtime, IDisplayHost host)
    {
        this.runtime = runtime;
        this.host = host;
    }

    /// <summary>The display's front buffer, FrontBuffer(). Its surface is the display surface, which the window shows.</summary>
    internal BlitzCanvas Display { get; private set; } = null!;

    /// <summary>The display's back buffer, BackBuffer(): in a window, a second canvas over the same surface as
    /// <see cref="Display"/> (same pixels, its own origin and viewport).</summary>
    internal BlitzCanvas Back { get; private set; } = null!;

    /// <summary>The canvas drawing commands draw on (SetBuffer).</summary>
    internal BlitzCanvas Current { get; private set; } = null!;

    /// <summary>The handle last given to SetBuffer: what GraphicsBuffer() returns.</summary>
    internal int CurrentHandle { get; private set; }

    internal int FrontHandle { get; private set; }
    internal int BackHandle { get; private set; }

    /// <summary>Drawing colour as Color packs it, 0xAARRGGBB with no masking (curr_color); drawing forces alpha 0xFF.</summary>
    internal int Color { get; set; }

    /// <summary>Cls colour, packed as <see cref="Color"/> (curr_clsColor).</summary>
    internal int ClsColor { get; set; }

    /// <summary>The text cursor of Print, Write and Input, in pixels of the display (curs_x, curs_y).</summary>
    internal int CursorX { get; set; }
    internal int CursorY { get; set; }

    /// <summary>The current font (SetFont); the default font after Graphics and FreeFont of the current one.</summary>
    internal BlitzFont Font
    {
        get => font ??= DefaultFont;
        set => font = value;
    }

    /// <summary>The run's default font (gxGraphics def_font), made on first use; Graphics does not free it.</summary>
    internal BlitzFont DefaultFont => defaultFont ??= BlitzFont.CreateDefault();

    /// <summary>True when the display changed since it was last presented: its surface's <see cref="BlitzSurface.Version"/>
    /// (which every change of its pixels moves, on the GPU or the CPU) is not the one last presented, as images detect a
    /// changed frame. A new display is dirty.</summary>
    internal bool IsDirty => Display.Surface.Version != presentedVersion;

    /// <summary>Called first when the display is reopened (Graphics, Graphics3D, EndGraphics) or freed at the end of the
    /// run, while it still exists: what depends on it (the 3D world, Blitz3DState) is freed here, as freeGraphics() calls
    /// blitz3d_close().</summary>
    internal event Action? DisplayClosing;

    /// <summary>Graphics, Graphics3D, EndGraphics and the start of the run: frees every image and font of the run,
    /// (re)opens the display at <paramref name="width"/> x <paramref name="height"/> and resets colours, gamma and the
    /// buffer (bbruntime graphics()). <paramref name="mode"/> is the mode of Graphics (<see cref="IDisplayHost.OpenWindow"/>). With <paramref name="threeD"/> (Graphics3D) the display surface has a depth buffer
    /// and the back buffer is made current, as GRAPHICS_3D does; otherwise the front buffer.</summary>
    internal void Open(int width, int height, int mode, bool threeD = false)
    {
        DisplayClosing?.Invoke();
        host.EndFrame();
        FreeOwned();
        FreeScratch();
        if (Display is not null)
        {
            runtime.Handles.Remove(FrontHandle);
            runtime.Handles.Remove(BackHandle);
            Back.Dispose();
            Display.Dispose();
            Display = Back = null!;
        }
        host.OpenWindow(width, height, mode);
        Display = CreateCanvas(width, height, threeD);
        Back = new BlitzCanvas(Display.Surface, ownsSurface: false);
        FrontHandle = runtime.Handles.Add(Display);
        BackHandle = runtime.Handles.Add(Back);
        for (var k = 0; k < 256; k++)
            gamma[k] = gamma[256 + k] = gamma[512 + k] = (ushort)k;
        ClsColor = 0;
        Color = unchecked((int)0xFFFFFFFF);
        font = null;   // the default font, made when first needed
        SetBuffer(threeD ? BackHandle : FrontHandle);
        presentedVersion = Display.Surface.Version - 1;   // nothing of the new display was presented yet
    }

    /// <summary>A new canvas cleared to opaque black (the colour a new gxCanvas is cleared to); with
    /// <paramref name="depth"/> its target has a depth buffer.</summary>
    internal BlitzCanvas CreateCanvas(int width, int height, bool depth = false)
    {
        var canvas = new BlitzCanvas(width, height, FlushDrawing, depth);
        try
        {
            host.FrameFor(canvas.Target).Clear(Bolt.Color.Black);
        }
        catch
        {
            canvas.Dispose();
            throw;
        }
        return canvas;
    }

    /// <summary>The canvas of a buffer handle; "Buffer does not exist" for anything else.</summary>
    internal BlitzCanvas Canvas(int handle) =>
        runtime.Handles.TryGet<BlitzCanvas>(handle, out var canvas) && !canvas.IsDisposed
            ? canvas
            : throw new BlitzRuntimeException("Buffer does not exist");

    /// <summary>SetBuffer (bbSetBuffer): the current canvas, its origin and viewport reset, the text cursor at (0,0).</summary>
    internal void SetBuffer(int handle)
    {
        var canvas = Canvas(handle);
        Current = canvas;
        CurrentHandle = handle;
        CursorX = CursorY = 0;
        canvas.ResetDrawState();
    }

    /// <summary>The host's open frame, aimed at <paramref name="canvas"/>, with no scissor and alpha blending. Draw on it
    /// at once: it stays valid until the next present, Graphics, or DrawInto of another canvas. Pixels written on the CPU
    /// are uploaded first and the canvas's CPU copy becomes stale (see <see cref="BlitzCanvas"/>). Drawing on the display
    /// moves its version (see <see cref="IsDirty"/>).</summary>
    internal Frame DrawInto(BlitzCanvas canvas)
    {
        canvas.PrepareGpuDraw();
        return host.FrameFor(canvas.Target);
    }

    /// <summary>The host's open frame, for drawing that sets its own target and puts the frame's back (RenderCamera): aimed
    /// at the display, whose pixels and version are not touched. Draw on it at once, as on <see cref="DrawInto"/>'s.</summary>
    internal Frame OpenFrame() => host.FrameFor(Display.Target);

    internal bool IsDisplay(BlitzCanvas canvas) => ReferenceEquals(canvas.Surface, Display.Surface);

    /// <summary>The present rule: with <paramref name="force"/> (Flip) the display is shown now; otherwise only when it
    /// changed and at least <see cref="PresentIntervalMs"/> passed since the last present.</summary>
    internal void Present(bool force)
    {
        var now = sinceStart.ElapsedMilliseconds;
        if (!force && (!IsDirty || now - lastPresentMs < PresentIntervalMs))
            return;
        Display.SyncGpu();
        // Presented with blending off: the display's alpha channel is not meaningful (DrawBlock writes alpha 0 where the
        // image has its mask colour), so a transparent window framebuffer must never be requested without revisiting this.
        host.PresentDisplay(Display.Target);
        presentedVersion = Display.Surface.Version;
        lastPresentMs = now;
    }

    /// <summary>Adds an image or font to the run's handles; Graphics and EndGraphics free it.</summary>
    internal int Register(IDisposable item)
    {
        var handle = runtime.Handles.Add(item);
        owned.Add(handle);
        return handle;
    }

    /// <summary>Removes and disposes a registered item (FreeImage, FreeFont). The open frame first sends what it drew so
    /// far and stops drawing into any canvas, so nothing pending uses the freed textures or targets.</summary>
    internal void Release(int handle)
    {
        if (!owned.Remove(handle) || !runtime.Handles.TryGet<IDisposable>(handle, out var item))
            return;
        runtime.Handles.Remove(handle);
        host.PrepareToFree();
        item.Dispose();
    }

    // Image textures an open GUI frame draws (GuiImage, GuiAnimImage): the GUI draws at GuiEnd, so one freed or replaced
    // before then is disposed only after GuiEnd.
    readonly HashSet<Texture> guiTextures = [];
    readonly List<Texture> retiredGuiTextures = [];

    /// <summary>Keeps <paramref name="texture"/> alive until <see cref="ReleaseGuiTextures"/>: the open GUI frame draws
    /// it at GuiEnd.</summary>
    internal void HoldForGui(Texture texture) => guiTextures.Add(texture);

    /// <summary>Disposes an image's texture that is no longer used, or, when the open GUI frame still draws it, keeps it
    /// until <see cref="ReleaseGuiTextures"/>.</summary>
    internal void RetireTexture(Texture? texture)
    {
        if (texture is null)
            return;
        if (guiTextures.Contains(texture))
            retiredGuiTextures.Add(texture);
        else
            texture.Dispose();
    }

    /// <summary>After GuiEnd (and at the end of the graphics): the GUI frame no longer draws its textures; those freed
    /// meanwhile are disposed now.</summary>
    internal void ReleaseGuiTextures()
    {
        guiTextures.Clear();
        if (retiredGuiTextures.Count > 0)
            host.PrepareToFree();   // the GUI's quads may still be pending
        foreach (var texture in retiredGuiTextures)
            texture.Dispose();
        retiredGuiTextures.Clear();
    }

    void FreeOwned()
    {
        foreach (var handle in owned.ToList())
            Release(handle);
        owned.Clear();
    }

    /// <summary>SetGamma (gxGraphics::setGamma): stores the ramp entry as a 16-bit value; it has no visible effect.</summary>
    internal void SetGamma(int red, int green, int blue, float destRed, float destGreen, float destBlue)
    {
        gamma[red & 255] = (ushort)(Math.Clamp(destRed, 0f, 255f) * 257f);
        gamma[256 + (green & 255)] = (ushort)(Math.Clamp(destGreen, 0f, 255f) * 257f);
        gamma[512 + (blue & 255)] = (ushort)(Math.Clamp(destBlue, 0f, 255f) * 257f);
    }

    /// <summary>GammaRed, GammaGreen, GammaBlue: a ramp entry back as a float (gxGraphics::getGamma).</summary>
    internal float Gamma(int channel, int index) => gamma[channel * 256 + (index & 255)] / 257.0f;

    /// <summary>Frees the display and every image and font; the window belongs to the host.</summary>
    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        try
        {
            DisplayClosing?.Invoke();
        }
        finally
        {
            // The 2D resources are freed even when a hook failed; the hook's exception is raised afterwards.
            host.EndFrame();
            FreeOwned();
            ReleaseGuiTextures();
            FreeScratch();
            Back?.Dispose();
            Display?.Dispose();
            defaultFont?.Dispose();
        }
    }

    /// <summary>Frees the text scratch targets; the open frame first sends what it drew (a pending quad may sample them).</summary>
    void FreeScratch()
    {
        if (scrollSpare is not null || lineCopy is not null || copySpare is not null)
            host.PrepareToFree();
        scrollSpare?.Dispose();
        lineCopy?.Dispose();
        copySpare?.Dispose();
        scrollSpare = lineCopy = copySpare = null;
    }

    // ----- images -----

    /// <summary>AutoMidHandle: images made from now on get a mid handle. Set at the start of the run only; Graphics keeps it.</summary>
    internal bool AutoMidHandle { get; set; }

    /// <summary>Gives an image frame's canvas a buffer handle (ImageBuffer).</summary>
    internal int AddBuffer(BlitzCanvas canvas) => runtime.Handles.Add(canvas);

    /// <summary>Forgets a buffer handle of a freed image frame; SetBuffer of it then raises "Buffer does not exist".</summary>
    internal void ForgetBuffer(int handle) => runtime.Handles.Remove(handle);

    /// <summary>Sends the open frame's pending drawing to the GPU, before a texture it may sample changes.</summary>
    internal void FlushDrawing() => host.FlushFrame();

    /// <summary>Sends the open frame's pending drawing and stops drawing into any canvas, before textures or render
    /// targets it may use are freed.</summary>
    internal void PrepareToFree() => host.PrepareToFree();

    /// <summary>TFormFilter: transforms sample bilinear (on, the default from the start of the run; Graphics keeps it) or
    /// nearest.</summary>
    internal bool TFormFilter { get; set; } = true;
}
