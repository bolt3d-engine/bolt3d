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

    // ----- controls -----

    /// <summary>GuiLabel text$ [, class$]: a line of text (classes <c>title</c> and <c>muted</c> are built in).</summary>
    [BlitzCommand] public static void GuiLabel(BlitzRuntime runtime, string text, string @class = "") =>
        Frame(runtime).Label(text, Class(@class));

    /// <summary>GuiButton(text$ [, class$]): a button; 1 on the frame it is clicked (or pressed with Enter, Space or the
    /// gamepad's A while it has the focus), else 0. Classes <c>primary</c> and <c>danger</c> are built in.</summary>
    [BlitzCommand] public static int GuiButton(BlitzRuntime runtime, string text, string @class = "") =>
        Frame(runtime).Button(text, Class(@class)) ? 1 : 0;

    /// <summary>GuiCheckBox(text$, value [, class$]): a check box showing value (0 or not); the new value, 1 or 0:
    /// <c>sound = GuiCheckBox("Sound", sound)</c>.</summary>
    [BlitzCommand] public static int GuiCheckBox(BlitzRuntime runtime, string text, int value, string @class = "")
    {
        bool on = value != 0;
        Frame(runtime).CheckBox(text, ref on, Class(@class));
        return on ? 1 : 0;
    }

    /// <summary>GuiSlider#(text$, value#, min#, max# [, class$]): a slider showing value# between min# and max#; the new
    /// value: <c>volume# = GuiSlider#("Volume", volume#, 0, 1)</c>.</summary>
    [BlitzCommand] public static float GuiSlider(BlitzRuntime runtime, string text, float value, float min, float max,
        string @class = "")
    {
        Frame(runtime).Slider(text, ref value, min, max, Class(@class));
        return value;
    }

    /// <summary>GuiTextField$(text$, value$ [, class$]): a text field holding value$; the new text:
    /// <c>name$ = GuiTextField$("Name", name$)</c>.</summary>
    [BlitzCommand] public static string GuiTextField(BlitzRuntime runtime, string text, string value, string @class = "")
    {
        Frame(runtime).TextField(text, ref value, Class(@class));
        return value;
    }

    /// <summary>GuiProgress value# [, class$]: a progress bar filled to value# (0 to 1).</summary>
    [BlitzCommand] public static void GuiProgress(BlitzRuntime runtime, float value, string @class = "") =>
        Frame(runtime).Progress(value, Class(@class));

    /// <summary>GuiSpinner [class$]: a turning busy sign.</summary>
    [BlitzCommand] public static void GuiSpinner(BlitzRuntime runtime, string @class = "") =>
        Frame(runtime).Spinner(Class(@class));

    /// <summary>GuiImage image [, frame] [, class$]: frame (0 unless given) of an image, at its own size in GUI
    /// units.</summary>
    [BlitzCommand] public static void GuiImage(BlitzRuntime runtime, int image, int frame = 0, string @class = "")
    {
        var gui = Frame(runtime);
        var img = ImageCommands.Image(runtime, image, frame);
        var texture = img.Prepare(frame, out int x, out int y);
        runtime.Graphics.HoldForGui(texture);   // drawn at GuiEnd, even when the image is freed before
        gui.Image(texture, new Rect(x, y, img.Width, img.Height), Class(@class));
    }

    /// <summary>GuiAnimImage image, fps# [, class$]: an image's frames in turn, fps# frames a second, by the GUI's
    /// clock.</summary>
    [BlitzCommand] public static void GuiAnimImage(BlitzRuntime runtime, int image, float fps, string @class = "")
    {
        var gui = Frame(runtime);
        var img = ImageCommands.Image(runtime, image, 0);
        var texture = img.Prepare(0, out _, out _);   // bakes every frame that is not current
        runtime.Graphics.HoldForGui(texture);   // drawn at GuiEnd, even when the image is freed before
        var frames = new Rect[img.FrameCount];
        for (int i = 0; i < frames.Length; i++)
        {
            var f = img.Frame(i);
            frames[i] = new Rect(f.TextureX, f.TextureY, img.Width, img.Height);
        }
        gui.AnimImage(texture, frames, fps, Class(@class));
    }

    // ----- input answers -----

    /// <summary>GuiWantsMouse(): 1 when, at the last GuiEnd, the pointer was over the GUI (a panel, a control or a
    /// scroll region) or held a press that started on a control: the game should leave the mouse alone. 0 once a
    /// frame without GuiBegin has passed: a GUI not drawn in the last frame wants nothing; and 0 in a GUI shown again
    /// until its first GuiEnd.</summary>
    [BlitzCommand] public static int GuiWantsMouse(BlitzRuntime runtime)
    {
        var state = State(runtime);
        return state.WantsMouse(state.Of(runtime)) ? 1 : 0;
    }

    /// <summary>GuiWantsKeys(): 1 when, at the last GuiEnd, a text field had the keys or let them go on Enter or Escape,
    /// a key or the gamepad moved the focus or acted on a control, or GuiBack() gave 1 in that frame: the game should
    /// leave the keys alone. A key counts in the frame the GUI used it, so a program that reads Escape with KeyHit before
    /// GuiBegin, and so reads one that arrived after that read a frame late, still sees it as the GUI's. 0 once a frame
    /// without GuiBegin has passed: a GUI not drawn in the last frame wants nothing; and 0 in a GUI shown again until
    /// its first GuiEnd.</summary>
    [BlitzCommand] public static int GuiWantsKeys(BlitzRuntime runtime)
    {
        var state = State(runtime);
        return state.WantsKeys(state.Of(runtime)) ? 1 : 0;
    }

    /// <summary>GuiKeys on: whether keys and the gamepad move between controls (1, the default). A HUD over gameplay
    /// sets 0, leaving the keys to the game; a text field the player clicked still takes typing.</summary>
    [BlitzCommand] public static void GuiKeys(BlitzRuntime runtime, int on) =>
        runtime.State<GuiState>().KeysEnabled = on != 0;

    /// <summary>GuiBack(): 1 in a GUI frame where the player asked to go back: Escape (when no text field has the
    /// keys) or the gamepad's second face button. Always 0 after GuiKeys 0. Once it has given 1, GuiWantsKeys() counts
    /// that frame's key as the GUI's.</summary>
    [BlitzCommand] public static int GuiBack(BlitzRuntime runtime)
    {
        var state = State(runtime);
        if (!state.Of(runtime).Back)
            return 0;
        state.BackTaken();
        return 1;
    }

    /// <summary>GuiFocused$(): the id of the control that has the keys' focus, "" when none: its text within the ids of
    /// the panels around it, joined by <c>/</c> (<c>"levels/Level 3"</c>), with <c>#2</c>, <c>#3</c> after the same
    /// text again in one frame and any <c>##</c> part of the text kept. A panel shown for the first time gives its first
    /// control the focus at its GuiEnd (with GuiKeys on), and the keys move it at GuiBegin, so read it after GuiEnd for
    /// the frame just drawn. "" once a frame without GuiBegin has passed.</summary>
    [BlitzCommand] public static string GuiFocused(BlitzRuntime runtime)
    {
        var state = State(runtime);
        return state.Focused(state.Of(runtime));
    }

    /// <summary>GuiFocus id$: gives the focus to the control with that id (as GuiFocused$() gives it) when it is next
    /// drawn: later in this frame or in the next. An id no control has by then is let go of without an error, as a
    /// control that is not drawn is; "" takes the focus away.</summary>
    [BlitzCommand] public static void GuiFocus(BlitzRuntime runtime, string id) => State(runtime).Of(runtime).Focus(id);

    // ----- looks -----

    /// <summary>GuiTheme name$: the GUI's theme: <c>"dark"</c> (the default) or <c>"light"</c>, or a theme file of
    /// <c>key = value</c> lines, found as LoadImage finds a file. Setting the same theme every frame is cheap, with the
    /// same GuiStyle calls after it too: a file is read again only when it changes, and the theme is kept.</summary>
    [BlitzCommand] public static void GuiTheme(BlitzRuntime runtime, string name) =>
        runtime.State<GuiState>().SetTheme(runtime, name);

    /// <summary>GuiStyle key$, value$: sets one key of the current theme (<c>GuiStyle "button.color", "#3a7bd5"</c>),
    /// until GuiTheme sets a theme again.</summary>
    [BlitzCommand] public static void GuiStyle(BlitzRuntime runtime, string key, string value) =>
        runtime.State<GuiState>().Style(runtime, key, value);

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

    /// <summary>The run's GUI for a control: a window, and a GUI frame open.</summary>
    static Gui Frame(BlitzRuntime runtime) => State(runtime).InFrameOf(runtime);

    /// <summary>A class as the engine takes it: none for an empty one.</summary>
    static string? Class(string cls) => cls.Length == 0 ? null : cls;
}
