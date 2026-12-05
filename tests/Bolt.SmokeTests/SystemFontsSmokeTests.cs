using System.Diagnostics;
using System.Numerics;
using Xunit.Abstractions;

namespace Bolt.SmokeTests;

/// <summary>Finds and loads fonts installed on this Windows machine. Opens windows on screen.</summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class SystemFontsSmokeTests(GpuFixture fixture, ITestOutputHelper output)
{
    private Window w => fixture.Window;

    private static void Gpu(Action test) => GpuThread.Run(test);

    [InstalledFontFact("Arial")]
    public void Arial_is_found_and_its_file_exists()
    {
        var arial = SystemFonts.Find("Arial");
        Assert.NotNull(arial);
        Assert.True(File.Exists(arial.Value.Path), arial.Value.Path);
        Assert.False(arial.Value.Bold);
        Assert.False(arial.Value.Italic);
        Assert.Null(SystemFonts.Find("No Such Family Installed"));
    }

    [InstalledFontFact("Arial")]
    public void System_font_draws_text() => Gpu(() =>
    {
        using var font = Font.LoadSystem("Arial", 24)!;
        Assert.NotNull(font);
        Assert.True(font.MeasureText("Hello").X > 0);
        using var rt = RenderTarget.Create(64, 64);
        using (var f = w.BeginFrame(Color.Black))
        {
            f.SetTarget(rt);
            f.Clear(Color.Black);
            f.DrawText(font, "H", new Vector2(4, 4), Color.White);
        }
        Assert.Contains(rt.ReadPixels(), p => p.R > 200);
    });

    [InstalledFontFact("Courier New")]
    public void Bold_courier_new_loads() => Gpu(() =>
    {
        using var font = Font.LoadSystem("Courier New", 16, bold: true);
        Assert.NotNull(font);
    });

    /// <summary>Windows sizes Arial for a 24-pixel cell at 21 pixels per em (its VDMX table) and spaces it with the hdmx
    /// advances of that size: 'A' 13, 'i' 5, 'W' 21, as GDI reports for CreateFont(24, ...).</summary>
    [InstalledFontFact("Arial")]
    public void Arial_by_cell_height_matches_windows_spacing() => Gpu(() =>
    {
        using var font = Font.LoadSystemForCellHeight("Arial", 24, monochrome: true)!;
        Assert.NotNull(font);
        Assert.Equal(24, font.CellHeight);
        Assert.Equal(21, font.Size);
        Assert.Equal(19, font.Ascent);
        Assert.Equal(13, font.GetMetrics('A').Advance);
        Assert.Equal(5, font.GetMetrics('i').Advance);
        Assert.Equal(21, font.GetMetrics('W').Advance);
        Assert.Equal(12, font.GetMetrics('€').Advance);
    });

    /// <summary>GDI's line heights (tmHeight) for cells asked by height, as Blitz3D 1.98 reports them: the VDMX row's line
    /// (Arial 48 -> 47, Georgia 22 -> 21, Segoe UI 18 -> 17); a font without VDMX (Consolas) keeps the cell and is sized
    /// at the rounded em (14 -> 12 pixels per em).</summary>
    [Theory]
    [InstalledFontData("Arial", 48, 47)]
    [InstalledFontData("Arial", 24, 24)]
    [InstalledFontData("Georgia", 22, 21)]
    [InstalledFontData("Segoe UI", 18, 17)]
    [InstalledFontData("Consolas", 14, 14)]
    [InstalledFontData("Consolas", 28, 28)]
    public void Line_heights_by_cell_match_windows(string family, int cell, int expected) => Gpu(() =>
    {
        using var font = Font.LoadSystemForCellHeight(family, cell)!;
        Assert.NotNull(font);
        Assert.Equal(expected, font.CellHeight);
        if (family == "Consolas") Assert.Equal(cell == 14 ? 12 : 24, font.Size);
    });

    /// <summary>Underline rows as GDI draws them for CreateFont(cell, ..., underline) (Blitz3D 1.98, LoadFont with
    /// underline: the rows lit under a string of spaces).</summary>
    [Theory]
    [InstalledFontData("Arial", 24, 21, 2)]
    [InstalledFontData("Arial", 12, 10, 1)]
    [InstalledFontData("Verdana", 64, 57, 3)]
    [InstalledFontData("Times New Roman", 40, 36, 2)]
    [InstalledFontData("Courier New", 16, 15, 1)]
    public void Underlines_sit_where_windows_puts_them(string family, int cell, int top, int thickness) => Gpu(() =>
    {
        using var font = Font.LoadSystemForCellHeight(family, cell)!;
        Assert.NotNull(font);
        Assert.Equal((top, thickness), (font.UnderlineTop, font.UnderlineThickness));
    });

    /// <summary>The Courier bitmap font of Windows (coure.fon): 13 pixels high, every character 8 wide.</summary>
    [WindowsFontFileFact("coure.fon")]
    public void The_windows_courier_bitmap_font_loads() => Gpu(() =>
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Fonts", "coure.fon");
        using var font = Font.LoadBitmapFont(path, 12);
        Assert.Equal(13, font.CellHeight);
        Assert.Equal(8, font.GetMetrics('W').Advance);
        Assert.Equal(8, font.GetMetrics('i').Advance);
        Assert.Equal((12, 1), (font.UnderlineTop, font.UnderlineThickness));   // the row under the baseline (ascent 11)
        using var rt = RenderTarget.Create(32, 16);
        using (var f = w.BeginFrame(Color.Black))
        {
            f.SetTarget(rt);
            f.Clear(Color.Black);
            f.DrawGlyph(font, 'H', 2, 1, Color.White);
        }
        var px = rt.ReadPixels();
        Assert.All(px, p => Assert.True(p.R is 0 or 255));   // 1-bit: no grey edges
        Assert.Contains(px, p => p.R == 255);
    });

    [Fact]
    public void Missing_family_loads_as_null() => Gpu(() => Assert.Null(Font.LoadSystem("No Such Family Installed", 16)));

    [Fact]
    public void First_scan_is_quick()
    {
        var watch = Stopwatch.StartNew();
        var count = SystemFonts.Scan().Count;
        watch.Stop();
        output.WriteLine($"scan: {count} faces in {watch.ElapsedMilliseconds} ms");
        Assert.True(count > 0);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(3), $"The scan took {watch.ElapsedMilliseconds} ms.");
    }

    [FontCollectionFact]
    public void A_face_inside_a_collection_loads() => Gpu(() =>
    {
        // Collections of a kind the rasteriser cannot read (variable CFF2 outlines, as Noto Sans CJK on Linux) are passed
        // over: Font.Load refuses those with InvalidDataException, by design.
        foreach (var face in SystemFonts.All.Where(f => f.FaceIndex > 0))
        {
            Font font;
            try { font = Font.Load(face.Path, 16, face.FaceIndex); }
            catch (InvalidDataException) { continue; }
            using (font) Assert.True(font.LineHeight > 0);
            return;
        }
        output.WriteLine("Skipped: no installed .ttc collection is of a kind the rasteriser reads");
    });
}
