using System.Numerics;
using Bolt.Ui;

namespace Bolt.SmokeTests;

/// <summary>
/// The GUI's built-in looks pinned by pictures (<see cref="PictureBaseline"/>): a gallery of every control in the
/// states the approved mockup shows, drawn in the dark and the light theme over a dark and a bright game picture (two
/// of the Island stops), at 1280x720 and, dark only, at 640x480 where one GUI unit is one pixel. The states are forced
/// with scripted <see cref="GuiInput"/> and a fixed time, so the spinner and the caret stand still. A GUI has one
/// pointer, so the pressed button is drawn by a second GUI over the first's, in a clear panel at the same place.
/// Drawn into a render target of the picture's size; opens the shared window of the "Gpu" collection.
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class GuiLookTests(GpuFixture fixture)
{
    private const double Time = 1.0;
    private const string Dark = "Gui/Backdrops/stop-1-cave.png", Bright = "Gui/Backdrops/stop-4-forest.png";

    private static void Gpu(Action test) => GpuThread.Run(test);

    [Theory, InlineData("dark"), InlineData("light")]
    public void The_gallery_matches_its_baseline(string theme) =>
        Gpu(() => Check($"gui-{theme}-gallery", theme, Dark, 1280, 720));

    [Theory, InlineData("dark"), InlineData("light")]
    public void The_gallery_over_a_bright_scene_matches_its_baseline(string theme) =>
        Gpu(() => Check($"gui-{theme}-gallery-bright", theme, Bright, 1280, 720));

    [Fact]
    public void The_gallery_at_640_by_480_matches_its_baseline() =>
        Gpu(() => Check("gui-dark-gallery-640", "dark", Dark, 640, 480));

    private void Check(string name, string themeName, string backdropFile, int width, int height)
    {
        var pixels = Draw(themeName, backdropFile, width, height);
        PictureBaseline.Check(name, pixels, width, height);
    }

    /// <summary>The values the gallery's controls show.</summary>
    private sealed class Values
    {
        public bool Music = true, Subtitles;
        public float Volume = 60;
        public string Name = "Player One";
    }

    /// <summary>Where the gallery's controls landed in the first frame, for the scripted pointer.</summary>
    private sealed class Places
    {
        public Rect NameBox, Hover, Pressed;
    }

    private Color[] Draw(string themeName, string backdropFile, int width, int height)
    {
        Theme Make() => themeName == "dark" ? Theme.Dark : Theme.Light;
        bool small = width < 1000;
        var overlayTheme = Make();
        overlayTheme["panel.clear.color"] = "#00000000";
        overlayTheme["panel.clear.border-color"] = "#00000000";
        overlayTheme["panel.clear.border"] = "0";
        overlayTheme["panel.clear.padding"] = "0";
        var options = new Gui { Theme = Make() };
        var states = new Gui { Theme = Make() };
        var pressed = new Gui { Theme = overlayTheme };
        var values = new Values();
        var places = new Places();

        using var backdrop = Texture.Load(Path.Combine(AppContext.BaseDirectory, backdropFile));
        using var target = RenderTarget.Create(width, height);
        var tab = new HashSet<Key> { Key.Tab };
        var left = new HashSet<Key> { Key.Left };
        var shift = new HashSet<Key> { Key.ShiftLeft };
        var none = new HashSet<Key>();

        // Frame 0 lays out with the pointer away. Frame 1: a tap at the end of the name field gives it the keys, the
        // pointer rests on Hover in the states panel and presses Pressed in the overlay. Frames 2 to 4: Shift+Left
        // selects "One" in the field; frames 2 to 5: Tab moves the states panel's focus to Focused (Normal, Hover,
        // Pressed, Focused). Frame 6 is the picture.
        const int Frames = 7;
        Color[] pixels = new Color[width * height];
        var away = new Vector2(width - 2, height - 2);
        for (int i = 0; i < Frames; i++)
        {
            using var frame = fixture.Window.BeginFrame(Color.Black);
            frame.SetTarget(target);
            frame.Clear(Color.Black);
            frame.DrawTexture(backdrop, new Rect(0, 0, backdrop.Width, backdrop.Height), new Rect(0, 0, width, height));

            var optionsInput = new GuiInput { Time = Time, Pointer = away };
            if (i >= 1)
            {
                var tap = new Vector2(places.NameBox.Right - 4, places.NameBox.Y + places.NameBox.Height / 2);
                optionsInput = optionsInput with
                {
                    Pointer = tap, PointerPressed = i == 1, PointerReleased = i == 1,
                    KeysPressed = i is >= 2 and <= 4 ? left : none, KeysDown = i is >= 2 and <= 4 ? shift : none,
                };
            }
            options.Begin(frame, optionsInput);
            DrawOptions(options, values, places, small);
            options.End();

            var statesInput = new GuiInput
            {
                Time = Time,
                Pointer = i >= 1 ? Centre(places.Hover) : away,
                KeysPressed = i is >= 2 and <= 5 ? tab : none,
            };
            states.Begin(frame, statesInput);
            DrawStates(states, places, small);
            states.End();

            if (i >= 1)
            {
                pressed.Begin(frame, new GuiInput
                {
                    Time = Time, Pointer = Centre(places.Pressed), PointerDown = true, PointerPressed = i == 1,
                });
                using (pressed.Panel("pressed", places.Pressed.X, places.Pressed.Y, places.Pressed.Width,
                           places.Pressed.Height, Anchor.TopLeft, "clear"))
                    pressed.Button("Pressed");
                pressed.End();
            }

            if (i == Frames - 1)
                frame.ReadPixels(0, 0, width, height, pixels);
        }
        fixture.Window.BeginFrame().Dispose();
        return pixels;
    }

    private static Vector2 Centre(Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    // The options panel: a title, check boxes on and off, a slider at 60, a name field with the caret and a selection,
    // a loading line (the spinner and a progress bar at 72 %), and Quit (danger), Back and Apply (primary).
    private static void DrawOptions(Gui gui, Values values, Places places, bool small)
    {
        var (x, y, w, h) = small ? (12f, 68f, 348f, 344f) : (150f, 188f, 500f, 344f);
        using (gui.Panel("options", x, y, w, h))
        {
            gui.Label("Options", "title");
            gui.Label("AUDIO AND TEXT", "muted");
            gui.CheckBox("Music", ref values.Music);
            gui.CheckBox("Subtitles", ref values.Subtitles);
            gui.Slider("Volume", ref values.Volume, 0, 100);
            gui.Label("PLAYER", "muted");
            gui.TextField("Name", ref values.Name);
            // The field's rectangle includes its text; the tap goes near the right end, inside the box.
            places.NameBox = gui.LastRect;
            using (gui.Row())
            {
                gui.Spinner();
                gui.Label("Loading");
                gui.Progress(0.72f);
            }
            using (gui.Row())
            {
                gui.Button("Quit", "danger");
                gui.Button("Back");
                gui.Button("Apply", "primary");
            }
        }
    }

    // The states panel: buttons normal, hover, pressed (drawn again by the overlay GUI) and focused, then the save
    // slots, a scroll region of four rows with its bar.
    private static void DrawStates(Gui gui, Places places, bool small)
    {
        var (x, y, w, h) = small ? (372f, 68f, 256f, 287f) : (680f, 188f, 450f, 244f);
        using (gui.Panel("states", x, y, w, h))
        {
            gui.Label("Button states", "title");
            using (small ? gui.Grid(2) : gui.Row())
            {
                gui.Button("Normal");
                gui.Button("Hover");
                places.Hover = gui.LastRect;
                gui.Button("Pressed");
                places.Pressed = gui.LastRect;
                gui.Button("Focused");
            }
            gui.Label("SAVE SLOTS", "muted");
            using (gui.Scroll("slots", 84))
            {
                (string Slot, string What)[] rows =
                [
                    ("Slot 1", "Cave, 2h 14m"), ("Slot 2", "Forest, 1h 52m"), ("Slot 3", "Shallows, 48m"),
                    ("Slot 4", "Empty"),
                ];
                foreach (var (slot, what) in rows)
                    using (gui.Row())
                    {
                        gui.Label(slot);
                        gui.Label(what, "muted");
                    }
            }
        }
    }
}
