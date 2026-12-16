using System.Numerics;
using Bolt.Ui;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The tweaks overlay's panel drawn into a real window with scripted input: where it is, what its keys and
/// controls do to the tweaks, and saving tweaks.cfg.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class TweakOverlayPanelTests : IDisposable
{
    readonly string dir = Directory.CreateTempSubdirectory("bolt-overlay-panel-").FullName;
    readonly TweakTable table = new();

    public TweakOverlayPanelTests()
    {
        table.BeginRun(dir);
        table.Get("player/jump", TweakKind.Float, 12, 4, 20);
        table.Get("enemy/aggressive", TweakKind.Switch, 1, 0, 1);
    }

    public void Dispose() => Directory.Delete(dir, true);

    TweakEntry Entry(string name) => table.Entries.Single(e => e.Name == name);

    static GuiInput Input(Vector2? pointer = null, Key[]? pressed = null, Key[]? down = null, bool click = false,
        GamepadButton[]? pad = null, bool release = false, float wheel = 0) => new()
    {
        Pointer = pointer ?? new Vector2(-100, -100),
        PointerPressed = click,
        PointerReleased = click || release,
        Wheel = wheel,
        KeysPressed = new HashSet<Key>(pressed ?? []),
        KeysDown = new HashSet<Key>([.. down ?? [], .. pressed ?? []]),
        PadPressed = new HashSet<GamepadButton>(pad ?? []),
        Typed = "",
    };

    /// <summary>Draws the overlay in a 640x360 window, one frame per input, and gives the last frame's pixels.</summary>
    Color[] Frames(TweakOverlay overlay, params GuiInput[] inputs)
    {
        var pixels = new Color[640 * 360];
        GraphicsRun.OnGpu(() =>
        {
            using var window = new Window(640, 360, "overlay", vsync: false);
            foreach (var input in inputs)
            {
                using var frame = window.BeginFrame(Color.Black);
                overlay.Draw(frame, input, new Rect(0, 0, 640, 360));
                frame.ReadPixels(0, 0, 640, 360, pixels);
            }
        });
        return pixels;
    }

    TweakOverlay Overlay(string? folder = null) => new(table, () => folder ?? dir);

    [Fact] public void Draws_a_panel_at_the_right_of_the_area()
    {
        var pixels = Frames(Overlay(), Input());
        Assert.Equal(Color.Black, pixels[100 * 640 + 100]);
        Assert.Equal(Color.Black, pixels[100 * 640 + 640 - 260]);
        Assert.NotEqual(Color.Black, pixels[100 * 640 + 630]);
    }

    [Fact] public void Right_moves_the_focused_slider()
    {
        Frames(Overlay(), Input(), Input(pressed: [Key.Down]), Input(pressed: [Key.Right]));
        Assert.Equal(12.8f, Entry("player/jump").Value, 1e-4f);
    }

    [Fact] public void R_resets_the_focused_value()
    {
        Frames(Overlay(), Input(), Input(pressed: [Key.Down]), Input(pressed: [Key.Right]), Input(pressed: [Key.R]));
        Assert.Equal(12, Entry("player/jump").Value);
        Assert.Equal(TweakSource.Overlay, Entry("player/jump").Source);
    }

    [Fact] public void R_resets_the_value_under_the_pointer()
    {
        var overlay = Overlay();
        table.Set("player/jump", 15);
        Frames(overlay, Input());
        var at = overlay.RectOf("player/jump")!.Value;
        var middle = new Vector2(at.X + at.Width / 2, at.Y + at.Height / 2);
        Frames(overlay, Input(middle), Input(middle, pressed: [Key.R]));
        Assert.Equal(12, Entry("player/jump").Value);
    }

    [Fact] public void Ctrl_S_saves_beside_the_program()
    {
        table.Set("player/jump", 15);
        var overlay = Overlay();
        Frames(overlay, Input(), Input(pressed: [Key.S], down: [Key.ControlLeft]));
        Assert.Equal("player/jump = 15\n", File.ReadAllText(Path.Combine(dir, TweakTable.FileName)));
        Assert.Equal("Saved to tweaks.cfg", overlay.Message);
    }

    [Fact] public void Command_S_saves_on_macOS_only()
    {
        table.Set("player/jump", 15);
        Frames(Overlay(), Input(), Input(pressed: [Key.S], down: [Key.SuperLeft]));
        Assert.Equal(OperatingSystem.IsMacOS(), File.Exists(Path.Combine(dir, TweakTable.FileName)));
    }

    [Fact] public void S_without_Ctrl_saves_nothing()
    {
        table.Set("player/jump", 15);
        Frames(Overlay(), Input(), Input(pressed: [Key.S]));
        Assert.False(File.Exists(Path.Combine(dir, TweakTable.FileName)));
    }

    [Fact] public void A_failed_save_is_shown_not_thrown()
    {
        var overlay = Overlay(Path.Combine(dir, "missing", "folder"));
        Frames(overlay, Input(), Input(pressed: [Key.S], down: [Key.ControlLeft]));
        Assert.StartsWith("Not saved:", overlay.Message);
    }

    [Fact] public void Clicking_the_check_box_flips_the_switch()
    {
        var overlay = Overlay();
        Frames(overlay, Input());
        var at = overlay.RectOf("enemy/aggressive")!.Value;
        var middle = new Vector2(at.X + 8, at.Y + at.Height / 2);
        Frames(overlay, Input(middle), Input(middle, click: true));
        Assert.Equal(0, Entry("enemy/aggressive").Value);
    }

    [Fact] public void The_pad_steps_a_whole_number_tweak_by_the_overlays_step()
    {
        table.Get("lives", TweakKind.Int, 2, 1, 5);
        Frames(Overlay(), Input(), Input(pressed: [Key.Down]), Input(pad: [GamepadButton.DPadRight]),
            Input(pad: [GamepadButton.DPadRight]));
        Assert.Equal(4, Entry("lives").Value);
        Frames(Overlay(), Input(), Input(pressed: [Key.Down]), Input(pad: [GamepadButton.DPadLeft]));
        Assert.Equal(3, Entry("lives").Value);
    }

    [Fact] public void R_ignores_a_value_scrolled_out_of_the_list_when_the_pointer_is_outside_it()
    {
        for (int i = 0; i < 30; i++)
            table.Get("many/t" + i, TweakKind.Float, 5, 0, 10);
        var overlay = Overlay();
        Frames(overlay, Input());
        var list = overlay.ListRect!.Value;
        // The first row past the list's bottom edge lies, undrawn, where the footer is.
        var cut = table.Entries.First(e => overlay.RectOf(e.Name) is { } r && r.Y > list.Bottom);
        var r0 = overlay.RectOf(cut.Name)!.Value;
        var below = new Vector2(r0.X + r0.Width / 2, r0.Y + r0.Height / 2);
        Assert.False(list.Contains(below));
        foreach (var e in table.Entries) table.Set(e.Name, 7);
        Frames(overlay, Input(below), Input(below, pressed: [Key.R]));
        Assert.Equal(7, cut.Value);
        // Inside the list the same row still resets.
        var inside = new Vector2(list.X + 20, list.Bottom - 2);
        var row = table.Entries.First(e => overlay.RectOf(e.Name) is { } r && r.Contains(inside));
        Frames(overlay, Input(inside), Input(inside, pressed: [Key.R]));
        Assert.Equal(5, Entry(row.Name).Value);
    }

    [Fact] public void A_failed_save_gives_a_short_reason_that_fits_the_panel()
    {
        var overlay = Overlay(Path.Combine(dir, "missing", "folder"));
        Frames(overlay, Input(), Input(pressed: [Key.S], down: [Key.ControlLeft]));
        Assert.Equal("Not saved: folder not found", overlay.Message);
        Assert.True(TweakOverlay.ShortReason(new IOException("one very long first line of an exception text that is cut\nsecond")).Length <= 24);
        Assert.DoesNotContain('\n', TweakOverlay.ShortReason(new IOException("a\nb")));
        Assert.Equal("access denied", TweakOverlay.ShortReason(new UnauthorizedAccessException("Access to the path 'x' is denied.")));
    }

    [Fact] public void R_resets_only_without_modifiers()
    {
        table.Set("player/jump", 15);
        Frames(Overlay(), Input(), Input(pressed: [Key.Down]), Input(pressed: [Key.R], down: [Key.ControlLeft]),
            Input(pressed: [Key.R], down: [Key.ShiftLeft]));
        Assert.Equal(15, Entry("player/jump").Value);
    }

    [Fact] public void Save_needs_exactly_Ctrl()
    {
        table.Set("player/jump", 15);
        var overlay = Overlay();
        Frames(overlay, Input(), Input(pressed: [Key.S], down: [Key.ControlLeft, Key.ShiftLeft]),
            Input(pressed: [Key.S], down: [Key.ControlLeft, Key.AltLeft]));
        Assert.False(File.Exists(Path.Combine(dir, TweakTable.FileName)));
        Frames(overlay, Input(pressed: [Key.S], down: [Key.ControlLeft]));
        Assert.True(File.Exists(Path.Combine(dir, TweakTable.FileName)));
    }

    [Fact] public void Groups_values_and_watches_are_listed()
    {
        table.Set("player/jump", 15);
        table.Watch("player/height", "127");
        var overlay = Overlay();
        Frames(overlay, Input());
        Assert.Equal(["Tweaks", "PLAYER", "jump •   15", "ENEMY", "WATCH", "player/height   127"],
            overlay.LastLabels.Where(l => !l.Contains("Ctrl") && !l.Contains("Cmd") && !l.Contains("choose") && l.Trim().Length > 0));
    }
}
