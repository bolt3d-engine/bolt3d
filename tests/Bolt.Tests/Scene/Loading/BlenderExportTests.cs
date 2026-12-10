using System.Numerics;
using System.Runtime.CompilerServices;
using Bolt.Scene;
using Bolt.Scene.Loading;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// The Blender exporter (tools/BlenderExport/export_b3d.py) and what it made. <c>Exported/</c> holds two files
/// test_fixtures.py exported from Blender 5.3 (committed, so these tests need no Blender): Blender's default cube
/// and a two-material box; they are loaded as <c>LoadMesh</c> loads them. The island's models
/// (samples/blitz/island/media/models) must each load with triangles, finite bounds and every texture they name.
/// </summary>
public sealed class BlenderExportTests : IDisposable
{
    readonly World _world = new();

    public void Dispose() => _world.Dispose();

    static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Scene", "Loading", "Exported", name);

    Model Load(string path, string? currentDirectory = null) =>
        ModelLoader.Load(_world, path, currentDirectory: currentDirectory)
        ?? throw new Xunit.Sdk.XunitException(path + " did not load");

    static (Vector3 Min, Vector3 Max) Bounds(Model m)
    {
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        foreach (var s in m.Surfaces)
            for (var v = 0; v < s.VertexCount; v++)
            {
                min = Vector3.Min(min, s.GetCoords(v));
                max = Vector3.Max(max, s.GetCoords(v));
            }
        return (min, max);
    }

    static void Near(Vector3 expected, Vector3 actual) =>
        Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"expected {expected}, got {actual}");

    // ---------------------------------------------------------------- round trip through Blender

    [Fact]
    public void Blenders_default_cube_loads_with_its_counts_and_bounds()
    {
        var cube = Load(Fixture("cube.b3d"));
        // flat faces with their own normals and UV islands: four corners a face, as CreateCube
        Assert.Equal(24, cube.Surfaces.Sum(s => s.VertexCount));
        Assert.Equal(12, cube.Surfaces.Sum(s => s.TriangleCount));
        var (min, max) = Bounds(cube);
        Near(new Vector3(-1, -1, -1), min);
        Near(new Vector3(1, 1, 1), max);
        // its material "Material" has no texture: a brush with Blender's grey and no texture
        var brush = cube.Surfaces.Single().BrushState;
        Assert.Null(brush.GetTexture(0));
        Assert.Equal(0.8f, brush.Rgb.X, 3);
    }

    [Fact]
    public void The_exported_cube_faces_outward_as_CreateCube_does()
    {
        // Blitz3D's front side: (v1-v0) x (v2-v0) points out of the solid (CreateCube is a port of meshutil.cpp)
        LoaderChecks.FacesOutward(_world.CreateCube(), Vector3.Zero);
        LoaderChecks.FacesOutward(Load(Fixture("cube.b3d")), Vector3.Zero);
    }

    [Fact]
    public void A_two_material_mesh_keeps_its_brushes_transform_and_texture_coordinates()
    {
        // test_fixtures.py: a 4 x 2 x 1 box (Blender x, y, z) whose object sits at Blender (3, 1, 0.5), so it spans
        // x 1..5, y 0..2, z 0..1; its top face is "red", the other five "checker" with fixture_checker.png.
        var box = Load(Fixture("two_materials.b3d"));
        Assert.Equal(24, box.Surfaces.Sum(s => s.VertexCount));
        Assert.Equal(12, box.Surfaces.Sum(s => s.TriangleCount));
        var (min, max) = Bounds(box);
        // Blitz3D's axes: Blender z is up (Blitz y), Blender y goes into the screen (Blitz z)
        Near(new Vector3(1, 0, 0), min);
        Near(new Vector3(5, 1, 2), max);
        LoaderChecks.FacesOutward(box, new Vector3(3, 0.5f, 1));   // also: the normals went through the non-uniform scale

        Assert.Equal(2, box.Surfaces.Count);
        var red = box.Surfaces.Single(s => s.BrushState.GetTexture(0) is null);
        var checker = box.Surfaces.Single(s => s.BrushState.GetTexture(0) is not null);
        Assert.Equal(2, red.TriangleCount);
        Assert.Equal(10, checker.TriangleCount);
        Assert.Equal(new Vector3(1, 0, 0), red.BrushState.Rgb);
        Assert.EndsWith("fixture_checker.png", checker.BrushState.GetTexture(0)!.Name);
        Assert.Equal(TextureFlags.Color | TextureFlags.Mipmap, checker.BrushState.GetTexture(0)!.Flags);

        // the top face's UVs were set to (x - 1) / 4, y / 2 of each corner in Blender; Blitz3D's v runs down
        for (var v = 0; v < red.VertexCount; v++)
        {
            var p = red.GetCoords(v);
            Assert.Equal(1f, p.Y, 4);
            Assert.Equal((p.X - 1) / 4, red.GetTexCoords(v).X, 4);
            Assert.Equal(1 - p.Z / 2, red.GetTexCoords(v).Y, 4);
            Near(Vector3.UnitY, red.GetNormal(v));
        }
    }

    /// <summary>The surface's vertices as (position, texture coordinates) rounded to 1e-4, as a set: the same box
    /// from two routes may order its vertices differently.</summary>
    static SortedSet<string> PositionsAndUvs(Surface s)
    {
        var set = new SortedSet<string>(StringComparer.Ordinal);
        for (var v = 0; v < s.VertexCount; v++)
        {
            var p = s.GetCoords(v);
            var t = s.GetTexCoords(v);
            set.Add(FormattableString.Invariant($"{p.X:F4} {p.Y:F4} {p.Z:F4} | {t.X:F4} {t.Y:F4}"));
        }
        return set;
    }

    [Fact]
    public void The_two_material_box_from_obj_matches_its_b3d()
    {
        // test_fixtures.py exports the same box through our exporter and through Blender's Wavefront exporter (default
        // axes): Bolt must see one box. Shininess is not compared: the .b3d has Blender's roughness, the .mtl its Ns.
        var b3d = Load(Fixture("two_materials.b3d"));
        var obj = Load(Fixture(Path.Combine("obj", "two_materials.obj")));

        var (minB, maxB) = Bounds(b3d);
        var (minO, maxO) = Bounds(obj);
        Near(minB, minO);
        Near(maxB, maxO);
        var centre = new Vector3(3, 0.5f, 1);
        LoaderChecks.FacesOutward(b3d, centre);
        LoaderChecks.FacesOutward(obj, centre);

        Assert.Equal(b3d.Surfaces.Count, obj.Surfaces.Count);
        Assert.Equal(2, obj.Surfaces.Count);
        // surfaces pair by the texture's file name; the untextured one is the red top
        static string? TextureFile(Surface s) => s.BrushState.GetTexture(0) is { } t ? Path.GetFileName(t.Name) : null;
        foreach (var pair in b3d.Surfaces)
        {
            var other = obj.Surfaces.Single(s => TextureFile(s) == TextureFile(pair));
            Assert.Equal(pair.TriangleCount, other.TriangleCount);
            Assert.Equal(PositionsAndUvs(pair), PositionsAndUvs(other));
        }
        Assert.Equal("fixture_checker.png", TextureFile(obj.Surfaces.Single(s => TextureFile(s) is not null)));
        Assert.Equal(new Vector3(1, 0, 0), obj.Surfaces.Single(s => TextureFile(s) is null).BrushState.Rgb);
    }

    [Fact]
    public void A_mirrored_object_keeps_its_faces_outward()
    {
        // test_fixtures.py: the same 4 x 2 x 1 box with object scale (-4, 2, 1) at Blender (-3, 1, 0.5): x -5..-1
        var box = Load(Fixture("mirrored.b3d"));
        Assert.Equal(24, box.Surfaces.Sum(s => s.VertexCount));
        Assert.Equal(12, box.Surfaces.Sum(s => s.TriangleCount));
        var (min, max) = Bounds(box);
        Near(new Vector3(-5, 0, 0), min);
        Near(new Vector3(-1, 1, 2), max);
        LoaderChecks.FacesOutward(box, new Vector3(-3, 0.5f, 1));
    }

    [Fact]
    public void Triangles_without_area_are_left_out()
    {
        // test_fixtures.py: a unit square (two triangles) and a triangle whose corners lie on one line
        var square = Load(Fixture("degenerate.b3d"));
        Assert.Equal(2, square.Surfaces.Sum(s => s.TriangleCount));
        Assert.Equal(4, square.Surfaces.Sum(s => s.VertexCount));
    }

    /// <summary>Six times the signed volume enclosed by the triangles, each counted as Blitz3D's front side
    /// ((v1-v0) x (v2-v0)) facing out: positive for a closed mesh that faces outward.</summary>
    static double SignedVolume(Model m)
    {
        double sum = 0;
        foreach (var s in m.Surfaces)
            for (var t = 0; t < s.TriangleCount; t++)
            {
                var a = s.GetCoords(s.TriangleVertex(t, 0));
                var b = s.GetCoords(s.TriangleVertex(t, 1));
                var c = s.GetCoords(s.TriangleVertex(t, 2));
                sum += Vector3.Dot(a, Vector3.Cross(b, c));
            }
        return sum;
    }

    // ---------------------------------------------------------------- the island's models

    /// <summary>The island models that are solids (closed, or open only where they stand on y = 0, which adds
    /// nothing to the volume about the origin): the plants, palms and weeds are open cards, left out.</summary>
    static readonly string[] Solids =
    [
        "barrel.b3d", "barrel_2.b3d", "log.b3d", "rock_1.b3d", "rock_2.b3d", "rock_3.b3d", "rock_4.b3d", "rock_5.b3d",
        "torch.b3d", "gold_pile.b3d", "boat_broken.b3d", "oar.b3d",
    ];

    static string IslandFolder([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "..", "..", "samples", "blitz", "island"));

    public static IEnumerable<object[]> IslandModels() =>
        Directory.EnumerateFiles(Path.Combine(IslandFolder(), "media", "models"), "*.b3d")
            .Select(f => new object[] { Path.GetFileName(f) });

    [Fact]
    public void The_island_has_its_models()
    {
        // palms (3 kinds), plants, weeds, rocks made in Blender, the broken boat and its oar, barrel, torch, gold, log
        Assert.True(IslandModels().Count() >= 20, string.Join(", ", IslandModels().Select(m => m[0])));
    }

    [Theory]
    [MemberData(nameof(IslandModels))]
    public void An_island_model_loads_with_triangles_finite_bounds_and_its_textures(string file)
    {
        var folder = IslandFolder();
        // the demo runs in its own folder: the texture names are media/textures/... from there
        var model = Load(Path.Combine(folder, "media", "models", file), currentDirectory: folder);
        Assert.True(model.Surfaces.Sum(s => s.TriangleCount) > 0);
        var (min, max) = Bounds(model);
        foreach (var c in new[] { min.X, min.Y, min.Z, max.X, max.Y, max.Z })
            Assert.True(float.IsFinite(c), $"bounds {min} {max}");
        Assert.True(max.Y > min.Y);

        var textures = Path.Combine(folder, "media", "textures");
        foreach (var s in model.Surfaces)
        {
            var texture = s.BrushState.GetTexture(0);
            Assert.NotNull(texture);   // every island model is textured
            var name = Path.GetFileName(texture!.Name);
            Assert.True(File.Exists(Path.Combine(textures, name)), $"{file} names {name}, which media/textures does not have");
            Assert.True(texture.Width > 0, $"{file}: {texture.Name} did not load");
            // exact, not ignoring case: names must match on case-sensitive file systems too
            Assert.Equal(Path.GetFullPath(Path.Combine(textures, name)), texture.Name, StringComparer.Ordinal);
            Assert.Contains(name, Directory.EnumerateFiles(textures).Select(Path.GetFileName), StringComparer.Ordinal);
        }
        if (Solids.Contains(file))
            Assert.True(SignedVolume(model) > 0, $"{file} encloses a negative volume: it is drawn inside out");
    }

    [Fact]
    public void Every_solid_island_model_exists() =>
        Assert.All(Solids, f => Assert.True(File.Exists(Path.Combine(IslandFolder(), "media", "models", f)), f));
}
