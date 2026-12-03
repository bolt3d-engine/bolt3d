using System.Runtime.CompilerServices;
using Bolt.SmokeTests;

namespace Bolt.Blitz.SmokeTests;

/// <summary>Picture baselines of small scenes that use Bolt's extension commands (Milestone 5): every
/// <c>EffectScenes/*.bb</c>, run once and compared with our own recorded picture <c>EffectScenes/Baselines/&lt;scene&gt;.png</c>
/// by <see cref="PictureBaseline"/> (at least 99.5% of the pixels within 4 per channel). There is no real Blitz3D to compare
/// them with. <c>BOLT_RECORD_BASELINES=1</c> records them again (look at every picture first; see docs/testing.md). A scene
/// opens <c>Graphics3D 320,240,0,2</c>, depends on no clock or random number, and ends by itself after its last
/// RenderWorld (the picture is the display as the program ends).</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DEffectSceneTests
{
    static string Folder([CallerFilePath] string thisFile = "") => Path.Combine(Path.GetDirectoryName(thisFile)!, "EffectScenes");

    static IEnumerable<string> Names() =>
        Directory.EnumerateFiles(Folder(), "*.bb").Select(f => Path.GetFileNameWithoutExtension(f)!).Order(StringComparer.Ordinal);

    public static TheoryData<string> Scenes() => new(Names());

    static (int Width, int Height, Color[] Pixels) Picture(string source)
    {
        var (host, output) = GraphicsRun.RunWith(source, null, h => h.CaptureDisplayAtEnd = true);
        Assert.Equal("", output);
        Assert.True(host.EndedByEnd, "the scene did not end by End");
        return host.DisplayAtEnd!.Value;
    }

    [Theory]
    [MemberData(nameof(Scenes))]
    public void The_scene_looks_as_recorded(string name)
    {
        var (width, height, pixels) = Picture(File.ReadAllText(Path.Combine(Folder(), name + ".bb")));
        PictureBaseline.Check(name, pixels, width, height,
            Path.Combine(Folder(), "Baselines"), Path.Combine(AppContext.BaseDirectory, "BaselineFailures"),
            Environment.GetEnvironmentVariable(PictureBaseline.RecordVariable) == "1", sourceBaselines: null);
    }

    [Fact]
    public void Every_scene_opens_the_same_window_and_ends_by_itself()
    {
        Assert.NotEmpty(Names());
        foreach (var name in Names())
        {
            var lines = File.ReadAllLines(Path.Combine(Folder(), name + ".bb"));
            Assert.Equal("Graphics3D 320,240,0,2", lines.First(l => !l.StartsWith(';')));
            Assert.Contains("End", lines);
            Assert.DoesNotContain(lines, l => l.Contains("WaitKey", StringComparison.OrdinalIgnoreCase)
                || l.Contains("Forever", StringComparison.OrdinalIgnoreCase)
                || l.Contains("MilliSecs", StringComparison.OrdinalIgnoreCase)
                || l.Contains("Rnd", StringComparison.OrdinalIgnoreCase)
                || l.StartsWith("Include", StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>How many pixels of the left half differ by more than 4 in a channel from the same pixel of the right half.</summary>
    static int HalvesDiffer(int width, int height, Color[] pixels)
    {
        var half = width / 2;
        var count = 0;
        for (var y = 0; y < height; y++)
            for (var x = 0; x < half; x++)
            {
                Color a = pixels[y * width + x], b = pixels[y * width + half + x];
                if (Math.Abs(a.R - b.R) > 4 || Math.Abs(a.G - b.G) > 4 || Math.Abs(a.B - b.B) > 4) count++;
            }
        return count;
    }

    /// <summary>lightingmode.bb draws one scene per vertex on the left and per pixel on the right: the halves differ, and
    /// they are the same when the second half is drawn per vertex too.</summary>
    [Fact]
    public void LightingMode_switches_between_per_vertex_and_per_pixel_lighting()
    {
        var source = File.ReadAllText(Path.Combine(Folder(), "lightingmode.bb"));
        Assert.Contains("LightingMode 1", source);
        var (width, height, pixels) = Picture(source);
        Assert.True(HalvesDiffer(width, height, pixels) > width * height / 20, "per pixel looks as per vertex");

        (width, height, pixels) = Picture(source.Replace("LightingMode 1", "LightingMode 0"));
        Assert.Equal(0, HalvesDiffer(width, height, pixels));
    }

    /// <summary>Graphics3D starts from the run's option (<see cref="BlitzRunOptions.PixelLighting"/>), whatever
    /// LightingMode set before.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Graphics3D_starts_from_the_command_line_option(bool perPixel)
    {
        var (_, output) = GraphicsRun.RunWithOptions(o => o.PixelLighting = perPixel, """
            Graphics3D 320,240,0,2
            Print ProbeLighting()
            LightingMode 1 - ProbeLighting()
            Print ProbeLighting()
            Graphics3D 320,240,0,2
            Print ProbeLighting()
            """, typeof(LightingProbe));
        Assert.Equal(perPixel ? "1\n0\n1\n" : "0\n1\n0\n", output);
    }

    public static class LightingProbe
    {
        /// <summary>The world's lighting mode: 0 per vertex, 1 per pixel.</summary>
        [BlitzCommand] public static int ProbeLighting(BlitzRuntime runtime) =>
            Blitz3DState.Of(runtime).World.Lighting == LightingMode.PerPixel ? 1 : 0;
    }
}
