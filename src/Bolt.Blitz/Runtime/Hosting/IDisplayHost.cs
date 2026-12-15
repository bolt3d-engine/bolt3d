namespace Bolt.Blitz;

/// <summary>A host with a display: what the run, <see cref="BlitzGraphics"/> and the graphics commands need from a host
/// that shows the program in a window. <see cref="WindowHost"/> is the one there is; a host without this interface has
/// no graphics ("This command needs a window"). All members are called on the program's thread.</summary>
internal interface IDisplayHost
{
    /// <summary>The start of a run, just before the program's first statement: opens the default display.</summary>
    void RunStarting(BlitzRuntime run);

    /// <summary>Called by Run before <see cref="IBlitzHost.ProgramEnded"/>: whether the run failed with an error, and the
    /// Blitz error when it was one (null for a failure of Bolt's own).</summary>
    void RunFinishing(bool runFailed, BlitzRuntimeException? error);

    /// <summary>Opens the window, or resizes the open one, for a display of this many logical pixels; <paramref name="mode"/>
    /// is the mode of Graphics (1 asks for the whole screen).</summary>
    void OpenWindow(int width, int height, int mode);

    /// <summary>The program pauses in the debugger: its window must not hide the debugger.</summary>
    void Pausing();

    /// <summary>The open frame, begun if none is, drawing into <paramref name="target"/> (null: the window).</summary>
    Frame FrameFor(RenderTarget? target);

    /// <summary>Ends the open frame, if any.</summary>
    void EndFrame();

    /// <summary>Sends the open frame's pending drawing to the GPU (before a texture it samples is changed).</summary>
    void FlushFrame();

    /// <summary>Before a texture or render target is freed while the frame stays open: sends pending drawing and aims the
    /// frame away from any render target.</summary>
    void PrepareToFree();

    /// <summary>Shows the display surface in the window and ends the frame.</summary>
    void PresentDisplay(RenderTarget display);

    /// <summary>A pump point (presents by the present rule, handles window events, ends the program when closed).</summary>
    void Pump();

    /// <summary>Waits for the next tick of the pace clock (Flip, VWait).</summary>
    void WaitForTick();

    /// <summary>Flip starts, before it waits and presents: the GUI's gathered input of a frame without GuiBegin is
    /// dropped (see <see cref="HostInputFeed.GuiFlipped"/>).</summary>
    void FlipStarting();

    /// <summary>Flip presented a frame (counting frames for the run control).</summary>
    void Flipped();

    /// <summary>True when presenting waits for the monitor, so Flip need not wait on the clock.</summary>
    bool FlipFollowsMonitor { get; }
}
