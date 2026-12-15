using System.Numerics;
using Bolt.Ui;

namespace Bolt.Tests.Ui;

/// <summary>Sliders, progress bars, the spinner and images.</summary>
[Collection("GraphicsDevice")]
public sealed class GuiValueTests
{
    static Vector2 Centre(Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    static Color TextColor => Theme.Dark.GetColor("slider", null, "text-color");

    // The slider tests find the fill by its colour, so it gets one of its own: in the built-in themes the fill-color
    // equals the focus-color, which the focus ring is drawn in.
    static readonly Color SliderFill = new(0x13, 0xa0, 0x5f, 0xff);

    static GuiTesting SliderTesting()
    {
        var t = new GuiTesting();
        t.Gui.Theme = Theme.Parse("slider.fill-color = #13a05f");
        Assert.NotEqual(SliderFill, t.Gui.Theme.GetColor("slider", null, "focus-color"));
        Assert.NotEqual(SliderFill, t.Gui.Theme.GetColor("slider", null, "text-color"));
        return t;
    }

    // The bounds of the quads of a colour drawn in the last Run, or null when there are none.
    static Rect? BoundsOf(GuiTesting t, int before, Color color)
    {
        var quads = t.Fake.Quads().Skip(before).Where(q => q.color == color).ToList();
        if (quads.Count == 0)
            return null;
        float left = quads.Min(q => q.min.X), top = quads.Min(q => q.min.Y);
        return new Rect(left, top, quads.Max(q => q.max.X) - left, quads.Max(q => q.max.Y) - top);
    }

    // One frame of a slider with no label (its whole rectangle is the track) in a panel. Returns what it returned.
    static bool RunSlider(GuiTesting t, ref float value, float min, float max, GuiInput input, out Rect rect)
    {
        bool changed = false;
        float v = value;
        Rect r = default;
        t.Run(g =>
        {
            using (g.Panel("p", 100, 100, 400, 200))
            {
                changed = g.Slider("##v", ref v, min, max);
                r = g.LastRect;
            }
        }, input);
        value = v;
        rect = r;
        return changed;
    }

    [Fact]
    public void Pressing_the_track_sets_the_value_at_the_pointer()
    {
        using var t = SliderTesting();
        float value = 0;
        Assert.False(RunSlider(t, ref value, 0, 1, GuiTesting.Input(), out var rect));
        Assert.Equal(0, value);
        bool changed = RunSlider(t, ref value, 0, 1, GuiTesting.Input(Centre(rect), down: true, pressed: true), out _);
        Assert.True(changed);
        Assert.Equal(0.5f, value, 0.01f);

        // Drawn at 0.5: the fill (the slider's fill-color) runs from the track's start to the thumb's centre.
        int before = t.Fake.Quads().Count;
        RunSlider(t, ref value, 0, 1, GuiTesting.Input(Centre(rect), down: true), out _);
        var fill = BoundsOf(t, before, SliderFill);
        var thumb = BoundsOf(t, before, TextColor);
        Assert.NotNull(fill);
        Assert.NotNull(thumb);
        Assert.Equal(rect.X, fill.Value.X);
        Assert.Equal(Centre(thumb.Value).X, fill.Value.Right, 1f);
        Assert.Equal(Centre(rect).X, fill.Value.Right, 1f);
    }

    [Fact]
    public void A_tap_pressed_and_released_in_one_step_sets_the_value()
    {
        using var t = SliderTesting();
        float value = 0;
        RunSlider(t, ref value, 0, 1, GuiTesting.Input(), out var rect);
        Assert.True(RunSlider(t, ref value, 0, 1, GuiTesting.Input(Centre(rect), pressed: true, released: true),
            out _));
        Assert.Equal(0.5f, value, 0.01f);
        // Released: moving no longer changes it.
        Assert.False(RunSlider(t, ref value, 0, 1, GuiTesting.Input(new Vector2(5000, 700)), out _));
    }

    [Fact]
    public void Dragging_off_the_control_keeps_following()
    {
        using var t = SliderTesting();
        float value = 2;
        RunSlider(t, ref value, 2, 4, GuiTesting.Input(), out var rect);
        RunSlider(t, ref value, 2, 4, GuiTesting.Input(Centre(rect), down: true, pressed: true), out _);
        Assert.Equal(3, value, 0.01f);
        Assert.True(RunSlider(t, ref value, 2, 4, GuiTesting.Input(new Vector2(5000, 700), down: true), out _));
        Assert.Equal(4, value);
        RunSlider(t, ref value, 2, 4, GuiTesting.Input(new Vector2(-5000, 0), down: true), out _);
        Assert.Equal(2, value);

        // Released: moving no longer changes it.
        RunSlider(t, ref value, 2, 4, GuiTesting.Input(new Vector2(-5000, 0), released: true), out _);
        Assert.False(RunSlider(t, ref value, 2, 4, GuiTesting.Input(new Vector2(5000, 700)), out _));
        Assert.Equal(2, value);
    }

    [Fact]
    public void The_value_is_clamped_and_min_max_may_be_swapped()
    {
        using var t = SliderTesting();
        float value = 5;
        RunSlider(t, ref value, 0, 1, GuiTesting.Input(), out var rect);
        int before = t.Fake.Quads().Count;
        Assert.False(RunSlider(t, ref value, 0, 1, GuiTesting.Input(), out _));
        Assert.Equal(5, value);
        // Drawn as 1: the thumb (text colour) reaches the track's right end.
        var thumb = BoundsOf(t, before, TextColor);
        Assert.NotNull(thumb);
        Assert.Equal(rect.Right, thumb.Value.Right);

        value = 0.2f;
        var threeQuarters = new Vector2(rect.X + rect.Width * 0.75f, rect.Y + rect.Height / 2);
        RunSlider(t, ref value, 1, 0, GuiTesting.Input(threeQuarters, down: true, pressed: true), out _);
        Assert.InRange(value, 0.70f, 0.80f);
        RunSlider(t, ref value, 1, 0, GuiTesting.Input(new Vector2(5000, 0), down: true), out _);
        Assert.Equal(1, value);
    }

    [Fact]
    public void Progress_is_clamped()
    {
        using var t = new GuiTesting();
        Rect rect = default;
        var fill = Theme.Dark.GetColor("progress", null, "fill-color");
        int before = t.Fake.Quads().Count;
        t.Run(g =>
        {
            g.Progress(-1);
            rect = g.LastRect;
        });
        Assert.Null(BoundsOf(t, before, fill));
        Assert.True(rect.Width > 0 && rect.Height > 0);

        before = t.Fake.Quads().Count;
        t.Run(g => g.Progress(2));
        Assert.Equal(rect, BoundsOf(t, before, fill));

        before = t.Fake.Quads().Count;
        t.Run(g => g.Progress(0.5f));
        var half = BoundsOf(t, before, fill);
        Assert.NotNull(half);
        Assert.Equal(rect.Width / 2, half.Value.Width, 1f);
    }

    [Fact]
    public void The_spinner_turns_with_time()
    {
        using var t = new GuiTesting();
        Vector2 Bright(double time)
        {
            Rect rect = default;
            int before = t.Fake.Quads().Count;
            t.Run(g =>
            {
                using (g.Row())
                {
                    g.Spinner();
                    rect = g.LastRect;
                }
            }, GuiTesting.Input(time: time));
            var dot = BoundsOf(t, before, Theme.Dark.GetColor("spinner", null, "text-color"));
            Assert.NotNull(dot);
            return Centre(dot.Value) - Centre(rect);
        }
        // Dot 0 is at the top; the dots go clockwise, so dot 2 is at the right.
        var top = Bright(0);
        Assert.Equal(0, top.X, 1f);
        Assert.True(top.Y < -2);
        var right = Bright(0.25);
        Assert.Equal(0, right.Y, 1f);
        Assert.True(right.X > 2);
        Assert.Equal(top, Bright(1.0), new Vec2Comparer());
    }

    sealed class Vec2Comparer : IEqualityComparer<Vector2>
    {
        public bool Equals(Vector2 a, Vector2 b) => Vector2.Distance(a, b) < 0.5f;
        public int GetHashCode(Vector2 v) => 0;
    }

    [Fact]
    public void An_anim_image_picks_its_frame_by_time()
    {
        using var t = new GuiTesting();
        using var texture = Texture.Create(32, 8);
        Rect[] frames = [new(0, 0, 8, 8), new(8, 0, 8, 8), new(16, 0, 8, 8), new(24, 0, 8, 8)];
        (Vector2 Min, Vector2 Max) Uv(double time)
        {
            int before = t.Fake.QuadUvs().Count;
            t.Run(g => g.AnimImage(texture, frames, 10), GuiTesting.Input(time: time));
            return Assert.Single(t.Fake.QuadUvs().Skip(before));
        }
        Assert.Equal((new Vector2(0.75f, 0), new Vector2(1, 1)), Uv(0.35));
        Assert.Equal((new Vector2(0, 0), new Vector2(0.25f, 1)), Uv(0.45));
    }

    [Fact]
    public void An_image_takes_its_source_size()
    {
        using var t = new GuiTesting();
        using var texture = Texture.Create(64, 64);
        Rect source = default, whole = default;
        int before = t.Fake.Quads().Count;
        t.Run(g =>
        {
            using (g.Column())
            {
                g.Image(texture, new Rect(0, 0, 32, 16));
                source = g.LastRect;
                g.Image(texture);
                whole = g.LastRect;
            }
        });
        Assert.Equal(16, source.Height);
        Assert.Equal(64, whole.Height);
        // Drawn at its natural size, not stretched over the column.
        var quads = t.Fake.Quads().Skip(before).ToList();
        Assert.Equal(2, quads.Count);
        Assert.Equal(new Vector2(32, 16), quads[0].max - quads[0].min);
        Assert.Equal(new Vector2(64, 64), quads[1].max - quads[1].min);
    }
}
