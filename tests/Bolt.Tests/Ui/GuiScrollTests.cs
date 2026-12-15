using System.Numerics;
using Bolt.Ui;

namespace Bolt.Tests.Ui;

/// <summary>Scroll regions: a block of a fixed height whose contents scroll.</summary>
[Collection("GraphicsDevice")]
public sealed class GuiScrollTests
{
    // A bar and thumb in colours nothing else has (the built-in bar shares the panel border's colour), so the quads
    // of a colour are theirs.
    const string BarColours = "scroll.color = #ff00ff\nscroll.hover-color = #00ff00\n";

    static Color BarColor => Theme.Parse(BarColours).GetColor("scroll", null, "color");

    static Color ThumbColor => Theme.Parse(BarColours).GetColor("scroll", null, "hover-color");

    static Vector2 Centre(Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    // The built-in themes pad a scroll region; these tests of its scrolling lay its contents out flush.
    static GuiTesting Testing(int width = 1280, int height = 720)
    {
        var t = new GuiTesting(width, height);
        t.Gui.Theme = Theme.Parse("scroll.padding = 0\n" + BarColours);
        return t;
    }

    // Where RunList's region is: inside the padding of a panel at (100, 100), 400 wide.
    static Rect RegionOf(float height)
    {
        float padding = Theme.Dark.GetNumber("panel", null, "padding");
        return new Rect(100 + padding, 100 + padding, 400 - 2 * padding, height);
    }

    // The bounds of the quads of a colour drawn since a count of quads, or null when there are none.
    static Rect? BoundsOf(GuiTesting t, int before, Color color)
    {
        var quads = t.Fake.Quads().Skip(before).Where(q => q.color == color).ToList();
        if (quads.Count == 0)
            return null;
        float left = quads.Min(q => q.min.X), top = quads.Min(q => q.min.Y);
        return new Rect(left, top, quads.Max(q => q.max.X) - left, quads.Max(q => q.max.Y) - top);
    }

    sealed class Seen
    {
        public Rect Region;
        public readonly List<Rect> Labels = [];
    }

    // One frame of a panel holding a scroll region of a height with a number of labels.
    static Seen RunList(GuiTesting t, int labels, float height, GuiInput? input = null)
    {
        var seen = new Seen();
        t.Run(g =>
        {
            using (g.Panel("p", 100, 100, 400, 500))
            {
                using (g.Scroll("list", height))
                    for (int i = 0; i < labels; i++)
                    {
                        g.Label($"Item {i}");
                        seen.Labels.Add(g.LastRect);
                    }
                seen.Region = g.LastRect;
            }
        }, input);
        return seen;
    }

    static float Offset(Seen seen) => seen.Region.Y - seen.Labels[0].Y;

    static float Content(Seen seen) => seen.Labels[^1].Bottom - seen.Labels[0].Y;

    [Fact]
    public void Short_content_has_no_bar_and_no_offset()
    {
        using var t = Testing();
        RunList(t, 2, 100);
        int before = t.Fake.Quads().Count;
        var seen = RunList(t, 2, 100);
        Assert.Equal(RegionOf(100), seen.Region);
        Assert.Equal(seen.Region.Y, seen.Labels[0].Y);
        Assert.Equal(seen.Region.X, seen.Labels[0].X);
        Assert.Equal(seen.Region.Width, seen.Labels[0].Width);
        Assert.Null(BoundsOf(t, before, BarColor));
        Assert.Null(BoundsOf(t, before, ThumbColor));

        // The wheel over it moves nothing.
        RunList(t, 2, 100, GuiTesting.Input(Centre(seen.Region), wheel: -3));
        Assert.Equal(0, Offset(RunList(t, 2, 100)));
    }

    [Fact]
    public void The_wheel_scrolls_and_is_clamped()
    {
        using var t = Testing();
        RunList(t, 20, 100);
        int before = t.Fake.Quads().Count;
        var seen = RunList(t, 20, 100);
        float content = Content(seen);
        Assert.True(content > 220);
        Assert.Equal(0, Offset(seen));

        // The bar, 8 wide at the right of the region, and the content narrower by it.
        var bar = BoundsOf(t, before, BarColor);
        Assert.NotNull(bar);
        Assert.Equal(new Rect(seen.Region.Right - 8, seen.Region.Y, 8, 100), bar.Value);
        Assert.NotNull(BoundsOf(t, before, ThumbColor));
        Assert.Equal(seen.Region.Width - 8, seen.Labels[0].Width);

        // Not over the region: nothing moves.
        RunList(t, 20, 100, GuiTesting.Input(new Vector2(10, 10), wheel: -3));
        Assert.Equal(0, Offset(RunList(t, 20, 100)));

        // Toward the user scrolls down, 40 units a notch.
        RunList(t, 20, 100, GuiTesting.Input(Centre(seen.Region), wheel: -3));
        Assert.Equal(120, Offset(RunList(t, 20, 100)), 0.01f);

        RunList(t, 20, 100, GuiTesting.Input(Centre(seen.Region), wheel: -100));
        Assert.Equal(content - 100, Offset(RunList(t, 20, 100)), 0.01f);

        RunList(t, 20, 100, GuiTesting.Input(Centre(seen.Region), wheel: 1));
        Assert.Equal(content - 140, Offset(RunList(t, 20, 100)), 0.01f);

        RunList(t, 20, 100, GuiTesting.Input(Centre(seen.Region), wheel: 100));
        Assert.Equal(0, Offset(RunList(t, 20, 100)));
    }

    [Fact]
    public void Dragging_the_thumb_scrolls_proportionally()
    {
        using var t = Testing();
        RunList(t, 20, 100);
        int before = t.Fake.Quads().Count;
        var seen = RunList(t, 20, 100);
        float content = Content(seen);
        var thumb = BoundsOf(t, before, ThumbColor)!.Value;
        Assert.Equal(seen.Region.Y, thumb.Y);
        Assert.Equal(100 * 100 / content, thumb.Height, 1f);

        var grab = Centre(thumb);
        RunList(t, 20, 100, GuiTesting.Input(grab, down: true, pressed: true));
        Assert.Equal(0, Offset(RunList(t, 20, 100, GuiTesting.Input(grab, down: true))));

        // Down by 10 units: the thumb's travel is the region less the thumb, standing for the content less the region.
        float expected = 10 * (content - 100) / (100 - thumb.Height);
        var moved = RunList(t, 20, 100, GuiTesting.Input(grab + new Vector2(0, 10), down: true));
        Assert.Equal(expected, Offset(moved), 1f);

        // Far off the control the drag still follows, clamped.
        Assert.Equal(content - 100, Offset(RunList(t, 20, 100, GuiTesting.Input(new Vector2(0, 5000), down: true))),
            0.01f);
        Assert.Equal(0, Offset(RunList(t, 20, 100, GuiTesting.Input(new Vector2(0, -5000), down: true))));

        // Released: moving no longer scrolls.
        RunList(t, 20, 100, GuiTesting.Input(new Vector2(0, -5000), released: true));
        Assert.Equal(0, Offset(RunList(t, 20, 100, GuiTesting.Input(new Vector2(0, 5000)))));
    }

    [Fact]
    public void A_tap_on_the_scroll_bar_moves_the_thumb()
    {
        using var t = Testing();
        RunList(t, 20, 100);
        var seen = RunList(t, 20, 100);
        float content = Content(seen);
        float barX = seen.Region.Right - 4;

        // A tap (pressed and released in one step) beside the thumb brings the thumb's middle there, as a press does.
        RunList(t, 20, 100, GuiTesting.Input(new Vector2(barX, seen.Region.Bottom - 1), pressed: true, released: true));
        Assert.Equal(content - 100, Offset(RunList(t, 20, 100)), 0.01f);
        RunList(t, 20, 100, GuiTesting.Input(new Vector2(barX, seen.Region.Y + 50), pressed: true, released: true));
        Assert.Equal((content - 100) / 2, Offset(RunList(t, 20, 100)), 1f);
        RunList(t, 20, 100, GuiTesting.Input(new Vector2(barX, seen.Region.Y + 1), pressed: true, released: true));
        Assert.Equal(0, Offset(RunList(t, 20, 100)));
    }

    [Fact]
    public void A_scroll_region_draws_its_ground_and_pads_its_content()
    {
        using var t = Testing();
        var ground = new Color(0x10, 0x20, 0x30);
        var edge = new Color(0x40, 0x50, 0x60);

        // A clear ground draws nothing, its border neither: nothing of the theme's border colour around the region.
        t.Gui.Theme = Theme.Parse("scroll.ground-color = #00000000\nscroll.padding = 0\n");
        RunList(t, 2, 100);
        int before = t.Fake.Quads().Count;
        var plain = RunList(t, 2, 100);
        var borderColor = Theme.Dark.GetColor("scroll", null, "border-color");
        Assert.DoesNotContain(t.Fake.Quads().Skip(before), q => q.color == borderColor
            && plain.Region.Contains(q.min) && plain.Region.Contains(q.max - new Vector2(0.01f)));
        Assert.Equal(plain.Region.Y, plain.Labels[0].Y);

        t.Gui.Theme = Theme.Parse(
            "scroll.ground-color = #102030\nscroll.border-color = #405060\nscroll.padding = 10\n" + BarColours);
        RunList(t, 2, 100);
        before = t.Fake.Quads().Count;
        var seen = RunList(t, 2, 100);
        Assert.Equal(RegionOf(100), seen.Region);
        Assert.Equal(seen.Region, BoundsOf(t, before, ground));
        Assert.Equal(seen.Region, BoundsOf(t, before, edge));
        // The content is laid out inside the padding.
        Assert.Equal(new Rect(seen.Region.X + 10, seen.Region.Y + 10, seen.Region.Width - 20, seen.Labels[0].Height),
            seen.Labels[0]);

        // Scrolled to the end, the last item stops the padding above the region's bottom; the bar stays at the edge.
        RunList(t, 20, 100);
        before = t.Fake.Quads().Count;
        var full = RunList(t, 20, 100);
        Assert.Equal(full.Region.Right - 8, BoundsOf(t, before, BarColor)!.Value.X);
        Assert.Equal(full.Region.Width - 8 - 20, full.Labels[0].Width);
        RunList(t, 20, 100, GuiTesting.Input(Centre(full.Region), wheel: -100));
        var end = RunList(t, 20, 100);
        Assert.Equal(end.Region.Bottom - 10, end.Labels[^1].Bottom, 0.01f);
        RunList(t, 20, 100, GuiTesting.Input(Centre(full.Region), wheel: 100));
        var top = RunList(t, 20, 100);
        Assert.Equal(top.Region.Y + 10, top.Labels[0].Y, 0.01f);
    }

    [Fact]
    public void Contents_are_clipped_to_the_region()
    {
        using var t = Testing(1920, 1080);
        RunList(t, 20, 100);
        int before = t.Fake.DrawCalls.Count;
        var seen = RunList(t, 20, 100);
        Assert.True(seen.Labels[^1].Bottom > seen.Region.Bottom);
        var calls = t.Fake.DrawCalls.Skip(before).ToList();

        // At 1080 high a GUI unit is 1.5 pixels. The panel is at (100, 100) and 400 by 500; the region is in its
        // padding.
        var panel = new Rect(150, 150, 600, 750);
        var inside = RegionOf(100);
        var region = new Rect(inside.X * 1.5f, inside.Y * 1.5f, inside.Width * 1.5f, 150);
        Assert.Equal(inside, seen.Region);
        Assert.Contains(calls, c => c.State.Scissor == region);
        Assert.All(calls, c => Assert.True(c.State.Scissor == region || c.State.Scissor == panel,
            $"scissor {c.State.Scissor}"));

        // The labels' text is drawn under the region's scissor: no draw under the panel's has the text colour.
        var textColor = Theme.Dark.GetColor("label", null, "text-color");
        int quad = t.Fake.Quads().Count - calls.Sum(c => c.IndexCount / 6);
        var quads = t.Fake.Quads();
        foreach (var call in calls)
        {
            int count = call.IndexCount / 6;
            if (call.State.Scissor == panel)
                Assert.DoesNotContain(quads.Skip(quad).Take(count), q => q.color == textColor);
            quad += count;
        }
    }

    [Fact]
    public void A_control_scrolled_out_of_the_region_does_not_take_the_pointer()
    {
        using var t = Testing();
        Rect below = default, hidden = default;
        bool clicked = false;
        void Frame(GuiInput input) => t.Run(g =>
        {
            using (g.Panel("p", 100, 100, 400, 500))
            {
                using (g.Scroll("list", 20))
                {
                    g.Label("A");
                    if (g.Button("Hidden"))
                        clicked = true;
                    hidden = g.LastRect;
                }
                g.Label("After");
                below = g.LastRect;
            }
        }, input);
        Frame(GuiTesting.Input());
        Frame(GuiTesting.Input());
        // The hidden button lies under the label after the region; pressing there does not press it.
        Assert.True(hidden.Contains(Centre(below)));
        Frame(GuiTesting.Input(Centre(below), down: true, pressed: true));
        Frame(GuiTesting.Input(Centre(below), released: true));
        Assert.False(clicked);
    }
}
