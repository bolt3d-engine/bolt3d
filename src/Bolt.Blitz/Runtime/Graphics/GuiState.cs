using Bolt.Ui;

namespace Bolt.Blitz;

/// <summary>The run's GUI (<see cref="GuiCommands"/>): one <see cref="Gui"/>, made on the first Gui command, whether a
/// GUI frame is open (GuiBegin without GuiEnd yet), and the blocks open in it, innermost last. The stack is checked
/// here, so a wrong or missing end command stops the program with a Blitz error naming the block, before the engine
/// sees it.</summary>
internal sealed class GuiState : IDisposable
{
    static readonly IReadOnlySet<Key> noKeys = new HashSet<Key>();
    static readonly IReadOnlySet<GamepadButton> noPadButtons = new HashSet<GamepadButton>();

    readonly List<(string Kind, string Id, IDisposable Scope)> blocks = [];
    Gui? gui;
    bool begunThisFrame, begunLastFrame;   // a GuiBegin since the last Flip, and between the two Flips before it

    /// <summary>True between GuiBegin and GuiEnd.</summary>
    public bool InFrame { get; private set; }

    /// <summary>The run's GUI, made on the first call. Without a window it throws Bolt's usual "This command needs a
    /// window".</summary>
    public Gui Of(BlitzRuntime runtime)
    {
        _ = runtime.Graphics;
        return gui ??= new Gui();
    }

    /// <summary>The run's GUI for a control or a block: only inside a GUI frame.</summary>
    public Gui InFrameOf(BlitzRuntime runtime)
    {
        var current = Of(runtime);
        if (!InFrame)
            throw new BlitzRuntimeException("Gui commands need GuiBegin first");
        return current;
    }

    /// <summary>GuiBegin: reads the host's input for this frame (program pixels), then starts the GUI's frame on the
    /// back buffer, over what is drawn there (a 3D program's RenderWorld included). Input is read first: it is a pump
    /// point, which may present. A GUI that has just appeared (no GuiBegin in this frame or the one before it; the first
    /// of the run too) takes no edges, only what is held: the Escape that opened a pause menu is not its Back, and the
    /// click that opened it presses nothing under the pointer.</summary>
    public void Begin(BlitzRuntime runtime)
    {
        var current = Of(runtime);
        CheckNoFrame();
        var input = runtime.Host.ReadGuiInput();
        if (!begunThisFrame && !begunLastFrame)
            input = input with
            {
                PointerPressed = false,
                PointerReleased = false,
                Wheel = 0,
                Typed = "",
                KeysPressed = noKeys,
                PadPressed = noPadButtons,
            };
        begunThisFrame = true;
        var graphics = runtime.Graphics;
        current.Begin(graphics.DrawInto(graphics.Back), input);
        InFrame = true;
    }

    /// <summary>GuiEnd: every block must be closed; then the GUI's frame ends and the GUI is drawn into the back buffer.
    /// The host's frame is aimed at the back buffer again first: the program may have drawn elsewhere (into an image)
    /// since GuiBegin, or a pump point may have presented, which ends the window's frame (the window's one frame object
    /// is begun again).</summary>
    public void End(BlitzRuntime runtime)
    {
        var current = Of(runtime);
        if (!InFrame)
            throw new BlitzRuntimeException("GuiEnd without GuiBegin");
        if (blocks.Count > 0)
            throw new BlitzRuntimeException($"{Describe(blocks[^1])} is not closed");
        InFrame = false;
        var graphics = runtime.Graphics;
        graphics.DrawInto(graphics.Back);
        try
        {
            current.End();
        }
        catch (InvalidOperationException e)   // a theme image that cannot be loaded names its key and path
        {
            throw new BlitzRuntimeException(e.Message, e);
        }
    }

    /// <summary>At Flip (after <see cref="CheckNoFrame"/>): a new frame starts.</summary>
    public void Flipped()
    {
        begunLastFrame = begunThisFrame;
        begunThisFrame = false;
    }

    /// <summary>Stops the program when a GUI frame is open (Flip, a second GuiBegin).</summary>
    public void CheckNoFrame()
    {
        if (InFrame)
            throw new BlitzRuntimeException("GuiBegin without GuiEnd");
    }

    /// <summary>Notes a block just opened: its command (<c>GuiPanel</c>), its id (empty for a block without one) and the
    /// engine's scope, which <see cref="Pop"/> disposes.</summary>
    public void Push(string kind, string id, IDisposable scope) => blocks.Add((kind, id, scope));

    /// <summary>Closes the innermost block, which must be a <paramref name="kind"/>; else the program stops naming the
    /// block that is open, or saying none is.</summary>
    public void Pop(string endCommand, string kind)
    {
        if (blocks.Count == 0)
            throw new BlitzRuntimeException($"{endCommand} without {kind}");
        var top = blocks[^1];
        if (top.Kind != kind)
            throw new BlitzRuntimeException($"{endCommand}, but {Describe(top)} is open");
        blocks.RemoveAt(blocks.Count - 1);
        top.Scope.Dispose();
    }

    static string Describe((string Kind, string Id, IDisposable Scope) block) =>
        block.Id.Length == 0 ? block.Kind : $"{block.Kind} \"{block.Id}\"";

    /// <summary>At the end of the run: forgets the GUI.</summary>
    public void Dispose()
    {
        blocks.Clear();
        InFrame = false;
        gui = null;
    }
}
