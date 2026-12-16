using System.Numerics;
using Bolt.Ui;

namespace Bolt.Tests.Ui;

/// <summary>What the GUI draws at End: labels, boxes in their colours, clipping to panels, theme images, and the
/// number of draw calls.</summary>
[Collection("GraphicsDevice")]
public sealed class GuiDrawingTests
{
    static Vector2 Centre(Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    [Fact]
    public void A_label_draws_its_text()
    {
        using var t = new GuiTesting();
        int before = t.Fake.Quads().Count;
        t.Run(g => g.Label("ABC"));
        var quads = t.Fake.Quads().Skip(before).ToList();
        Assert.Equal(3, t.QuadsDrawn);
        Assert.All(quads, q => Assert.Equal(Theme.Dark.GetColor("label", null, "text-color"), q.color));
    }

    [Fact]
    public void A_theme_key_set_between_frames_is_seen_at_once()
    {
        using var t = new GuiTesting();
        t.Run(g => g.Label("A"));
        t.Gui.Theme["label.text-color"] = "#ff0000";
        int before = t.Fake.Quads().Count;
        t.Run(g => g.Label("A"));
        Assert.Equal(new Color(255, 0, 0), Assert.Single(t.Fake.Quads().Skip(before)).color);
        t.Gui.Theme = Theme.Light;
        before = t.Fake.Quads().Count;
        t.Run(g => g.Label("A"));
        Assert.Equal(Theme.Light.GetColor("label", null, "text-color"),
            Assert.Single(t.Fake.Quads().Skip(before)).color);
    }

    [Fact]
    public void A_menu_of_eight_controls_takes_at_most_eight_draw_calls()
    {
        using var t = new GuiTesting();
        bool music = true, sound = false;
        void Menu(Gui g)
        {
            using (g.Panel("menu", 0, 0, 300, 400, Anchor.Center))
            {
                g.Label("Main menu");
                g.Button("Play");
                g.Button("Options");
                g.CheckBox("Music", ref music);
                g.CheckBox("Sound", ref sound);
                g.Button("Credits");
                g.Label("Version 1");
                g.Button("Quit");
            }
        }
        t.Run(Menu);
        t.Run(Menu, GuiTesting.Input(new Vector2(640, 360)));
        Assert.True(t.QuadsDrawn > 8);
        Assert.InRange(t.DrawCalls, 1, 8);

        // The panel opened with its first button focused; with the focus ring showing (after a Tab) it still fits.
        Assert.Equal("menu/Play", t.Gui.FocusedId);
        int quads = t.QuadsDrawn;
        t.Run(Menu, GuiTesting.Input(new Vector2(640, 360), keysPressed: [Key.Tab], keysDown: [Key.Tab]));
        Assert.Equal("menu/Options", t.Gui.FocusedId);
        Assert.True(t.QuadsDrawn > quads);
        Assert.InRange(t.DrawCalls, 1, 8);
        t.Run(Menu, GuiTesting.Input(new Vector2(640, 360), keysPressed: [Key.Down], keysDown: [Key.Down]));
        Assert.Equal("menu/Music", t.Gui.FocusedId);
        Assert.InRange(t.DrawCalls, 1, 8);
    }

    [Fact]
    public void Hover_and_press_change_the_colour()
    {
        using var t = new GuiTesting();
        Rect button = default;
        List<Color> Colours(GuiInput input)
        {
            int before = t.Fake.Quads().Count;
            t.Run(g =>
            {
                using (g.Panel("p", 100, 100, 300, 200))
                {
                    g.Button("OK");
                    button = g.LastRect;
                }
            }, input);
            // The quads well inside the button: its box's centre and the text.
            float inset = Theme.Dark.GetNumber("button", null, "radius");
            var inner = new Rect(button.X + inset, button.Y + inset, button.Width - 2 * inset,
                button.Height - 2 * inset);
            return t.Fake.Quads().Skip(before)
                .Where(q => inner.Contains(q.min) && inner.Contains(q.max - new Vector2(0.01f)))
                .Select(q => q.color).ToList();
        }
        Colours(GuiTesting.Input());
        var normal = Colours(GuiTesting.Input(new Vector2(5, 5)));
        var hover = Colours(GuiTesting.Input(Centre(button)));
        var pressed = Colours(GuiTesting.Input(Centre(button), down: true, pressed: true));
        var theme = Theme.Dark;
        Color colour = theme.GetColor("button", null, "color");
        Color hoverColour = theme.GetColor("button", null, "hover-color");
        Assert.Contains(colour, normal);
        Assert.DoesNotContain(hoverColour, normal);
        Assert.Contains(hoverColour, hover);
        Assert.DoesNotContain(colour, hover);
        Assert.Contains(theme.GetColor("button", null, "pressed-color"), pressed);
        Assert.DoesNotContain(hoverColour, pressed);
    }

    [Fact]
    public void Text_wider_than_the_panel_is_clipped_to_it()
    {
        using var t = new GuiTesting(1920, 1080);
        float width = 0;
        int before = t.Fake.DrawCalls.Count;
        t.Run(g =>
        {
            using (g.Panel("p", 10, 20, 200, 100))
            {
                g.Label(new string('W', 150));
                width = g.Measure(new string('W', 150), "label", null).X;
            }
        });
        Assert.True(width >= 1000);
        var calls = t.Fake.DrawCalls.Skip(before).ToList();
        Assert.NotEmpty(calls);
        // At 1080 high a GUI unit is 1.5 pixels.
        Assert.All(calls, c => Assert.Equal(new Rect(15, 30, 300, 150), c.State.Scissor));
    }

    [Fact]
    public void Nothing_is_drawn_before_End()
    {
        using var t = new GuiTesting();
        int quads = -1, calls = -1;
        t.Run(g =>
        {
            using (g.Panel("p", 100, 100, 300, 200))
            {
                g.Button("OK");
                g.Label("Hello");
            }
            quads = t.Frame.QuadsDrawn;
            calls = t.Frame.DrawCalls;
        });
        Assert.Equal(0, quads);
        Assert.Equal(0, calls);
        Assert.True(t.QuadsDrawn > 0);
    }

    [Fact]
    public void A_theme_image_is_drawn_as_nine_slices()
    {
        string folder = Directory.CreateTempSubdirectory("bolt-gui-").FullName;
        try
        {
            GuiTesting.WritePng(Path.Combine(folder, "skin.png"), 32, 32, new Color(10, 200, 30));
            string file = Path.Combine(folder, "theme.txt");
            File.WriteAllText(file, "panel.image = skin.png 8\n");
            using var t = new GuiTesting();
            t.Gui.Theme = Theme.Load(file);
            int before = t.Fake.Quads().Count;
            t.Run(g =>
            {
                using (g.Panel("p", 100, 100, 300, 200)) { }
            });
            t.Run(g =>
            {
                using (g.Panel("p", 100, 100, 300, 200)) { }
            });
            Assert.Single(t.Fake.Calls, c => c.StartsWith("CreateTexture 32x32", StringComparison.Ordinal));
            Assert.Equal(9, t.QuadsDrawn);
            Assert.Equal(1, t.DrawCalls);
            var quads = t.Fake.QuadVertices().Skip(before).TakeLast(9).ToList();
            Assert.All(quads, q => Assert.Equal(new Color(255, 255, 255), q[0].Color));
            var uvs = t.Fake.QuadUvs().Skip(before).TakeLast(9).ToList();
            Assert.Contains((Vector2.Zero, new Vector2(0.25f, 0.25f)), uvs);
            Assert.Contains((new Vector2(0.75f, 0.75f), Vector2.One), uvs);
            var bounds = t.Fake.Quads().Skip(before).TakeLast(9).ToList();
            Assert.Equal(new Vector2(100, 100), new Vector2(bounds.Min(q => q.min.X), bounds.Min(q => q.min.Y)));
            Assert.Equal(new Vector2(400, 300), new Vector2(bounds.Max(q => q.max.X), bounds.Max(q => q.max.Y)));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void A_missing_theme_image_names_the_key_and_path()
    {
        string folder = Directory.CreateTempSubdirectory("bolt-gui-").FullName;
        try
        {
            string file = Path.Combine(folder, "theme.txt");
            File.WriteAllText(file, "panel.image = none.png 8\n");
            using var t = new GuiTesting();
            t.Gui.Theme = Theme.Load(file);
            bool panelDone = false;
            var e = Assert.Throws<InvalidOperationException>(() => t.Run(g =>
            {
                using (g.Panel("p", 100, 100, 300, 200)) { }
                panelDone = true;
            }));
            Assert.True(panelDone);
            Assert.Contains("panel.image", e.Message);
            Assert.Contains(Path.Combine(folder, "none.png"), e.Message);

            // The GUI is not stuck: the next frame begins and throws the same way at its End.
            Assert.Throws<InvalidOperationException>(() => t.Run(g =>
            {
                using (g.Panel("p", 100, 100, 300, 200)) { }
            }));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void A_huge_radius_builds_a_small_texture_and_the_default_radius_is_shared_by_children()
    {
        using (var t = new GuiTesting())
        {
            t.Gui.Theme = Theme.Parse("button.radius = 0\nbutton.border = 0");
            Rect rect = default;
            void Frame() => t.Run(g =>
            {
                g.Button("OK");
                rect = g.LastRect;
            });
            Frame();
            t.Gui.Theme["button.radius"] = "9999";
            int before = t.Fake.Calls.Count;
            int quads = t.Fake.Quads().Count;
            Frame();
            Assert.True(t.QuadsDrawn > 0);
            string created = Assert.Single(t.Fake.Calls.Skip(before),
                c => c.StartsWith("CreateTexture ", StringComparison.Ordinal));
            var (width, height) = SizeOf(created);
            // The texture is a filled box and a ring side by side, each a square of the corner's twice plus one, and
            // the corner is at most 64 pixels.
            Assert.InRange(height, 1, 2 * 64 + 1);
            Assert.InRange(width, 1, 2 * (2 * 64 + 1) + 1);
            // Its corners shrink to fit the button.
            var drawn = t.Fake.Quads().Skip(quads).ToList();
            Assert.Equal(rect.X, drawn.Min(q => q.min.X));
            Assert.Equal(rect.Bottom, drawn.Max(q => q.max.Y));
        }

        // Under the default radius, the ticked check box, slider bar, fill and thumb, the selection and the caret are
        // drawn from the box texture of their parents: one box texture in all.
        using (var t = new GuiTesting())
        {
            int before = t.Fake.Calls.Count;
            OptionsPanel(t);
            var boxes = t.Fake.Calls.Skip(before).Where(c => c.StartsWith("CreateTexture ", StringComparison.Ordinal))
                .Select(SizeOf).Where(s => s.Width == 2 * s.Height + 1).ToList();
            // A square of the corner's twice plus one, the fill and the ring side by side.
            int side = 2 * (int)Theme.Dark.GetNumber("checkbox", null, "radius") + 1;
            Assert.Equal((2 * side + 1, side), Assert.Single(boxes));
        }
    }

    static (int Width, int Height) SizeOf(string createTexture)
    {
        string[] size = createTexture.Split(' ')[1].Split('x');
        return (int.Parse(size[0]), int.Parse(size[1]));
    }

    // Runs frames of an options panel (a slider, a ticked check box, a text field and two buttons) until the field has
    // the keys and its text selected; the last frame is the one to look at. Returns the field's box.
    static Rect OptionsPanel(GuiTesting t)
    {
        bool music = true;
        float volume = 0.5f;
        string name = "Player";
        Rect field = default;
        void Options(Gui g)
        {
            using (g.Panel("options", 0, 0, 500, 300, Anchor.Center))
            {
                g.Slider("Volume", ref volume, 0, 1);
                g.CheckBox("Music", ref music);
                g.TextField("Name", ref name);
                field = g.LastRect;
                using (g.Row())
                {
                    g.Button("OK");
                    g.Button("Cancel");
                }
            }
        }
        t.Run(Options);
        var at = new Vector2(field.Right - 4, field.Y + field.Height / 2) * t.Gui.Scale;
        t.Run(Options, GuiTesting.Input(at, pressed: true, released: true));
        var away = new Vector2(5, 5);
        t.Run(Options, GuiTesting.Input(away, keysPressed: [Key.A], keysDown: [Key.A, Key.ControlLeft]));
        t.Run(Options, GuiTesting.Input(away));
        Assert.True(t.Gui.WantsKeys);
        return field;
    }

    [Fact]
    public void A_full_options_panel_stays_within_eight_draw_calls()
    {
        using var t = new GuiTesting();
        int before = t.Fake.Quads().Count;
        var field = OptionsPanel(t);
        // The selection is drawn: a quad of the fill colour inside the field.
        var fill = Theme.Dark.GetColor("textfield", null, "fill-color");
        var last = t.Fake.Quads().TakeLast(t.QuadsDrawn).ToList();
        float scale = t.Gui.Scale;
        var box = new Rect(field.X * scale, field.Y * scale, field.Width * scale, field.Height * scale);
        Assert.Contains(last, q => q.color == fill && box.Contains(q.min) && box.Contains(q.max));
        Assert.True(t.QuadsDrawn > 8);
        Assert.InRange(t.DrawCalls, 1, 8);
    }

    // Ruling R8: a theme that restyles the accent with the global fill-color alone gets the text selection at half that
    // colour's alpha, so the selected text stays readable; the text field's own fill-color is drawn as it is.
    [Theory]
    [InlineData("fill-color = #c04080", 0x80)]
    [InlineData("fill-color = #c0408080", 0x40)]
    [InlineData("textfield.fill-color = #c04080", 0xff)]
    [InlineData("fill-color = #102030\ntextfield.fill-color = #c04080", 0xff)]
    [InlineData("fill-color = #102030\ntextfield.fill-color = #c0408060", 0x60)]
    public void A_global_fill_color_draws_the_selection_at_half_its_alpha(string text, int alpha)
    {
        using var t = new GuiTesting();
        t.Gui.Theme = Theme.Parse(text);
        var field = OptionsPanel(t);
        var last = t.Fake.Quads().TakeLast(t.QuadsDrawn).ToList();
        float scale = t.Gui.Scale;
        var box = new Rect(field.X * scale, field.Y * scale, field.Width * scale, field.Height * scale);
        var selection = new Color(0xc0, 0x40, 0x80, (byte)alpha);
        Assert.Contains(last, q => q.color == selection && box.Contains(q.min) && box.Contains(q.max));
    }

    [Fact]
    public void Fonts_and_box_textures_age_by_GUI_frames_not_by_every_frame_begun()
    {
        using var t = new GuiTesting();
        t.Gui.Theme = Theme.Parse("label.big.font = builtin 40\ncheckbox.radius = 3");
        bool check = true;
        void Rare(Gui g)
        {
            g.Label("Big", "big");
            g.CheckBox("Check", ref check);
        }
        t.Run(g => { Rare(g); g.Button("OK"); });
        // Frames begun elsewhere (a Blitz program's DrawInto begins one each) do not age the GUI's caches.
        for (int i = 0; i < 200; i++)
        {
            t.Frame.Begin(t.Width, t.Height, null);
            t.Frame.Dispose();
        }
        int before = t.Fake.Calls.Count;
        t.Run(g => g.Button("OK"));
        Assert.DoesNotContain(t.Fake.Calls.Skip(before), c => c.StartsWith("DestroyTexture", StringComparison.Ordinal));
        before = t.Fake.Calls.Count;
        t.Run(Rare);
        Assert.DoesNotContain(t.Fake.Calls.Skip(before), c => c.StartsWith("CreateTexture", StringComparison.Ordinal));
    }
}
