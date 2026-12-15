using Bolt.Ui;

namespace Bolt.Tests.Ui;

/// <summary>The GUI core: panels and their anchors, columns, rows and grids, the scale, ids and per-id state.</summary>
[Collection("GraphicsDevice")]
public sealed class GuiLayoutTests
{
    [Fact]
    public void A_top_left_panel_starts_where_asked()
    {
        using var t = new GuiTesting();
        Rect panel = default;
        t.Run(g =>
        {
            using (g.Panel("p", 10, 20, 300, 200)) { }
            panel = g.LastRect;
        });
        Assert.Equal(new Rect(10, 20, 300, 200), panel);
    }

    [Fact]
    public void A_centred_panel_is_in_the_middle()
    {
        using var t = new GuiTesting();
        Rect panel = default;
        t.Run(g =>
        {
            using (g.Panel("p", 0, 0, 400, 300, Anchor.Center)) { }
            panel = g.LastRect;
        });
        Assert.Equal(new Rect(440, 210, 400, 300), panel);
    }

    [Fact]
    public void A_bottom_right_panel_measures_inward()
    {
        using var t = new GuiTesting();
        Rect panel = default;
        t.Run(g =>
        {
            using (g.Panel("p", 10, 20, 100, 50, Anchor.BottomRight)) { }
            panel = g.LastRect;
        });
        Assert.Equal(new Rect(1170, 650, 100, 50), panel);
    }

    [Fact]
    public void Labels_stack_in_a_column_with_spacing()
    {
        using var t = new GuiTesting();
        Rect first = default, second = default, panel = default;
        t.Run(g =>
        {
            using (g.Panel("p", 10, 20, 300, 200))
            {
                g.Label("One");
                first = g.LastRect;
                g.Label("Two");
                second = g.LastRect;
            }
            panel = g.LastRect;
        });
        float padding = t.Gui.Theme.GetNumber("panel", null, "padding");
        float spacing = t.Gui.Theme.GetNumber("panel", null, "spacing");
        Assert.True(first.Height > 0);
        Assert.Equal(first.Bottom + spacing, second.Top);
        Assert.Equal(panel.Y + padding, first.Top);
        Assert.Equal(panel.X + padding, first.X);
        Assert.Equal(panel.X + padding, second.X);
        Assert.Equal(300 - 2 * padding, first.Width);
        Assert.Equal(300 - 2 * padding, second.Width);
    }

    [Fact]
    public void A_row_places_labels_side_by_side()
    {
        using var t = new GuiTesting();
        Rect a = default, b = default;
        t.Run(g =>
        {
            using (g.Panel("p", 10, 20, 300, 200))
            using (g.Row())
            {
                g.Label("A");
                a = g.LastRect;
                g.Label("B");
                b = g.LastRect;
            }
        });
        Assert.True(a.Width > 0 && a.Width < 50);
        Assert.Equal(a.Right + t.Gui.Theme.GetNumber("row", null, "spacing"), b.X);
        Assert.Equal(a.Top, b.Top);
    }

    [Fact]
    public void A_grid_fills_equal_columns_row_by_row()
    {
        using var t = new GuiTesting();
        Rect first = default, second = default, third = default;
        t.Run(g =>
        {
            using (g.Panel("p", 10, 20, 300, 200))
            using (g.Grid(2))
            {
                g.Label("First");
                first = g.LastRect;
                g.Label("Second\nline");
                second = g.LastRect;
                g.Label("Third");
                third = g.LastRect;
            }
        });
        float spacing = t.Gui.Theme.GetNumber("grid", null, "spacing");
        float w = 300 - 2 * t.Gui.Theme.GetNumber("panel", null, "padding");
        float c = (w - spacing) / 2;
        Assert.Equal(first.X + c + spacing, second.X, 3);
        Assert.Equal(first.Top, second.Top);
        Assert.Equal(first.X, third.X);
        Assert.True(second.Bottom > first.Bottom);
        Assert.Equal(MathF.Max(first.Bottom, second.Bottom) + spacing, third.Top);
    }

    [Fact]
    public void The_scale_follows_the_frame_height_but_never_drops_below_one()
    {
        using var t = new GuiTesting(1280, 1080);
        t.Run(_ => { });
        Assert.Equal(1.5f, t.Gui.Scale);
        t.Width = 640;
        t.Height = 480;
        t.Run(_ => { });
        Assert.Equal(1f, t.Gui.Scale);
    }

    [Fact]
    public void A_resized_frame_keeps_a_centred_panel_centred()
    {
        using var t = new GuiTesting();
        Rect before = default, after = default;
        t.Run(g =>
        {
            using (g.Panel("p", 0, 0, 400, 300, Anchor.Center)) { }
            before = g.LastRect;
        });
        t.Width = 1920;
        t.Height = 1080;
        t.Run(g =>
        {
            using (g.Panel("p", 0, 0, 400, 300, Anchor.Center)) { }
            after = g.LastRect;
        });
        Assert.Equal(before, after);
        Assert.Equal(1.5f, t.Gui.Scale);
    }

    [Fact]
    public void Ids_are_the_text_within_the_panel_path()
    {
        using var t = new GuiTesting();
        string volume = "", play = "";
        t.Run(g =>
        {
            using (g.Panel("options", 0, 0, 300, 200))
            {
                volume = g.IdOf("Volume");
                play = g.IdOf("Play##2");
            }
        });
        Assert.Equal("options/Volume", volume);
        Assert.Equal("options/Play##2", play);
        Assert.Equal("Play", Gui.TextOf("Play##2"));
        Assert.Equal("Volume", Gui.TextOf("Volume"));
    }

    [Fact]
    public void Repeated_text_is_told_apart_by_order()
    {
        using var t = new GuiTesting();
        string first = "", second = "", alone = "";
        t.Run(g =>
        {
            using (g.Panel("p", 0, 0, 300, 200))
            {
                first = g.IdOf("OK");
                second = g.IdOf("OK");
            }
        });
        t.Run(g =>
        {
            using (g.Panel("p", 0, 0, 300, 200))
                alone = g.IdOf("OK");
        });
        Assert.Equal("p/OK", first);
        Assert.Equal("p/OK#2", second);
        Assert.Equal("p/OK", alone);
    }

    [Fact]
    public void State_of_an_id_unseen_for_120_frames_is_dropped()
    {
        using var t = new GuiTesting();
        object? kept = null, sameAt119 = null, newAt120 = null;
        t.Run(g => kept = g.StateOf<object>("p/x"));
        for (int i = 0; i < 119; i++)
            t.Run(_ => { });
        t.Run(g => sameAt119 = g.StateOf<object>("p/x"));
        Assert.Same(kept, sameAt119);

        for (int i = 0; i < 120; i++)
            t.Run(_ => { });
        t.Run(g => newAt120 = g.StateOf<object>("p/x"));
        Assert.NotNull(newAt120);
        Assert.NotSame(kept, newAt120);
    }

    [Fact]
    public void An_unclosed_block_is_reported_at_End()
    {
        using var t = new GuiTesting();
        t.Frame.Begin(1280, 720, null);
        t.Gui.Begin(t.Frame, GuiTesting.Input());
        t.Gui.Panel("p", 0, 0, 100, 100);
        var e = Assert.Throws<InvalidOperationException>(() => t.Gui.End());
        Assert.Contains("\"p\"", e.Message);
        t.Frame.Dispose();

        // The GUI is usable again after the report, and Begin without End is reported too.
        t.Run(_ => { });
        t.Frame.Begin(1280, 720, null);
        t.Gui.Begin(t.Frame, GuiTesting.Input());
        Assert.Throws<InvalidOperationException>(() => t.Gui.Begin(t.Frame, GuiTesting.Input()));
        t.Frame.Dispose();
    }
}
