using System.Runtime.CompilerServices;
using Bolt.SmokeTests;
using Bolt.Tests.Scene.Loading;
using Bolt.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>Picture baselines of small Blitz scenes (Milestone 2, "Checking against real Blitz3D"): one program per item
/// of the spec's scene list in <c>Scenes/*.bb</c>, each rendered per vertex and per pixel
/// (<see cref="BlitzRunOptions.PixelLighting"/>) and compared with our own recorded picture in <c>Scenes/Baselines</c>
/// (<c>&lt;scene&gt;-per-vertex.png</c>, <c>&lt;scene&gt;-per-pixel.png</c>) by <see cref="PictureBaseline"/>: at least 99.5% of
/// the pixels within 4 per channel. <c>BOLT_RECORD_BASELINES=1</c> records them again (look at every picture first; see
/// docs/testing.md). Pictures are never compared with real Blitz3D, but the same files are sent to it for the
/// side-by-side review, so each is a valid Blitz3D 1.98 program: it opens <c>Graphics3D 320,240,0,2</c>, uses only real
/// Blitz3D commands, depends on no clock or random number, and ends by itself after its last RenderWorld (the picture is
/// the display as the program ends). The Quake 3 level scenes (<see cref="LevelNames"/>) are the same kind of test at
/// 640x480 on a generated level, and the real level scenes (<see cref="RealLevelNames"/>) on the sample's OpenArena
/// level; their real-Blitz3D pictures are in docs/reports/bsp-side-by-side.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DSceneTests
{
    public static readonly string[] Names =
    [
        "lights", "many_lights", "falloff", "shininess", "effects", "blends", "alpha_order", "entity_order",
        "texture_blends", "texture_flags", "texture_transforms", "texture_coords", "fog", "zoom_range", "viewports",
        "clear_modes", "wireframe", "primitives", "hierarchy",
    ];

    /// <summary>The Quake 3 level scenes (<c>bsp-*.bb</c>): each loads <c>gallery.bsp</c>, which
    /// <see cref="WriteGallery"/> writes into the folder the program runs in, and draws 640x480 (the side-by-side
    /// pictures of docs/reports/bsp-side-by-side are taken at this size).</summary>
    public static readonly string[] LevelNames = ["bsp-lightmaps-on", "bsp-lightmaps-off", "bsp-gamma", "bsp-patch"];

    /// <summary>The real level scenes (<c>bsp-oa_dm1-*.bb</c>): each loads OpenArena's <c>oa_dm1.bsp</c> and runs in
    /// the sample's media folder (<see cref="RealLevelFolder"/>), at 640x480 like the other level scenes.</summary>
    public static readonly string[] RealLevelNames = ["bsp-oa_dm1-1", "bsp-oa_dm1-2", "bsp-oa_dm1-3"];

    const string SceneGraphics = "Graphics3D 320,240,0,2", LevelGraphics = "Graphics3D 640,480,0,2";

    public static TheoryData<string, bool> Scenes() => BothModes(Names);

    public static TheoryData<string, bool> LevelScenes() => BothModes(LevelNames);

    public static TheoryData<string, bool> RealLevelScenes() => BothModes(RealLevelNames);

    static TheoryData<string, bool> BothModes(string[] names)
    {
        var data = new TheoryData<string, bool>();
        foreach (var name in names)
        {
            data.Add(name, false);
            data.Add(name, true);
        }
        return data;
    }

    static string Folder([CallerFilePath] string thisFile = "") => Path.Combine(RepositoryFolders.SourceFolder(thisFile), "Scenes");

    /// <summary>samples/blitz/level/media/oa_dm1: the real level and its textures.</summary>
    static string RealLevelFolder([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(RepositoryFolders.SourceFolder(thisFile), "..", "..", "samples", "blitz", "level", "media", "oa_dm1"));

    [Theory]
    [MemberData(nameof(Scenes))]
    public void The_scene_looks_as_recorded(string name, bool perPixel) => Draw(name, perPixel, workingDirectory: null);

    [Theory]
    [MemberData(nameof(LevelScenes))]
    public void The_level_scene_looks_as_recorded(string name, bool perPixel)
    {
        using var folder = new TempFolder();
        WriteGallery(folder.Path);
        Draw(name, perPixel, folder.Path);
    }

    [Theory]
    [MemberData(nameof(RealLevelScenes))]
    public void The_real_level_scene_looks_as_recorded(string name, bool perPixel) =>
        Draw(name, perPixel, RealLevelFolder());

    static void Draw(string name, bool perPixel, string? workingDirectory)
    {
        var source = File.ReadAllText(Path.Combine(Folder(), name + ".bb"));
        var (host, output) = GraphicsRun.RunWith(source, o =>
        {
            o.PixelLighting = perPixel;
            if (workingDirectory != null) o.WorkingDirectory = workingDirectory;
        }, h => h.CaptureDisplayAtEnd = true);
        Assert.Equal("", output);
        Assert.True(host.EndedByEnd, $"{name} did not end by End");
        var (width, height, pixels) = host.DisplayAtEnd!.Value;
        PictureBaseline.Check($"{name}-{(perPixel ? "per-pixel" : "per-vertex")}", pixels, width, height,
            Path.Combine(Folder(), "Baselines"), Path.Combine(AppContext.BaseDirectory, "BaselineFailures"),
            Environment.GetEnvironmentVariable(PictureBaseline.RecordVariable) == "1", sourceBaselines: null, PictureBaseline.PlatformVariant);
    }

    /// <summary>Writes the level scenes' files into <paramref name="folder"/>: <c>gallery.bsp</c>
    /// (<see cref="BspWriter.Gallery"/>) and its textures <c>wall.png</c> and <c>floor.png</c>
    /// (<see cref="BspWriter.GalleryTexel"/>). The same files are sent to real Blitz3D for the side-by-side pictures.</summary>
    internal static void WriteGallery(string folder)
    {
        File.WriteAllBytes(Path.Combine(folder, "gallery.bsp"), BspWriter.Gallery().Build());
        const int side = BspWriter.GalleryTextureSide;
        foreach (var texture in new[] { "wall", "floor" })
        {
            var pixels = new Color[side * side];
            for (var y = 0; y < side; y++)
                for (var x = 0; x < side; x++)
                {
                    var (r, g, b) = BspWriter.GalleryTexel(texture, x, y);
                    pixels[y * side + x] = new Color(r, g, b);
                }
            PictureBaseline.WritePng(Path.Combine(folder, texture + ".png"), pixels, side, side);
        }
    }

    /// <summary>Every scene file is in one of the lists, and each can be sent to real Blitz3D: the oracle's picture mode
    /// accepts only a literal windowed <c>Graphics3D w,h,0,2</c> (320x240 for the scenes, 640x480 for the level scenes),
    /// and a scene must end by itself (no WaitKey, no endless loop).</summary>
    [Fact]
    public void Every_scene_is_listed_and_fit_for_real_Blitz3D()
    {
        var files = Directory.EnumerateFiles(Folder(), "*.bb").Select(f => Path.GetFileNameWithoutExtension(f)!).Order();
        Assert.Equal(Names.Concat(LevelNames).Concat(RealLevelNames).Order(), files);
        foreach (var (name, graphics) in Names.Select(n => (n, SceneGraphics)).Concat(LevelNames.Concat(RealLevelNames).Select(n => (n, LevelGraphics))))
        {
            var lines = File.ReadAllLines(Path.Combine(Folder(), name + ".bb"));
            Assert.Equal(graphics, lines.First(l => !l.StartsWith(';')));
            Assert.DoesNotContain(lines, l => l.Contains("WaitKey", StringComparison.OrdinalIgnoreCase)
                || l.Contains("Forever", StringComparison.OrdinalIgnoreCase)
                || l.Contains("MilliSecs", StringComparison.OrdinalIgnoreCase)
                || l.Contains("Rnd", StringComparison.OrdinalIgnoreCase)
                || (l.Contains("Graphics", StringComparison.OrdinalIgnoreCase) && l != graphics)
                || l.StartsWith("Include", StringComparison.OrdinalIgnoreCase));
        }
    }
}
