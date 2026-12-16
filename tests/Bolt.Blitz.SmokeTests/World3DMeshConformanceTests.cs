using System.Globalization;
using System.Runtime.CompilerServices;
using Bolt.Blitz.Oracle;
using Bolt.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The mesh, surface, vertex and triangle commands (Task B3) printing numbers: the programs in World3DMesh/*.bb
/// (the W3/W4 value sets, through commands) and the outputs in World3DMesh/*.txt, recorded from Blitz3D 1.98 itself
/// (BOLT_RECORD_ORACLE=1 writes them from the oracle, never from Bolt). With BOLT_ORACLE=1 every run is also compared
/// with the oracle live. They live here, not in Bolt.Blitz.Tests, because Graphics3D needs a window.
///
/// Numbers are compared as Blitz prints them, except the values listed as loose: last-digit differences from real
/// Blitz3D's x87 precision (owner's ruling 1), compared to 4 significant digits.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DMeshConformanceTests
{
    static void Check(string name, string[]? loose = null, [CallerFilePath] string thisFile = "")
    {
        var folder = Path.Combine(RepositoryFolders.SourceFolder(thisFile), "World3DMesh");
        var source = File.ReadAllText(Path.Combine(folder, name + ".bb")).ReplaceLineEndings("\n");
        var expectedPath = Path.Combine(folder, name + ".txt");
        if (Environment.GetEnvironmentVariable("BOLT_RECORD_ORACLE") == "1")
        {
            Assert.True(Blitz3DOracle.IsAvailable, "BOLT_RECORD_ORACLE=1 needs real Blitz3D (BOLT_BLITZ3D).");
            File.WriteAllText(expectedPath, Blitz3DOracle.Run(source));
        }
        var expected = File.ReadAllText(expectedPath).ReplaceLineEndings("\n");
        var looseSet = new HashSet<string>(loose ?? [], StringComparer.Ordinal);
        AssertSamePrint(expected, GraphicsRun.Run(source).Output, looseSet, "Bolt");
        if (Environment.GetEnvironmentVariable("BOLT_ORACLE") == "1")
        {
            Assert.True(Blitz3DOracle.IsAvailable, "BOLT_ORACLE=1 but real Blitz3D was not found.");
            AssertSamePrint(expected, Blitz3DOracle.Run(source), looseSet, "Blitz3D");
        }
    }

    /// <summary>Line by line and word by word; a word of <paramref name="expected"/> listed in
    /// <paramref name="loose"/> may differ in the last digits.</summary>
    static void AssertSamePrint(string expected, string actual, HashSet<string> loose, string who)
    {
        var e = expected.TrimEnd('\n').Split('\n');
        var a = actual.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');
        var problems = new List<string>();
        for (var i = 0; i < Math.Max(e.Length, a.Length); i++)
        {
            var el = i < e.Length ? e[i] : "<none>";
            var al = i < a.Length ? a[i] : "<none>";
            if (el == al) continue;
            var ew = el.Split(' ');
            var aw = al.Split(' ');
            var same = ew.Length == aw.Length && ew.Zip(aw).All(p => p.First == p.Second || loose.Contains(p.First) && Close(p.First, p.Second));
            if (!same) problems.Add($"line {i + 1}: expected [{el}], {who} printed [{al}]");
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    static bool Close(string expected, string actual) =>
        float.TryParse(expected, NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
        && float.TryParse(actual, NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
        && MathF.Abs(x - y) <= 1e-4f * MathF.Max(1, MathF.Abs(x));

    /// <summary>CreateMesh, CreateSurface, CountSurfaces, AddVertex, AddTriangle (16-bit indices), TriangleVertex, every
    /// Vertex getter and setter, VertexColor clamping, CountVertices/Triangles, ClearSurface, LightMesh.</summary>
    [Fact] public void Vertices_triangles_colours_and_LightMesh() => Check("vertices");

    /// <summary>UpdateNormals (shared corners, separate faces, a vertex in no triangle, near-equal positions), FitMesh,
    /// ScaleMesh, RotateMesh, PositionMesh, MeshWidth/Height/Depth, an empty mesh, FlipMesh, GetSurface.</summary>
    [Fact] public void Normals_fit_transforms_and_flip() => Check("normals", loose: ["-0.00966874", "0.0877872"]);

    /// <summary>CreateCube read back through the surface commands, then UpdateNormals, CopyMesh with transforms
    /// (the original unchanged), FlipMesh, FitMesh and MeshCullBox.</summary>
    [Fact] public void A_cube_through_the_mesh_commands() => Check("cube");

    /// <summary>MeshesIntersect: cubes moved by PositionEntity and TurnEntity, an empty mesh, a 200-triangle grid, and a
    /// mesh edit seen by the next test.</summary>
    [Fact] public void MeshesIntersect_cubes_grid_and_edits() => Check("intersect");

    /// <summary>Two flat quads meeting only in a plane do not intersect (Blitz3D skips an edge in the other's plane).</summary>
    [Fact] public void MeshesIntersect_coplanar_quads() => Check("coplanar");

    /// <summary>Owner's ruling 2: LightMesh with a range skips vertices without a normal; FitMesh of a flat mesh gives
    /// NaN, printed as Blitz prints it.</summary>
    [Fact] public void LightMesh_without_normals_and_FitMesh_of_a_flat_mesh() => Check("flat");

    /// <summary>Surface handles (GetSurface gives the same handle), CopyMesh merging, AddMesh both ways, GetSurfaceBrush
    /// (a new brush each time), FindSurface, PaintSurface, PaintMesh, PaintEntity, CreateSurface with a brush,
    /// ClearSurface parts, CreateMesh and CopyMesh with a parent.</summary>
    [Fact] public void Surfaces_copies_and_brushes() => Check("surfaces");
}
