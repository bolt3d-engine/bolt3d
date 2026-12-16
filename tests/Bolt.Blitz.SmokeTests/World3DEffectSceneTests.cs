using System.Runtime.CompilerServices;
using Bolt.SmokeTests;
using Bolt.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>Picture baselines of small scenes that use Bolt's extension commands (Milestone 5): every
/// <c>EffectScenes/*.bb</c>, run once and compared with our own recorded picture <c>EffectScenes/Baselines/&lt;scene&gt;.png</c>
/// by <see cref="PictureBaseline"/> (at least 99.5% of the pixels within 4 per channel). There is no real Blitz3D to compare
/// them with. <c>BOLT_RECORD_BASELINES=1</c> records them again (look at every picture first; see docs/testing.md). A scene
/// opens <c>Graphics3D 320,240,0,2</c>, depends on no clock or random number, and ends by itself after its last
/// RenderWorld (the picture is the display as the program ends). Scenes run with <c>EffectScenes</c> as their current
/// directory, so they can load files kept beside them. The camera effect scenes draw the left half through the effect
/// and the right half without it (<see cref="Every_camera_effect_scene_shows_the_effect_on_its_left_half_only"/>).</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DEffectSceneTests
{
    static string Folder([CallerFilePath] string thisFile = "") => Path.Combine(RepositoryFolders.SourceFolder(thisFile), "EffectScenes");

    static IEnumerable<string> Names() =>
        Directory.EnumerateFiles(Folder(), "*.bb").Select(f => Path.GetFileNameWithoutExtension(f)!).Order(StringComparer.Ordinal);

    public static TheoryData<string> Scenes() => new(Names());

    /// <param name="worldClock">The window host's test clock in milliseconds (<see cref="WindowHost.WorldClockForTests"/>):
    /// the world's time at every render. Null: the host's real MilliSecs, as in a normal run.</param>
    static (int Width, int Height, Color[] Pixels) Picture(string source, int? worldClock = null)
    {
        // run from the scenes' folder: a scene loads files beside it (customeffect.bb loads customeffect.glsl)
        var (host, output) = GraphicsRun.RunWith(source, o => o.WorkingDirectory = Folder(), h =>
        {
            h.CaptureDisplayAtEnd = true;
            if (worldClock is int ms)
                h.WorldClockForTests = () => ms;
        });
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
            Environment.GetEnvironmentVariable(PictureBaseline.RecordVariable) == "1", sourceBaselines: null, PictureBaseline.PlatformVariant);
    }

    [Fact]
    public void Every_scene_opens_the_same_window_and_ends_by_itself()
    {
        Assert.NotEmpty(Names());
        foreach (var name in Names())
        {
            var lines = File.ReadAllLines(Path.Combine(Folder(), name + ".bb"));
            Assert.True(FollowsTheSceneRules(lines), $"{name}.bb does not follow the scene rules");
        }
    }

    /// <summary>The first line that is not blank or a comment opens <c>Graphics3D 320,240,0,2</c>; a line <c>End</c>
    /// ends it; no clock, random number, wait for a key, endless loop or Include (whole words, any case).</summary>
    static bool FollowsTheSceneRules(string[] lines) =>
        lines.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l) && !l.TrimStart().StartsWith(';'))?.Trim() == "Graphics3D 320,240,0,2"
        && lines.Any(l => l.Trim() == "End")
        && !lines.Any(l => Forbidden.IsMatch(l));

    static readonly System.Text.RegularExpressions.Regex Forbidden = new(
        @"\b(WaitKey|Forever|MilliSecs|Rnd|Rand|SeedRnd|Include)\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>The rule check itself: blank lines and comments may come before Graphics3D, and the forbidden words are
    /// matched as whole words only.</summary>
    [Fact]
    public void The_scene_rule_check_skips_blank_lines_and_matches_whole_words()
    {
        Assert.True(FollowsTheSceneRules(["", "; a scene", "  ", "Graphics3D 320,240,0,2", "grnd=CreatePlane()", "x=Randomly", "End"]));
        Assert.False(FollowsTheSceneRules(["Graphics3D 320,240,0,2", "x=Rnd(1)", "End"]));
        Assert.False(FollowsTheSceneRules(["Graphics3D 320,240,0,2", "x=rand(1,2)", "End"]));
        Assert.False(FollowsTheSceneRules(["Graphics3D 320,240,0,2", "Include \"x.bb\"", "End"]));
        Assert.False(FollowsTheSceneRules(["Graphics3D 320,240,0,2", "WaitKey", "End"]));
        Assert.False(FollowsTheSceneRules(["Graphics 320,240,0,2", "End"]));
        Assert.False(FollowsTheSceneRules(["Graphics3D 320,240,0,2", "RenderWorld"]));
    }

    /// <summary>objmodel.bb loads objmodel.obj (an L-shaped prism written as Blender writes a model; its front is textured
    /// with four colour quadrants, its back only with green) and looks at its front. Without the v flip the upper part of
    /// the L is blue and the lower red. Without the default Z mirror of "obj" the depth is the wrong way round, the camera
    /// sees the green back face, and the L is green. (The mirror does not swap left and right: X stays as it is.)</summary>
    [Fact]
    public void The_obj_scene_is_neither_mirrored_nor_upside_down()
    {
        var (width, height, pixels) = Picture(File.ReadAllText(Path.Combine(Folder(), "objmodel.bb")));
        Assert.Equal((320, 240), (width, height));
        Color At(int x, int y) => pixels[y * width + x];

        var upperLeft = At(128, 72);
        Assert.True(upperLeft.R > 2 * upperLeft.G && upperLeft.R > 2 * upperLeft.B, $"upper left of the L is not red: {upperLeft}");
        var lowerLeft = At(128, 185);
        Assert.True(lowerLeft.B > 2 * lowerLeft.R && lowerLeft.B > 2 * lowerLeft.G, $"lower left of the L is not blue: {lowerLeft}");
        var foot = At(192, 185);
        Assert.True(foot.R > 200 && foot.G > 200 && foot.B > 200, $"the foot of the L is not white: {foot}");
        Assert.Equal(At(4, 4), At(192, 72));   // the notch of the L is empty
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

    /// <summary>The camera effect scenes and how much of their left half (the effect's) differs at least from the right.</summary>
    public static TheoryData<string, int> CameraEffectScenes() => new()
    {
        { "glow", 500 }, { "blur", 500 }, { "colorfilter", 5000 }, { "depthoffield", 500 }, { "wobble", 500 },
        { "godrays", 500 }, { "edgesmoothing", 50 }, { "customeffect", 5000 },
    };

    /// <summary>Each camera effect scene attaches its effect to the left camera only: the halves differ, and without the
    /// AddCameraEffect line they are the same.</summary>
    [Theory]
    [MemberData(nameof(CameraEffectScenes))]
    public void Every_camera_effect_scene_shows_the_effect_on_its_left_half_only(string name, int atLeast)
    {
        var source = File.ReadAllText(Path.Combine(Folder(), name + ".bb"));
        Assert.Contains("AddCameraEffect left,", source);
        var (width, height, pixels) = Picture(source);
        var differ = HalvesDiffer(width, height, pixels);
        Assert.True(differ >= atLeast, $"{name}: only {differ} pixels of the left half differ from the right");

        (width, height, pixels) = Picture(source.Replace("AddCameraEffect left,", "; AddCameraEffect left,"));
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

    // ---------------------------------------------------------------- the world's clock in a window (decision 6)

    /// <summary>Decision 6 of the Milestone 5 report: the window host's test clock is the world's time, so a moving effect
    /// can be compared as a picture in a window. wobble.bb with its wobble set moving (speed 1 instead of 0), drawn by the
    /// scene's own RenderWorld with the world's clock fixed: the same time twice gives the same picture, another time a
    /// different one, and the picture at 1.25 s is compared with our own recorded <c>Baselines/wobble-moving-1250ms.png</c>.</summary>
    [Fact]
    public void A_moving_wobble_drawn_at_a_fixed_world_time_gives_the_same_picture_every_time()
    {
        var source = File.ReadAllText(Path.Combine(Folder(), "wobble.bb"));
        Assert.Contains("WobbleSpeed wobble,0", source);
        var moving = source.Replace("WobbleSpeed wobble,0", "WobbleSpeed wobble,1");

        var early = Picture(moving, worldClock: 500);
        var again = Picture(moving, worldClock: 500);
        var later = Picture(moving, worldClock: 1250);
        Assert.Equal((320, 240), (early.Width, early.Height));

        Assert.Equal(0, PictureBaseline.Compare(early.Pixels, again.Pixels, early.Width, early.Height).Different);
        var moved = PictureBaseline.Compare(early.Pixels, later.Pixels, early.Width, early.Height).Different;
        Assert.True(moved >= 500, $"only {moved} pixels differ between 0.5 s and 1.25 s");
        // the right half has no wobble: it is the same at both times
        Assert.Equal(0, PictureBaseline.Compare(RightHalf(early), RightHalf(later), early.Width / 2, early.Height).Different);

        PictureBaseline.Check("wobble-moving-1250ms", later.Pixels, later.Width, later.Height,
            Path.Combine(Folder(), "Baselines"), Path.Combine(AppContext.BaseDirectory, "BaselineFailures"),
            Environment.GetEnvironmentVariable(PictureBaseline.RecordVariable) == "1", sourceBaselines: null, PictureBaseline.PlatformVariant);
    }

    static Color[] RightHalf((int Width, int Height, Color[] Pixels) picture)
    {
        var half = picture.Width / 2;
        var result = new Color[half * picture.Height];
        for (var y = 0; y < picture.Height; y++)
            Array.Copy(picture.Pixels, y * picture.Width + half, result, y * half, half);
        return result;
    }

    /// <summary>RenderWorld, RenderCamera and RenderCubeMap each take the world's time from the window host's test clock
    /// when one is set, and from the host's MilliSecs when none is (a normal run).</summary>
    [Fact]
    public void Every_render_command_takes_the_worlds_time_from_the_test_clock_when_one_is_set()
    {
        var (_, output) = GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            cam=CreateCamera()
            tex=CreateTexture(64,64)
            cube=CreateTexture(32,32,128)
            SetWorldClock 1500 : RenderWorld : Print ProbeWorldTime()
            SetWorldClock 2250 : RenderCamera cam,tex : Print ProbeWorldTime()
            SetWorldClock 3000 : RenderCubeMap cam,cube : Print ProbeWorldTime()
            SetWorldClock -1 : Delay 20 : RenderWorld : t#=ProbeWorldTime() : m=MilliSecs()
            Print (t>=0.02 And t*1000<=m+1)
            """, null, typeof(WorldClockProbe));
        Assert.Equal("1.5\n2.25\n3.0\n1\n", output);
    }

    public static class WorldClockProbe
    {
        /// <summary>Sets the window host's test clock to <paramref name="ms"/> milliseconds; a negative number removes it.</summary>
        [BlitzCommand] public static void SetWorldClock(BlitzRuntime runtime, int ms) =>
            ((WindowHost)runtime.Host).WorldClockForTests = ms < 0 ? null : () => ms;

        /// <summary>The world's time in seconds, as the last render set it.</summary>
        [BlitzCommand] public static float ProbeWorldTime(BlitzRuntime runtime) => Blitz3DState.Of(runtime).World.Time;
    }

    public static class LightingProbe
    {
        /// <summary>The world's lighting mode: 0 per vertex, 1 per pixel.</summary>
        [BlitzCommand] public static int ProbeLighting(BlitzRuntime runtime) =>
            Blitz3DState.Of(runtime).World.Lighting == LightingMode.PerPixel ? 1 : 0;
    }
}
