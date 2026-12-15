using System.Numerics;

namespace Bolt.Ui;

/// <summary>
/// An immediate-mode GUI drawn over a frame. Call <see cref="Begin(Frame)"/>, then the blocks and controls, then
/// <see cref="End"/>, every frame. Each control is laid out where it is called and answers at once. Positions and sizes
/// are in GUI units: pixels of a 720-pixel-high picture, so the GUI grows with the window. Nothing needs freeing; the
/// GUI keeps state only per id, and drops the state of an id not seen for 120 frames.
/// </summary>
public sealed partial class Gui
{
    /// <summary>The height in pixels at which one GUI unit is one pixel.</summary>
    const float BaseHeight = 720;

    /// <summary>How many frames the state of an unseen id is kept.</summary>
    const int KeepFrames = 120;

    /// <summary>The GUI frames begun by every <see cref="Gui"/> (on the GUI thread): the clock by which
    /// <see cref="GuiFonts"/> and <see cref="GuiTextures"/> free what was not used for 120 of them. It is shared, as
    /// the caches are, and counts only GUI frames: the global <see cref="Frame"/> number also counts every frame begun
    /// elsewhere (a Blitz program begins one for each DrawInto), which would free a rarely used font or texture (the
    /// focus ring's, a second screen's font) while the GUI still uses it. With several GUIs, each one's frames
    /// count.</summary>
    static long guiFrames;

    readonly Window? window;
    readonly List<GuiLayout> open = [];
    readonly List<GuiLayout> pool = [];
    readonly GuiLayout root;
    readonly Dictionary<string, int> seen = new(StringComparer.Ordinal);
    readonly Dictionary<string, (object State, int LastFrame)> states = new(StringComparer.Ordinal);
    readonly List<Rect> panels = [];
    readonly List<string> panelIds = [];
    List<Rect> lastPanels = [];
    List<string> lastPanelIds = [];
    readonly GuiPainter painter;
    readonly Dictionary<(string, string?, string), Color> colors = new();
    readonly Dictionary<(string, string?, string), float> numbers = new();
    readonly Dictionary<(string, string?), FontSpec> fontSpecs = new();
    readonly Dictionary<(string, string?), ImageSpec?> images = new();
    Theme? cachedTheme;
    int cachedVersion;
    string? pressedId;
    bool pressedSeen;
    // True when the pointer is over a control or a scroll region this frame.
    bool pointerOver;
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
        painter = new GuiPainter(this);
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
    public Rect LastRect
    {
        get => lastRect;
        private set
        {
            lastRect = value;
            LastFocused = false;
        }
    }

    Rect lastRect;

    /// <summary>True when the last control has the focus (keys and the gamepad act on it); false after a block or a
    /// control that cannot take the focus.</summary>
    public bool LastFocused { get; private set; }

    /// <summary>True when, at the last <see cref="End"/>, the pointer was over a panel, a control or a scroll region,
    /// or a press that started on a control was held: the game should not take the mouse.</summary>
    public bool WantsMouse { get; private set; }

    /// <summary>True when, at the last <see cref="End"/>, a text field had the keys for typing, or a key or the
    /// gamepad moved the focus, acted on a control or made a text field let the keys go (Enter or Escape) in that
    /// frame: the game should not take the keys. A key the GUI used counts in the frame it used it, so a game that reads
    /// the same press a frame later (its input read before Begin, the key arriving between that read and Begin) still
    /// sees it as the GUI's. <see cref="Back"/> is not counted: a game that acts on Back knows the key was the GUI's,
    /// and one that reads Escape itself instead must still get it.</summary>
    public bool WantsKeys { get; private set; }

    /// <summary>When true (the default), keys and the gamepad move between controls. When false they are left to the
    /// game, except for a text field the player clicked.</summary>
    public bool KeysEnabled { get; set; } = true;

    /// <summary>True in a frame where the player asked to go back: Escape, or the gamepad's second face button.
    /// Always false while <see cref="KeysEnabled"/> is false.</summary>
    public bool Back { get; private set; }

    /// <summary>Raised with the full path of a theme's <c>sound</c> when a control that has one is clicked.</summary>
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

    /// <summary>What the GUI draws this frame; drawn at <see cref="End"/>.</summary>
    internal GuiPainter Painter => painter;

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
        frameNumber = ++guiFrames;
        Scale = MathF.Max(1, frame.Height / BaseHeight) * theme.Scale;
        ScreenWidth = frame.Width / Scale;
        ScreenHeight = frame.Height / Scale;
        painter.Begin(Scale, frameNumber);
        // Escape in a text field leaves the field; it is not Back.
        Back = KeysEnabled && ((keysId == null && this.input.KeysPressed.Contains(Key.Escape))
                               || this.input.PadPressed.Contains(GamepadButton.B));
        seen.Clear();
        panels.Clear();
        panelIds.Clear();
        pressedSeen = false;
        pointerOver = false;
        keysSeen = false;
        fieldLetGo = false;
        BeginFocus();
        LastRect = default;
        root.StartBlock(GuiLayout.Kind.Column, "", 0, 0, ScreenWidth, NumberOf("column", null, "spacing"));
    }

    /// <summary>Ends the frame of the GUI and draws it. A block still open throws
    /// <see cref="InvalidOperationException"/> naming it, and so does a theme image that cannot be loaded, naming its
    /// key and path.</summary>
    public void End()
    {
        if (frame == null)
            throw NotBegun();
        var target = frame;
        string? unclosed = open.Count > 0 ? string.Join(", ", open.Select(b => $"\"{b.Name}\"")) : null;
        open.Clear();
        frame = null;
        if (unclosed != null)
        {
            painter.Clear();
            throw new InvalidOperationException(
                $"Blocks still open at Gui.End: {unclosed}. Close each (a using block) before End.");
        }

        // A press is lost when its control was not drawn this frame, or when the release was missed.
        if (pressedId != null && (!pressedSeen || !input.PointerDown))
            pressedId = null;
        var pointer = Pointer;
        WantsMouse = pressedId != null || pointerOver || panels.Exists(p => p.Contains(pointer));
        // The keys are lost when their text field was not drawn this frame.
        if (!keysSeen)
            keysId = null;
        EndFocus();
        WantsKeys = keysId != null || navigated || fieldLetGo;
        (lastPanels, lastPanelIds) = (new List<Rect>(panels), new List<string>(panelIds));
        Sweep();
        try
        {
            painter.Emit(target);
        }
        finally
        {
            GuiFonts.Sweep(frameNumber);
            GuiTextures.Sweep(frameNumber);
        }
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
    /// right and bottom anchors they measure inward. The id names the panel's controls:
    /// <c>"options/Volume"</c>.</summary>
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
        block.StartPanel(fullId, id, rect, NumberOf("panel", cls, "padding"), NumberOf("panel", cls, "spacing"));
        panels.Add(rect);
        panelIds.Add(fullId);
        painter.PushClip(rect);
        DrawBox("panel", cls, rect, ColorOf("panel", cls, "color"));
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
        block.StartBlock(kind, name, x, y, width, NumberOf(control, cls, "spacing"), columns);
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
            painter.PopClip();
            LastRect = block.Panel;
            return;
        }
        if (block.IsScroll)
        {
            painter.PopClip();
            EndScroll(block);
            return;
        }
        var used = block.Used();
        LastRect = Top.Place(new Vector2(used.Width, used.Height));
    }

    /// <summary>A line of text in the label's <c>text-color</c>. Its natural size is the text's measured size in the
    /// label's font.</summary>
    public void Label(string text, string? cls = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (frame == null)
            throw NotBegun();
        string shown = TextOf(text);
        var font = FontOf("label", cls);
        var rect = Place(font.MeasureText(shown) / Scale);
        painter.Text(font, shown, new Vector2(rect.X, rect.Y), ColorOf("label", cls, "text-color"));
    }

    /// <summary>The size of a text in a control's font, in GUI units.</summary>
    internal Vector2 Measure(string text, string control, string? cls) =>
        FontOf(control, cls).MeasureText(text) / Scale;

    /// <summary>A control's font, baked at its size times <see cref="Scale"/>.</summary>
    internal Font FontOf(string control, string? cls) => painter.FontFor(FontSpecOf(control, cls));

    // The theme lookups the GUI makes every frame, kept until the theme or one of its keys changes.
    void CheckCache()
    {
        if (ReferenceEquals(cachedTheme, theme) && cachedVersion == theme.Version)
            return;
        colors.Clear();
        numbers.Clear();
        fontSpecs.Clear();
        images.Clear();
        cachedTheme = theme;
        cachedVersion = theme.Version;
    }

    /// <summary>A colour of a control from the theme, cached.</summary>
    internal Color ColorOf(string control, string? cls, string property)
    {
        CheckCache();
        var key = (control, string.IsNullOrEmpty(cls) ? null : cls, property);
        if (!colors.TryGetValue(key, out var color))
            colors[key] = color = theme.GetColor(control, cls, property);
        return color;
    }

    /// <summary>A number of a control from the theme in GUI units, cached.</summary>
    internal float NumberOf(string control, string? cls, string property)
    {
        CheckCache();
        var key = (control, string.IsNullOrEmpty(cls) ? null : cls, property);
        if (!numbers.TryGetValue(key, out float number))
            numbers[key] = number = theme.GetNumber(control, cls, property);
        return number;
    }

    FontSpec FontSpecOf(string control, string? cls)
    {
        CheckCache();
        var key = (control, string.IsNullOrEmpty(cls) ? null : cls);
        if (!fontSpecs.TryGetValue(key, out var spec))
            fontSpecs[key] = spec = theme.GetFont(control, cls);
        return spec;
    }

    ImageSpec? ImageOf(string control, string? cls)
    {
        CheckCache();
        var key = (control, string.IsNullOrEmpty(cls) ? null : cls);
        if (!images.TryGetValue(key, out var image))
            images[key] = image = theme.GetImage(control, cls);
        return image;
    }

    /// <summary>Draws a control's or panel's background: its theme image as a 9-slice when it has one, else a rounded
    /// box of a fill colour with the control's <c>border-color</c>, <c>radius</c> and <c>border</c>. A theme image that
    /// cannot be loaded makes <see cref="End"/> throw, naming the key and the path.</summary>
    internal void DrawBox(string control, string? cls, Rect rect, Color fill)
    {
        if (ImageOf(control, cls) is { } image)
        {
            string path = Path.GetFullPath(Path.Combine(theme.BaseFolder, image.Path));
            try
            {
                painter.Skin(GuiTextures.File(path, frameNumber), image.Border, rect);
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException
                                          or NotSupportedException)
            {
                painter.Fail(new InvalidOperationException(
                    $"Theme key \"{theme.KeyOf(control, cls, "image")}\": the image \"{path}\" could not be loaded. " +
                    e.Message, e));
            }
            return;
        }
        painter.Box(rect, fill, ColorOf(control, cls, "border-color"), NumberOf(control, cls, "radius"),
            NumberOf(control, cls, "border"));
    }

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
