using System.Numerics;

namespace Bolt.Ui;

/// <summary>
/// An immediate-mode GUI drawn over a frame. Call <see cref="Begin(Frame)"/>, then the blocks and controls, then
/// <see cref="End"/>, every frame. Each control is laid out where it is called and answers at once. Positions and sizes
/// are in GUI units: pixels of a 720-pixel-high picture, so the GUI grows with the window. Nothing needs freeing; the
/// GUI keeps state only per id, and drops the state of an id not seen for 120 frames.
/// </summary>
public sealed class Gui
{
    /// <summary>The height in pixels at which one GUI unit is one pixel.</summary>
    const float BaseHeight = 720;

    /// <summary>How many frames the state of an unseen id is kept.</summary>
    const int KeepFrames = 120;

    readonly Window? window;
    readonly List<GuiLayout> open = [];
    readonly List<GuiLayout> pool = [];
    readonly GuiLayout root;
    readonly Dictionary<string, int> seen = new(StringComparer.Ordinal);
    readonly Dictionary<string, (object State, int LastFrame)> states = new(StringComparer.Ordinal);
    readonly List<Rect> panels = [];
    List<Rect> lastPanels = [];
    Frame? frame;
    GuiInput input;
    int frameCount;
    long frameNumber;
    Theme theme = Theme.Dark;

    /// <summary>Makes a GUI. With a window, <see cref="Begin(Frame)"/> reads the window's input.</summary>
    public Gui(Window? window = null)
    {
        this.window = window;
        root = new GuiLayout(this);
    }

    /// <summary>How the GUI looks. The dark built-in theme unless set.</summary>
    public Theme Theme
    {
        get => theme;
        set => theme = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Pixels per GUI unit: the frame's height over 720 (at least 1), times the theme's scale.</summary>
    public float Scale { get; private set; } = 1;

    /// <summary>The rectangle of the last control or block, in GUI units.</summary>
    public Rect LastRect { get; private set; }

    /// <summary>True when, at the last <see cref="End"/>, the pointer was over a panel: the game should not take the
    /// mouse.</summary>
    public bool WantsMouse { get; private set; }

    /// <summary>True when, at the last <see cref="End"/>, a control had the keys (a text field being typed in): the
    /// game should not take the keys.</summary>
    public bool WantsKeys { get; private set; }

    /// <summary>When true (the default), keys and the gamepad move between controls. When false they are left to the
    /// game, except for a text field the player clicked.</summary>
    public bool KeysEnabled { get; set; } = true;

    /// <summary>True in a frame where the player asked to go back: Escape, or the gamepad's second face button.
    /// Always false while <see cref="KeysEnabled"/> is false.</summary>
    public bool Back { get; private set; }

    /// <summary>Raised with the full path of a theme's <c>sound</c> when a control that has one is pressed.</summary>
    public event Action<string>? SoundRequested;

    /// <summary>The frame's width in GUI units.</summary>
    internal float ScreenWidth { get; private set; }

    /// <summary>The frame's height in GUI units.</summary>
    internal float ScreenHeight { get; private set; }

    /// <summary>The frame being drawn on, between <see cref="Begin(Frame)"/> and <see cref="End"/>.</summary>
    internal Frame Frame => frame ?? throw NotBegun();

    /// <summary>This frame's input.</summary>
    internal GuiInput Input => input;

    /// <summary>The pointer in GUI units.</summary>
    internal Vector2 Pointer => input.Pointer / Scale;

    /// <summary>The panels of the last frame, in the order they were opened (the last is on top), in GUI
    /// units.</summary>
    internal IReadOnlyList<Rect> LastPanels => lastPanels;

    /// <summary>Starts a frame of the GUI with the input of the window given to the constructor.</summary>
    public void Begin(Frame frame)
    {
        if (window == null)
            throw new InvalidOperationException(
                "This GUI was made without a window, so it has no input: pass one to Begin, or a window to new Gui.");
        Begin(frame, GuiInput.From(window));
    }

    /// <summary>Starts a frame of the GUI with the given input.</summary>
    public void Begin(Frame frame, in GuiInput input)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (this.frame != null)
            throw new InvalidOperationException("Gui.Begin was called again before Gui.End.");
        this.frame = frame;
        this.input = input with
        {
            Typed = input.Typed ?? "",
            KeysPressed = input.KeysPressed ?? new HashSet<Key>(),
            KeysDown = input.KeysDown ?? new HashSet<Key>(),
            PadPressed = input.PadPressed ?? new HashSet<GamepadButton>(),
        };
        frameCount++;
        frameNumber = frame.Number;
        Scale = MathF.Max(1, frame.Height / BaseHeight) * theme.Scale;
        ScreenWidth = frame.Width / Scale;
        ScreenHeight = frame.Height / Scale;
        Back = KeysEnabled && (this.input.KeysPressed.Contains(Key.Escape)
                               || this.input.PadPressed.Contains(GamepadButton.B));
        seen.Clear();
        panels.Clear();
        LastRect = default;
        root.StartBlock(GuiLayout.Kind.Column, "", 0, 0, ScreenWidth, theme.GetNumber("column", null, "spacing"));
    }

    /// <summary>Ends the frame of the GUI. A block still open throws <see cref="InvalidOperationException"/> naming
    /// it.</summary>
    public void End()
    {
        if (frame == null)
            throw NotBegun();
        string? unclosed = open.Count > 0 ? string.Join(", ", open.Select(b => $"\"{b.Name}\"")) : null;
        open.Clear();
        frame = null;
        if (unclosed != null)
            throw new InvalidOperationException(
                $"Blocks still open at Gui.End: {unclosed}. Close each (a using block) before End.");

        var pointer = Pointer;
        WantsMouse = panels.Exists(p => p.Contains(pointer));
        WantsKeys = false;
        lastPanels = new List<Rect>(panels);
        Sweep();
        GuiFonts.Sweep(frameNumber);
    }

    void Sweep()
    {
        List<string>? old = null;
        foreach (var (id, entry) in states)
            if (frameCount - entry.LastFrame >= KeepFrames)
                (old ??= []).Add(id);
        if (old != null)
            foreach (string id in old)
                states.Remove(id);
    }

    static InvalidOperationException NotBegun() => new("Call Gui.Begin before the GUI's blocks and controls.");

    GuiLayout Top => open.Count > 0 ? open[^1] : root;

    // The ids of the open panels joined by '/': "options" or "options/audio".
    string PanelPath()
    {
        string path = "";
        foreach (var block in open)
            if (block.PanelId != null)
                path = path.Length == 0 ? block.PanelId : path + "/" + block.PanelId;
        return path;
    }

    GuiLayout Rent()
    {
        if (frame == null)
            throw NotBegun();
        int depth = open.Count;
        while (pool.Count <= depth)
            pool.Add(new GuiLayout(this));
        var block = pool[depth];
        open.Add(block);
        return block;
    }

    /// <summary>Opens a panel: a rectangle of the screen whose content is laid out as a column inside its padding.
    /// The anchor says which point of the screen <paramref name="x"/> and <paramref name="y"/> measure from; on the
    /// right and bottom anchors they measure inward. The id names the panel's controls: <c>"options/Volume"</c>.</summary>
    public IDisposable Panel(string id, float x, float y, float width, float height, Anchor anchor = Anchor.TopLeft,
        string? cls = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        float left = anchor switch
        {
            Anchor.TopLeft or Anchor.Left or Anchor.BottomLeft => x,
            Anchor.Top or Anchor.Center or Anchor.Bottom => (ScreenWidth - width) / 2 + x,
            _ => ScreenWidth - width - x,
        };
        float top = anchor switch
        {
            Anchor.TopLeft or Anchor.Top or Anchor.TopRight => y,
            Anchor.Left or Anchor.Center or Anchor.Right => (ScreenHeight - height) / 2 + y,
            _ => ScreenHeight - height - y,
        };
        string path = PanelPath();
        string fullId = path.Length == 0 ? id : path + "/" + id;
        var rect = new Rect(left, top, width, height);
        var block = Rent();
        block.StartPanel(fullId, id, rect, theme.GetNumber("panel", cls, "padding"),
            theme.GetNumber("panel", cls, "spacing"));
        panels.Add(rect);
        return block;
    }

    /// <summary>Opens a row: its controls sit side by side at their natural widths.</summary>
    public IDisposable Row(string? cls = null) => OpenBlock(GuiLayout.Kind.Row, "row", cls, 1);

    /// <summary>Opens a column: its controls stack downward, each as wide as the column.</summary>
    public IDisposable Column(string? cls = null) => OpenBlock(GuiLayout.Kind.Column, "column", cls, 1);

    /// <summary>Opens a grid of equal columns, filled row by row; each row is as tall as its tallest cell.</summary>
    public IDisposable Grid(int columns, string? cls = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        return OpenBlock(GuiLayout.Kind.Grid, "grid", cls, columns);
    }

    IDisposable OpenBlock(GuiLayout.Kind kind, string control, string? cls, int columns)
    {
        var (x, y, width) = Top.Slot();
        string path = PanelPath();
        string name = path.Length == 0 ? control : path + "/" + control;
        var block = Rent();
        block.StartBlock(kind, name, x, y, width, theme.GetNumber(control, cls, "spacing"), columns);
        return block;
    }

    /// <summary>Closes a block; called by its Dispose.</summary>
    internal void Close(GuiLayout block)
    {
        if (open.Count == 0 || !ReferenceEquals(open[^1], block))
            throw new InvalidOperationException(open.Contains(block)
                ? $"The block \"{block.Name}\" was closed before the blocks opened inside it."
                : "This block is already closed.");
        open.RemoveAt(open.Count - 1);
        if (block.IsPanel)
        {
            LastRect = block.Panel;
            return;
        }
        var used = block.Used();
        LastRect = Top.Place(new Vector2(used.Width, used.Height));
    }

    /// <summary>A line of text. Its natural size is the text's measured size in the label's font.</summary>
    public void Label(string text, string? cls = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (frame == null)
            throw NotBegun();
        Place(Measure(TextOf(text), "label", cls));
    }

    /// <summary>The size of a text in a control's font, in GUI units.</summary>
    internal Vector2 Measure(string text, string control, string? cls) =>
        FontOf(control, cls).MeasureText(text) / Scale;

    /// <summary>A control's font, baked at its size times <see cref="Scale"/>.</summary>
    internal Font FontOf(string control, string? cls) =>
        GuiFonts.Get(theme, theme.GetFont(control, cls), Scale, frameNumber);

    /// <summary>Places a control of a natural size at the cursor of the innermost block and moves the cursor on.
    /// Sets <see cref="LastRect"/>.</summary>
    internal Rect Place(Vector2 natural)
    {
        if (frame == null)
            throw NotBegun();
        LastRect = Top.Place(natural);
        return LastRect;
    }

    /// <summary>A control's id: its text within the panel's id path (<c>"options/Volume"</c>). The same text again in
    /// one frame gets <c>#2</c>, <c>#3</c> and so on, in the order of the calls.</summary>
    internal string IdOf(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string path = PanelPath();
        string id = path.Length == 0 ? text : path + "/" + text;
        seen.TryGetValue(id, out int count);
        seen[id] = count + 1;
        return count == 0 ? id : $"{id}#{count + 1}";
    }

    /// <summary>The text a control shows: its text up to <c>##</c>, which starts a part of the id that is not
    /// shown.</summary>
    internal static string TextOf(string text)
    {
        int hidden = text.IndexOf("##", StringComparison.Ordinal);
        return hidden < 0 ? text : text[..hidden];
    }

    /// <summary>The state kept for an id, made on first use (or when the id was not seen for 120 frames).</summary>
    internal T StateOf<T>(string id) where T : class, new()
    {
        if (states.TryGetValue(id, out var entry) && entry.State is T kept)
        {
            states[id] = (kept, frameCount);
            return kept;
        }
        var state = new T();
        states[id] = (state, frameCount);
        return state;
    }

    /// <summary>Raises <see cref="SoundRequested"/> with the full path of a control's theme sound, if it has
    /// one.</summary>
    internal void RequestSound(string control, string? cls)
    {
        if (theme.GetSound(control, cls) is { Length: > 0 } sound)
            SoundRequested?.Invoke(Path.GetFullPath(Path.Combine(theme.BaseFolder, sound)));
    }
}
