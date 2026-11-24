using System.Numerics;
using Bolt.Tests.Graphics;

namespace Bolt.Tests.Text;

[Collection("GraphicsDevice")]
public class FontTests : IDisposable
{
    private readonly DeviceScope _scope;
    private readonly FakeGpuDevice _fake;

    public FontTests() => _scope = new DeviceScope(out _fake);

    public void Dispose() => _scope.Dispose();

    private static string Asset(string name) => TextureTests.Asset(name);

    [Fact]
    public void Default_font_measures_monospace_text()
    {
        var f = Font.Default;
        Assert.Equal(f.MeasureText("a").X * 3, f.MeasureText("abc").X, 3);
        Assert.Equal(f.LineHeight, f.MeasureText("abc").Y, 3);
    }

    [Fact]
    public void Newline_adds_a_line_and_width_is_the_widest_line()
    {
        var f = Font.Default; var m = f.MeasureText("abcd\nab");
        Assert.Equal(f.MeasureText("abcd").X, m.X, 3); Assert.Equal(f.LineHeight * 2, m.Y, 3);
    }

    [Fact]
    public void Carriage_return_is_ignored()
    {
        var f = Font.Default;
        Assert.Equal(f.MeasureText("ab\ncd"), f.MeasureText("ab\r\ncd"));
    }

    [Fact]
    public void Unknown_character_measures_as_question_mark() =>
        Assert.Equal(Font.Default.MeasureText("?").X, Font.Default.MeasureText("中").X, 3);

    [Fact]
    public void Empty_and_null_text_measure_zero()
    {
        Assert.Equal(Vector2.Zero, Font.Default.MeasureText("")); Assert.Equal(Vector2.Zero, Font.Default.MeasureText(null!));
    }

    [Fact]
    public void Measuring_needs_no_gpu_after_loading()
    {
        var f = Font.Default;
        int calls = _fake.Calls.Count;
        f.MeasureText("hello\nworld");
        Assert.Equal(calls, _fake.Calls.Count);
    }

    [Fact]
    public void Draw_text_emits_one_quad_per_visible_glyph_at_whole_pixels()
    {
        using var tf = new TestFrame(_fake);
        var frame = tf.Frame;
        frame.DrawText("ab c\n中", new Vector2(10.4f, 20.6f), Color.White); frame.Dispose();
        var quads = _fake.Quads();
        Assert.Equal(4, quads.Count);                                              // a, b, c, ?   (space draws nothing)
        Assert.All(quads, q => { Assert.Equal(MathF.Round(q.min.X), q.min.X); Assert.Equal(MathF.Round(q.min.Y), q.min.Y); });
        // 'a' and '?' both sit on the baseline (no descender), so their bottoms are exactly one line apart. (Comparing
        // tops, as the brief sketched, is wrong: 'a' is an x-height glyph and '?' is cap height.)
        Assert.True(quads[3].max.Y >= quads[0].max.Y + Font.Default.LineHeight - 1);
        Assert.Single(_fake.Calls, c => c.StartsWith("Draw"));                      // one atlas, one draw
    }

    [Fact]
    public void Draw_text_uses_the_given_font_atlas_and_colour()
    {
        using var font = Font.Load(Asset("any.ttf"), 20);
        using var tf = new TestFrame(_fake);
        tf.Frame.DrawText(font, "I", Vector2.Zero, Color.Red); tf.Frame.Dispose();
        Assert.Equal(Color.Red, Assert.Single(_fake.Quads()).color);
        Assert.Contains(_fake.Calls, c => c.StartsWith("Draw") && c.Contains($"tex=[{font.Atlas.Handle.Id}]"));
    }

    [Fact]
    public void Glyphs_are_baked_for_latin_1_and_uv_rects_lie_inside_the_atlas()
    {
        var f = Font.Default;
        Assert.True(f.TryGetGlyph('A', out var g));
        Assert.True(g.Source.Width > 0 && g.Source.Height > 0 && g.Advance > 0);
        Assert.True(g.Source.Right <= f.Atlas.Width && g.Source.Bottom <= f.Atlas.Height);
        Assert.True(f.TryGetGlyph('é', out _));
        Assert.False(f.TryGetGlyph('中', out _));
    }

    [Fact]
    public void Atlas_is_white_with_coverage_in_alpha_and_nearest_filtering()
    {
        _ = Font.Default;
        var create = _fake.Calls.Single(c => c.StartsWith("CreateTexture") && !c.StartsWith("CreateTexture 1x1"));
        Assert.EndsWith("Nearest Clamp", create);
        var px = _fake.LastTexturePixels;
        for (int i = 0; i < px.Length; i += 4) Assert.True(px[i] == 255 && px[i + 1] == 255 && px[i + 2] == 255);
        Assert.Contains(Enumerable.Range(0, px.Length / 4), i => px[i * 4 + 3] == 255);
        Assert.Contains(Enumerable.Range(0, px.Length / 4), i => px[i * 4 + 3] == 0);
    }

    [Fact]
    public void Default_font_is_recreated_for_a_new_device_and_never_disposed_by_users()
    {
        var first = Font.Default;
        first.Dispose();
        Assert.False(first.IsDisposed);
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("DestroyTexture"));
        Assert.Same(first, Font.Default);

        using var second = new DeviceScope(out var fake2);
        var f2 = Font.Default;
        Assert.NotSame(first, f2);
        Assert.Contains(fake2.Calls, c => c.StartsWith("CreateTexture"));
        Assert.DoesNotContain(fake2.Calls, c => c.StartsWith("DestroyTexture"));
    }

    [Fact]
    public void Load_sets_size_and_line_height()
    {
        using var f = Font.Load(Asset("any.ttf"), 26);
        Assert.Equal(26, f.Size);
        Assert.True(f.LineHeight >= 26 - 1);
        using var small = Font.Load(Asset("any.ttf"), 13);
        Assert.True(f.LineHeight > small.LineHeight);
    }

    [Fact]
    public void Disposing_a_loaded_font_frees_its_atlas()
    {
        var f = Font.Load(Asset("any.ttf"), 13);
        f.Dispose();
        Assert.True(f.IsDisposed);
        Assert.Contains(_fake.Calls, c => c.StartsWith("DestroyTexture"));
    }

    [Fact]
    public void Load_rejects_non_font_file()
    {
        var ex = Assert.Throws<InvalidDataException>(() => Font.Load(Asset("corrupt.png"), 16));
        Assert.Contains("corrupt.png", ex.Message);
        Assert.Contains("is not a TrueType font that could be read.", ex.Message);
    }

    [Fact]
    public void Load_missing_file_names_the_full_path()
    {
        var ex = Assert.Throws<FileNotFoundException>(() => Font.Load("nope/missing.ttf", 16));
        Assert.Contains(Path.GetFullPath("nope/missing.ttf"), ex.Message);
    }

    [Fact]
    public void Load_rejects_bad_size()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Font.Load(Asset("any.ttf"), 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Font.Load(Asset("any.ttf"), -3));
    }

    [Fact]
    public void Load_system_returns_null_when_the_chosen_file_has_vanished_or_is_not_a_font()
    {
        var bad = Path.Combine(Path.GetTempPath(), "bolt-not-a-font-" + Guid.NewGuid().ToString("N") + ".ttf");
        File.WriteAllBytes(bad, [1, 2, 3, 4]);
        try
        {
            var gone = Path.Combine(Path.GetTempPath(), "bolt-gone-" + Guid.NewGuid().ToString("N") + ".ttf");
            SystemFont[] fonts = [new(gone, 0, "Gone", false, false), new(bad, 0, "Bad", false, false)];
            Assert.Null(Font.LoadSystem(fonts, "Gone", 16, false, false));
            Assert.Null(Font.LoadSystem(fonts, "Bad", 16, false, false));
            Assert.Null(Font.LoadSystem(fonts, "Missing", 16, false, false));
        }
        finally { File.Delete(bad); }
    }

    [Fact]
    public void Sizes_and_cell_heights_above_2048_are_refused_before_any_memory_is_spent()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Font.Load(Asset("any.ttf"), 2049));
        Assert.Throws<ArgumentOutOfRangeException>(() => Font.Load(Asset("any.ttf"), float.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => Font.LoadForCellHeight(Asset("any.ttf"), 100000));
        Assert.Throws<ArgumentOutOfRangeException>(() => Font.LoadSystemForCellHeight("Arial", 2049));
        Assert.Throws<ArgumentOutOfRangeException>(() => Font.LoadSystem("Arial", 2049));
        Assert.Throws<ArgumentOutOfRangeException>(() => Font.LoadBitmapFont(Asset("any.ttf"), 2049));
        using var large = Font.LoadForCellHeight(Asset("any.ttf"), 300);   // inside the bound and bakeable
        Assert.True(large.CellHeight > 0);
    }

    [Fact]
    public void A_font_that_does_not_fit_the_devices_largest_texture_is_refused_with_a_clear_message()
    {
        _fake.MaxTextureSize = 64;
        var ex = Assert.Throws<InvalidDataException>(() => Font.Load(Asset("any.ttf"), 40));
        Assert.Contains("64", ex.Message);
        Assert.Contains("smaller", ex.Message);
    }

    [Theory]
    [InlineData(12)]
    [InlineData(16)]
    public void The_atlas_widens_to_a_limit_that_is_not_a_power_of_two_and_not_past_it(int size)
    {
        _fake.MaxTextureSize = 200;   // 128 doubles to 256: the width is clamped to 200 instead
        using var font = Font.Load(Asset("any.ttf"), size);
        Assert.Equal(200, font.Atlas.Width);
        Assert.True(font.Atlas.Height <= 200, $"{font.Atlas.Height}");
    }

    [Fact]
    public void Load_system_returns_null_for_a_font_that_cannot_be_packed()
    {
        _fake.MaxTextureSize = 64;
        SystemFont[] fonts = [new(Asset("any.ttf"), 0, "Big", false, false)];
        Assert.Null(Font.LoadSystem(fonts, "Big", 40, false, false));
    }

    [Fact]
    public void Load_can_be_monochrome_and_is_not_by_default()
    {
        using (Font.Load(Asset("any.ttf"), 20, monochrome: true))
        {
            var px = _fake.LastTexturePixels;
            Assert.All(Enumerable.Range(0, px.Length / 4), i => Assert.True(px[i * 4 + 3] is 0 or 255));
        }
        using (Font.Load(Asset("any.ttf"), 20))
        {
            var px = _fake.LastTexturePixels;
            Assert.Contains(Enumerable.Range(0, px.Length / 4), i => px[i * 4 + 3] is not (0 or 255));
        }
    }

    [Fact]
    public void Load_system_takes_the_monochrome_option_too()
    {
        SystemFont[] fonts = [new(Asset("any.ttf"), 0, "Any", false, false)];
        using var f = Font.LoadSystem(fonts, "Any", 20, false, false, monochrome: true)!;
        var px = _fake.LastTexturePixels;
        Assert.All(Enumerable.Range(0, px.Length / 4), i => Assert.True(px[i * 4 + 3] is 0 or 255));
    }
}
