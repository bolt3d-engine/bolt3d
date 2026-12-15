using Bolt.Ui;

namespace Bolt.Blitz;

/// <summary>Bolt's own commands for an immediate-mode GUI (<see cref="Gui"/>), which Blitz3D does not have. Every frame a
/// program calls GuiBegin, then blocks and controls, then GuiEnd, which draws the GUI into the back buffer, before Flip.
/// Each block command has its end command (GuiPanel ... GuiEndPanel); they must nest, and a wrong or missing end stops the
/// program naming the block. Positions and sizes are GUI units: pixels of a 720-pixel-high picture, so the GUI grows
/// with GraphicsHeight(). The mouse is where MouseX and MouseY say; the GUI never takes the program's input. The run's
/// GUI is in <see cref="GuiState"/>; drawing, layout and input handling are the engine's.</summary>
[BlitzCommands(Extension = true)]
public static class GuiCommands
{
    /// <summary>GuiBegin: starts the GUI's frame, over what the back buffer holds.</summary>
    [BlitzCommand] public static void GuiBegin(BlitzRuntime runtime) => State(runtime).Begin(runtime);

    /// <summary>GuiEnd: ends the GUI's frame and draws it into the back buffer. Every block must be closed.</summary>
    [BlitzCommand] public static void GuiEnd(BlitzRuntime runtime) => State(runtime).End(runtime);

    /// <summary>GuiPanel id$, x, y, w, h [, anchor$] [, class$]: opens a panel, a box of the screen whose contents stack as
    /// a column. anchor$ says which point of the screen x and y measure from (top-left unless given); the right and
    /// bottom anchors measure inward. Close it with GuiEndPanel.</summary>
    [BlitzCommand] public static void GuiPanel(BlitzRuntime runtime, string id, float x, float y, float w, float h,
        string anchor = "top-left", string @class = "")
    {
        var state = State(runtime);
        var gui = state.InFrameOf(runtime);
        if (id.Length == 0)
            throw new BlitzRuntimeException("GuiPanel needs an id");
        var place = anchor.Length == 0 ? Anchor.TopLeft : ParseAnchor(anchor);
        state.Push("GuiPanel", id, gui.Panel(id, x, y, w, h, place, Class(@class)));
    }

    /// <summary>GuiEndPanel: closes the panel GuiPanel opened.</summary>
    [BlitzCommand] public static void GuiEndPanel(BlitzRuntime runtime) => State(runtime).Pop("GuiEndPanel", "GuiPanel");

    /// <summary>GuiRow [class$]: opens a row, whose controls sit side by side. Close it with GuiEndRow.</summary>
    [BlitzCommand] public static void GuiRow(BlitzRuntime runtime, string @class = "")
    {
        var state = State(runtime);
        state.Push("GuiRow", "", state.InFrameOf(runtime).Row(Class(@class)));
    }

    /// <summary>GuiEndRow: closes the row GuiRow opened.</summary>
    [BlitzCommand] public static void GuiEndRow(BlitzRuntime runtime) => State(runtime).Pop("GuiEndRow", "GuiRow");

    /// <summary>GuiColumn [class$]: opens a column, whose controls stack downward. Close it with GuiEndColumn.</summary>
    [BlitzCommand] public static void GuiColumn(BlitzRuntime runtime, string @class = "")
    {
        var state = State(runtime);
        state.Push("GuiColumn", "", state.InFrameOf(runtime).Column(Class(@class)));
    }

    /// <summary>GuiEndColumn: closes the column GuiColumn opened.</summary>
    [BlitzCommand] public static void GuiEndColumn(BlitzRuntime runtime) => State(runtime).Pop("GuiEndColumn", "GuiColumn");

    /// <summary>GuiGrid columns [, class$]: opens a grid of equal columns, filled row by row. Close it with
    /// GuiEndGrid.</summary>
    [BlitzCommand] public static void GuiGrid(BlitzRuntime runtime, int columns, string @class = "")
    {
        var state = State(runtime);
        var gui = state.InFrameOf(runtime);
        if (columns < 1)
            throw new BlitzRuntimeException("GuiGrid needs at least 1 column");
        state.Push("GuiGrid", "", gui.Grid(columns, Class(@class)));
    }

    /// <summary>GuiEndGrid: closes the grid GuiGrid opened.</summary>
    [BlitzCommand] public static void GuiEndGrid(BlitzRuntime runtime) => State(runtime).Pop("GuiEndGrid", "GuiGrid");

    /// <summary>GuiScroll id$, height [, class$]: opens a scroll region, as wide as its container and height high, whose
    /// contents scroll with the wheel or its bar. Close it with GuiEndScroll.</summary>
    [BlitzCommand] public static void GuiScroll(BlitzRuntime runtime, string id, float height, string @class = "")
    {
        var state = State(runtime);
        var gui = state.InFrameOf(runtime);
        if (id.Length == 0)
            throw new BlitzRuntimeException("GuiScroll needs an id");
        state.Push("GuiScroll", id, gui.Scroll(id, height, Class(@class)));
    }

    /// <summary>GuiEndScroll: closes the scroll region GuiScroll opened.</summary>
    [BlitzCommand] public static void GuiEndScroll(BlitzRuntime runtime) => State(runtime).Pop("GuiEndScroll", "GuiScroll");

    /// <summary>An anchor as Blitz programs write it, in any case: <c>"top-left"</c>, <c>"top"</c>, <c>"top-right"</c>,
    /// <c>"left"</c>, <c>"center"</c>, <c>"right"</c>, <c>"bottom-left"</c>, <c>"bottom"</c> or
    /// <c>"bottom-right"</c>.</summary>
    internal static Anchor ParseAnchor(string text) => text.ToLowerInvariant() switch
    {
        "top-left" => Anchor.TopLeft,
        "top" => Anchor.Top,
        "top-right" => Anchor.TopRight,
        "left" => Anchor.Left,
        "center" => Anchor.Center,
        "right" => Anchor.Right,
        "bottom-left" => Anchor.BottomLeft,
        "bottom" => Anchor.Bottom,
        "bottom-right" => Anchor.BottomRight,
        _ => throw new BlitzRuntimeException(
            $"Unknown anchor \"{text}\": use top-left, top, top-right, left, center, right, bottom-left, bottom or bottom-right"),
    };

    /// <summary>The run's GUI state, after the window check: every Gui command needs a window.</summary>
    static GuiState State(BlitzRuntime runtime)
    {
        var state = runtime.State<GuiState>();
        state.Of(runtime);
        return state;
    }

    /// <summary>A class as the engine takes it: none for an empty one.</summary>
    static string? Class(string cls) => cls.Length == 0 ? null : cls;
}
