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

    [Fact]
    public void Arial_is_found_and_its_file_exists()
    {
        var arial = SystemFonts.Find("Arial");
        Assert.NotNull(arial);
        Assert.True(File.Exists(arial.Value.Path), arial.Value.Path);
        Assert.False(arial.Value.Bold);
        Assert.False(arial.Value.Italic);
        Assert.Null(SystemFonts.Find("No Such Family Installed"));
    }

    [Fact]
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

    [Fact]
    public void Bold_courier_new_loads() => Gpu(() =>
    {
        using var font = Font.LoadSystem("Courier New", 16, bold: true);
        Assert.NotNull(font);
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

    [Fact]
    public void A_face_inside_a_collection_loads() => Gpu(() =>
    {
        var face = SystemFonts.All.FirstOrDefault(f => f.FaceIndex > 0);
        if (face.Path == null) return;   // no .ttc with several faces installed
        using var font = Font.Load(face.Path, 16, face.FaceIndex);
        Assert.True(font.LineHeight > 0);
    });
}
