using System.Globalization;
using System.Numerics;
using Bolt.Ui;

namespace Bolt.Blitz;

/// <summary>The tweaks overlay of a debug run (F1): a panel at the right of the program's picture listing its tweaks
/// in sections, as sliders and check boxes, and its Watch values. Drawn with a GUI of its own (the dark theme), over
/// the window, never into the program's picture. Its keys: Up, Down and Tab choose, Left and Right change by a step
/// (<see cref="TweakOverlayModel.Step"/>), R (alone, no modifier) puts the chosen value (else the row seen under the pointer in the list) back to its
/// default, Ctrl+S (also Command+S on macOS) saves tweaks.cfg. F1 and Escape belong to the window host, which opens and
/// closes it.</summary>
internal sealed class TweakOverlay(TweakTable table, Func<string> saveFolder)
{
    /// <summary>The panel's width and its gap to the picture's edges, in GUI units.</summary>
    const float PanelWidth = 320, Margin = 12;

    /// <summary>The height of the panel that is not the list: padding, title and the three footer lines.</summary>
    const float FixedHeight = 170;

    /// <summary>The share of the picture's width the panel may cover, and the smallest theme scale that keeps it
    /// readable.</summary>
    const float MostOfWidth = 0.4f, LeastScale = 0.75f;

    /// <summary>How long the line after Ctrl+S stays, in seconds.</summary>
    const double MessageSeconds = 3;

    // Opened with nothing chosen: R resets the tweak under the pointer until a key chooses one.
    readonly Gui gui = new() { FocusNewPanels = false };
    readonly List<string> labels = [];
    readonly Dictionary<string, Rect> rects = new(StringComparer.OrdinalIgnoreCase);
    float themeScale = -1;
    string? focused, hovered;
    Rect listRect;
    double messageUntil = double.NegativeInfinity, now;

    public bool IsOpen { get; private set; }

    public void Open() => IsOpen = true;

    public void Close()
    {
        IsOpen = false;
        Message = null;
    }

    /// <summary>"Saved to tweaks.cfg" or "Not saved: why", for a few seconds after Ctrl+S; null otherwise.</summary>
    public string? Message { get; private set; }

    /// <summary>Where the last frame drew the list of tweaks, in pixels of the frame; null before the first frame.</summary>
    internal Rect? ListRect => listRect.Width <= 0 ? null : new Rect(listRect.X * gui.Scale, listRect.Y * gui.Scale, listRect.Width * gui.Scale, listRect.Height * gui.Scale);

    /// <summary>The text of the labels the last frame drew, in order (for tests).</summary>
    internal IReadOnlyList<string> LastLabels => labels;

    /// <summary>Where the last frame drew a tweak's controls, in pixels of the frame; null when it drew none.</summary>
    internal Rect? RectOf(string name) =>
        rects.TryGetValue(name, out var r) ? new Rect(r.X * gui.Scale, r.Y * gui.Scale, r.Width * gui.Scale, r.Height * gui.Scale) : null;

    /// <summary>Handles this frame's keys and draws the panel at the right of <paramref name="area"/> (the program's
    /// picture in the frame, in pixels). <paramref name="input"/> is the overlay's own, its pointer in the frame's
    /// pixels.</summary>
    public void Draw(Frame frame, in GuiInput input, Rect area)
    {
        now = input.Time;
        if (Message is not null && now >= messageUntil)
            Message = null;
        var keys = input.KeysPressed ?? new HashSet<Key>();
        var held = input.KeysDown ?? new HashSet<Key>();
        ActOnKeys(keys, held, input.PadPressed ?? new HashSet<GamepadButton>());

        // Left and Right are the overlay's own step, not the GUI's twentieth (which a whole-number tweak would lose).
        var forGui = input with
        {
            KeysPressed = keys.Where(k => k is not (Key.Left or Key.Right)).ToHashSet(),
            PadPressed = (input.PadPressed ?? new HashSet<GamepadButton>())
                .Where(b => b is not (GamepadButton.DPadLeft or GamepadButton.DPadRight)).ToHashSet(),
        };
        ChooseScale(frame, area);
        gui.Begin(frame, forGui);
        labels.Clear();
        rects.Clear();
        focused = hovered = null;
        var scale = gui.Scale;
        float right = (frame.Width - area.Right) / scale + Margin, top = area.Y / scale + Margin;
        float height = MathF.Max(120, area.Height / scale - 2 * Margin);
        using (gui.Panel("bolt-tweaks", right, top, PanelWidth, height, Anchor.TopRight))
        {
            Label("Tweaks", "title");
            using (gui.Scroll("list", MathF.Max(40, height - FixedHeight)))
                DrawList(input.Pointer / scale);
            listRect = gui.LastRect;
            Label("Up/Down choose   Left/Right change", "muted");
            Label(OperatingSystem.IsMacOS() ? "R reset   Cmd+S save   F1 close" : "R reset   Ctrl+S save   F1 close", "muted");
            Label(Message ?? " ", "muted");
        }
        gui.End();
        // Only a row seen inside the list is under the pointer: the part of a row cut off by the list is not.
        if (hovered is not null && !listRect.Contains(input.Pointer / scale))
            hovered = null;
    }

    void ActOnKeys(IReadOnlySet<Key> keys, IReadOnlySet<Key> held, IReadOnlySet<GamepadButton> pad)
    {
        bool Held(Key a, Key b) => held.Contains(a) || held.Contains(b);
        bool ctrl = Held(Key.ControlLeft, Key.ControlRight), shift = Held(Key.ShiftLeft, Key.ShiftRight),
            alt = Held(Key.AltLeft, Key.AltRight), super = Held(Key.SuperLeft, Key.SuperRight);
        var chosen = focused ?? hovered;
        if (keys.Contains(Key.R) && !ctrl && !shift && !alt && !super && Find(chosen) is { } reset)
            table.Set(reset.Name, reset.Default);
        int step = (keys.Contains(Key.Right) || pad.Contains(GamepadButton.DPadRight) ? 1 : 0)
                   - (keys.Contains(Key.Left) || pad.Contains(GamepadButton.DPadLeft) ? 1 : 0);
        if (step != 0 && Find(focused) is { } moved)
            table.Set(moved.Name, TweakOverlayModel.Step(moved, step));
        bool command = ctrl || (OperatingSystem.IsMacOS() && super);
        if (keys.Contains(Key.S) && command && !shift && !alt)
            Save();
    }

    void Save()
    {
        try
        {
            table.Save(Path.Combine(saveFolder(), TweakTable.FileName));
            Message = "Saved to " + TweakTable.FileName;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Message = "Not saved: " + ShortReason(e);
        }
        messageUntil = now + MessageSeconds;
    }

    /// <summary>The longest reason shown after "Not saved: ", so that the line fits the panel.</summary>
    const int ReasonChars = 22;

    /// <summary>Why a save failed, short enough for the panel: the usual causes in a few words, else the first line of
    /// the exception's text, cut.</summary>
    internal static string ShortReason(Exception e)
    {
        if (e is UnauthorizedAccessException)
            return "access denied";
        if (e is DirectoryNotFoundException)
            return "folder not found";
        var line = e.Message.Split('\n', '\r')[0].Trim();
        if (line.Length == 0)
            return "could not write";
        return line.Length <= ReasonChars ? line : line[..(ReasonChars - 2)] + "..";
    }

    TweakEntry? Find(string? name) => name is null ? null : table.Entries.FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));

    // The theme's scale: 1 unless the panel would cover more than MostOfWidth of the picture; never below LeastScale.
    void ChooseScale(Frame frame, Rect area)
    {
        float units = MathF.Max(1, frame.Height / 720f);
        float wanted = Math.Clamp(MostOfWidth * area.Width / ((PanelWidth + Margin) * units), LeastScale, 1);
        if (wanted == themeScale)
            return;
        var theme = Theme.Dark;
        theme["scale"] = wanted.ToString(CultureInfo.InvariantCulture);
        gui.Theme = theme;
        themeScale = wanted;
    }

    void DrawList(Vector2 pointer)
    {
        foreach (var group in TweakOverlayModel.Groups(table.Entries))
        {
            if (group.Heading.Length > 0)
                Label(group.Heading, "muted");
            foreach (var entry in group.Entries)
                DrawEntry(entry, pointer);
        }
        if (table.Watches.Count == 0)
            return;
        Label("WATCH", "muted");
        foreach (var watch in table.Watches)
            Label($"{watch.Name}   {watch.Value}");
    }

    void DrawEntry(TweakEntry entry, Vector2 pointer)
    {
        var name = TweakOverlayModel.ShortName(entry.Name) + (TweakOverlayModel.IsChanged(entry) ? " •" : "");
        Rect place;
        bool hasFocus;
        if (entry.Kind == TweakKind.Switch)
        {
            bool on = entry.Value != 0;
            if (gui.CheckBox(name + "##" + entry.Name, ref on))
                table.Set(entry.Name, on ? 1 : 0);
            place = gui.LastRect;
            hasFocus = gui.LastFocused;
        }
        else
        {
            Label($"{name}   {TweakOverlayModel.ValueText(entry)}");
            var label = gui.LastRect;
            float value = entry.Value;
            if (gui.Slider("##" + entry.Name, ref value, entry.Low, entry.High))
                table.Set(entry.Name, value);
            hasFocus = gui.LastFocused;
            var slider = gui.LastRect;
            place = new Rect(label.X, label.Y, MathF.Max(label.Right, slider.Right) - label.X, slider.Bottom - label.Y);
        }
        rects[entry.Name] = place;
        if (hasFocus)
            focused = entry.Name;
        if (place.Contains(pointer))
            hovered = entry.Name;
    }

    void Label(string text, string? cls = null)
    {
        gui.Label(text, cls);
        labels.Add(text);
    }
}
