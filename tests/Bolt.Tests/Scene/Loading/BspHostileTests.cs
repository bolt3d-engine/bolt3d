using System.Buffers.Binary;
using System.Diagnostics;
using System.Numerics;
using Bolt.Scene.Loading;

namespace Bolt.Tests.Scene.Loading;

/// <summary><see cref="BspFile"/> against truncated, corrupted and hostile files: each gives null with a problem
/// naming the record, quickly, without an exception and without allocating by what the file claims.</summary>
public sealed class BspHostileTests
{
    const int Solid = BspWriter.ContentsSolid;

    /// <summary>Byte offsets of fields within a node and a leaf record (q3bsprep.cpp's <c>q3_node.children[0]</c>,
    /// <c>q3_leaf.leafface</c> and <c>n_leaffaces</c>).</summary>
    const int NodeFront = 4, LeafFirstFace = 32, LeafFaceCount = 36;

    /// <summary>A unit quad (face 0, texture 0, solid) in leaf 0 (cluster 0); the writer adds an empty leaf 1, so
    /// node 0 has leaf 0 in front and leaf 1 behind.</summary>
    static BspWriter OneQuad()
    {
        var w = new BspWriter();
        w.Textures.Add(("a", 0, Solid));
        var f = w.AddQuad(0, -1, new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0));
        w.Leaves.Add((0, [f]));
        return w;
    }

    static BspWriter.Vertex[] PatchControl()
    {
        var control = new BspWriter.Vertex[9];
        for (var k = 0; k < control.Length; k++)
            control[k] = new BspWriter.Vertex(new Vector3(k % 3, k / 3, k % 3 == 1 ? 1 : 0), Vector2.Zero,
                Vector2.Zero, Vector3.UnitZ, 255, 255, 255, 255);
        return control;
    }

    /// <summary>A quad (face 0), a 3x3 patch (face 1) and a lightmap.</summary>
    static BspWriter QuadPatchLightmap()
    {
        var w = OneQuad();
        w.Faces[0] = w.Faces[0] with { Lightmap = 0 };
        var p = w.AddPatch(0, 0, 3, 3, PatchControl());
        w.Leaves[0] = (0, [0, p]);
        var lightmap = new byte[BspWriter.LightmapBytes];
        for (var k = 0; k < lightmap.Length; k++)
            lightmap[k] = (byte)k;
        w.Lightmaps.Add(lightmap);
        return w;
    }

    /// <summary>Writes <paramref name="value"/> at <paramref name="at"/> bytes into lump <paramref name="lump"/>, as
    /// the file's directory places it.</summary>
    static void SetInt(byte[] data, int lump, int at, int value)
    {
        var offset = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(8 + lump * 8));
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(offset + at), value);
    }

    static string Malformed(byte[] bytes)
    {
        var data = BspFile.Parse(bytes, 0, out var problem);
        Assert.Null(data);
        Assert.NotNull(problem);
        return problem;
    }

    [Fact]
    public void Every_truncation_is_refused_or_loaded_without_exception()
    {
        var full = QuadPatchLightmap().Build();
        Assert.NotNull(BspFile.Parse(full, 0, out _));

        var watch = Stopwatch.StartNew();
        for (var n = 0; n < full.Length; n++)
        {
            var data = BspFile.Parse(full.AsSpan(0, n), 0, out var problem);
            Assert.True(data is null || problem is null, $"prefix {n}: data and a problem");
            if (n < 8)
                Assert.True(data is null && problem is null, $"prefix {n}: not silent");
            else if (n < BspWriter.HeaderSize)
                Assert.Equal("the header is cut short", problem);
            else
                Assert.True(data is not null || problem is not null, $"prefix {n}: refused silently");
        }
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"took {watch.Elapsed}");
    }

    [Fact]
    public void Every_single_byte_corruption_of_the_header_and_directory_is_safe()
    {
        var full = QuadPatchLightmap().Build();
        byte[] values = [0x00, 0x7F, 0x80, 0xFF];
        for (var at = 0; at < BspWriter.HeaderSize; at++)
            foreach (var value in values)
            {
                var bytes = (byte[])full.Clone();
                bytes[at] = value;
                var data = BspFile.Parse(bytes, 0, out var problem);
                Assert.True(data is null || problem is null, $"byte {at} = {value}: data and a problem");
            }
    }

    [Theory]
    [InlineData("node child beyond the nodes", "node 5 is out of range")]
    [InlineData("leaf index beyond the leaves", "leaf 10 is out of range")]
    [InlineData("leaf face range beyond the lump", "leaf 0 lists faces outside the leaf face lump")]
    [InlineData("leaf face range overflowing int", "leaf 0 lists faces outside the leaf face lump")]
    [InlineData("negative first leaf face", "leaf 0 lists faces outside the leaf face lump")]
    [InlineData("negative leaf face count", "leaf 0 lists faces outside the leaf face lump")]
    [InlineData("face index beyond the faces", "face 1 is out of range")]
    [InlineData("negative face index", "face -1 is out of range")]
    [InlineData("texture index beyond the textures", "face 0 has texture 1 out of range")]
    [InlineData("vertex range beyond the lump", "face 0 uses vertices outside the vertex lump")]
    [InlineData("negative first vertex", "face 0 uses vertices outside the vertex lump")]
    [InlineData("mesh vertex range beyond the lump", "face 0 uses mesh vertices outside the mesh vertex lump")]
    [InlineData("negative first mesh vertex", "face 0 uses mesh vertices outside the mesh vertex lump")]
    [InlineData("negative mesh vertex count", "face 0 uses mesh vertices outside the mesh vertex lump")]
    [InlineData("mesh vertex beyond the vertices", "face 0 uses vertices outside the vertex lump")]
    [InlineData("negative mesh vertex", "face 0 uses vertices outside the vertex lump")]
    [InlineData("negative patch first vertex", "face 1 has a patch size that is not valid")]
    [InlineData("negative patch width", "face 1 has a patch size that is not valid")]
    public void Out_of_range_indices_name_the_record(string record, string expected)
    {
        var w = OneQuad();
        Action<byte[]>? patch = null;
        switch (record)
        {
            case "node child beyond the nodes":
                patch = b => SetInt(b, BspWriter.LumpNodes, NodeFront, 5);
                break;
            case "leaf index beyond the leaves":
                patch = b => SetInt(b, BspWriter.LumpNodes, NodeFront, -(10 + 1));
                break;
            case "leaf face range beyond the lump":
                patch = b => SetInt(b, BspWriter.LumpLeaves, LeafFaceCount, 2);
                break;
            case "leaf face range overflowing int":
                patch = b => SetInt(b, BspWriter.LumpLeaves, LeafFirstFace, int.MaxValue); // + 1 face overflows
                break;
            case "negative first leaf face":
                patch = b => SetInt(b, BspWriter.LumpLeaves, LeafFirstFace, -1);
                break;
            case "negative leaf face count":
                patch = b => SetInt(b, BspWriter.LumpLeaves, LeafFaceCount, -1);
                break;
            case "face index beyond the faces":
                w.Leaves[0] = (0, [1]);
                break;
            case "negative face index":
                w.Leaves[0] = (0, [-1]);
                break;
            case "texture index beyond the textures":
                w.Faces[0] = w.Faces[0] with { Texture = 1 };
                break;
            case "vertex range beyond the lump":
                w.Faces[0] = w.Faces[0] with { Vertex = 2 }; // mesh vertices 0..3 reach vertex 5 of 4
                break;
            case "negative first vertex":
                w.Faces[0] = w.Faces[0] with { Vertex = -1 };
                break;
            case "mesh vertex range beyond the lump":
                w.Faces[0] = w.Faces[0] with { MeshVertex = 1 };
                break;
            case "negative first mesh vertex":
                w.Faces[0] = w.Faces[0] with { MeshVertex = -1 };
                break;
            case "negative mesh vertex count":
                w.Faces[0] = w.Faces[0] with { MeshVertexCount = -3 };
                break;
            case "mesh vertex beyond the vertices":
                w.MeshVertices[2] = 4;
                break;
            case "negative mesh vertex":
                w.MeshVertices[2] = -1;
                break;
            case "negative patch first vertex":
            case "negative patch width":
                var p = w.AddPatch(0, -1, 3, 3, PatchControl());
                w.Leaves[0] = (0, [0, p]);
                w.Faces[p] = record == "negative patch width"
                    ? w.Faces[p] with { PatchWidth = -3 }
                    : w.Faces[p] with { Vertex = -1 };
                break;
            default:
                throw new ArgumentException(record);
        }
        w.Patch = patch;

        Assert.Equal(expected, Malformed(w.Build()));
    }

    [Fact]
    public void Looped_tree_is_malformed()
    {
        var w = OneQuad();
        w.Patch = b => SetInt(b, BspWriter.LumpNodes, NodeFront, 0);

        Assert.Equal("node 0 is reached twice", Malformed(w.Build()));
    }

    [Fact]
    public void Huge_counts_do_not_allocate()
    {
        var small = new byte[200];
        "IBSP"u8.CopyTo(small);
        BinaryPrimitives.WriteInt32LittleEndian(small.AsSpan(4), BspWriter.Version);
        BinaryPrimitives.WriteInt32LittleEndian(small.AsSpan(8 + BspWriter.LumpVertices * 8), BspWriter.HeaderSize);
        BinaryPrimitives.WriteInt32LittleEndian(small.AsSpan(12 + BspWriter.LumpVertices * 8), 2_000_000_000);
        Assert.Equal("lump 10 lies outside the file", MalformedWithin(small, 1 << 20));

        var w = OneQuad();
        var p = w.AddPatch(0, -1, 3, 3, PatchControl());
        w.Leaves[0] = (0, [0, p]);
        w.Faces[p] = w.Faces[p] with { PatchWidth = 32767, PatchHeight = 32767 };
        Assert.Equal($"face {p} has a patch size that is not valid", MalformedWithin(w.Build(), 1 << 20));
    }

    /// <summary>The problem of a malformed file, checking the call (after one to warm up) allocates under
    /// <paramref name="limit"/> bytes.</summary>
    static string MalformedWithin(byte[] bytes, long limit)
    {
        Malformed(bytes);
        var before = GC.GetAllocatedBytesForCurrentThread();
        BspFile.Parse(bytes, 0, out var problem);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(allocated < limit, $"allocated {allocated} bytes");
        return problem!;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Patch_refined_beyond_the_number_range_is_malformed(bool normal)
    {
        // every control point finite, but the averaging (a + b) * 0.5 overflows to infinity
        var w = OneQuad();
        var control = PatchControl();
        for (var k = 0; k < control.Length; k++)
            control[k] = normal
                ? control[k] with { Normal = new Vector3(float.MaxValue, 0, 0) }
                : control[k] with { Position = control[k].Position with { X = float.MaxValue } };
        var p = w.AddPatch(0, -1, 3, 3, control);
        w.Leaves[0] = (0, [0, p]);

        Assert.Equal($"face {p} has a patch that leaves the number range", Malformed(w.Build()));
    }

    [Fact]
    public void Leaves_listing_the_leaf_face_lump_many_times_over_are_malformed()
    {
        // 20 leaves of one face each: a leaf face lump of 20 entries; then every leaf lists all 20 (20 times over)
        const int leaves = 20;
        var w = OneQuad();
        for (var k = 1; k < leaves; k++)
            w.Leaves.Add((0, [0]));
        w.Patch = b =>
        {
            for (var k = 0; k < leaves; k++)
            {
                SetInt(b, BspWriter.LumpLeaves, k * BspWriter.LeafSize + LeafFirstFace, 0);
                SetInt(b, BspWriter.LumpLeaves, k * BspWriter.LeafSize + LeafFaceCount, leaves);
            }
        };

        Assert.Equal("the leaves list more faces than the leaf face lump can hold", Malformed(w.Build()));
    }

    [Fact]
    public void Two_leaves_sharing_all_their_faces_load()
    {
        var w = OneQuad();
        var second = w.AddQuad(0, -1, new(0, 0, 1), new(1, 0, 1), new(1, 1, 1), new(0, 1, 1));
        w.Leaves[0] = (0, [0, second]);
        w.Leaves.Add((0, []));
        w.Patch = b => // leaf 1 lists leaf faces 0..1 too
        {
            SetInt(b, BspWriter.LumpLeaves, BspWriter.LeafSize + LeafFirstFace, 0);
            SetInt(b, BspWriter.LumpLeaves, BspWriter.LeafSize + LeafFaceCount, 2);
        };

        var data = BspFile.Parse(w.Build(), 0, out var problem);

        Assert.Null(problem);
        Assert.Equal(12, Assert.Single(data!.Surfaces).Triangles.Count);
    }

    const string TooMuchGeometry = "the faces describe more geometry than a file of this size can hold";

    [Fact]
    public void Mesh_faces_sharing_a_large_range_are_refused_without_allocating()
    {
        // 10 faces each naming the same 4002 mesh vertices: 40020 units in a file of about 18 KB, so just over the
        // budget of one unit per byte
        const int faces = 10, meshCount = 4002;
        var w = OneQuad();
        w.MeshVertices.Clear();
        for (var k = 0; k < meshCount; k++)
            w.MeshVertices.Add(k % 3);
        w.Faces.Clear();
        for (var k = 0; k < faces; k++)
            w.Faces.Add(new BspWriter.Face(0, BspWriter.TypePolygon, 0, 4, 0, meshCount, -1));
        w.Leaves[0] = (0, [.. Enumerable.Range(0, faces)]);
        var file = w.Build();

        Assert.InRange(faces * meshCount, file.Length + 1, 4 * file.Length);
        Assert.Equal(TooMuchGeometry, MalformedWithin(file, 4 << 20));
    }

    [Fact]
    public void Patch_faces_sharing_a_large_grid_are_refused_without_allocating()
    {
        // 20 patches each over the same 31x31 control grid (a 61x61 drawn grid, 3721 units): 74420 units in a file
        // of about 45 KB, so just over the budget of one unit per byte
        const int faces = 20, side = 31, drawnUnits = 61 * 61;
        var w = OneQuad();
        var control = new BspWriter.Vertex[side * side];
        for (var k = 0; k < control.Length; k++)
            control[k] = new BspWriter.Vertex(new Vector3(k % side, k / side, 0), Vector2.Zero, Vector2.Zero,
                Vector3.UnitZ, 255, 255, 255, 255);
        var first = w.AddPatch(0, -1, side, side, control);
        for (var k = 1; k < faces; k++)
            w.Faces.Add(w.Faces[first]);
        w.Leaves[0] = (0, [.. Enumerable.Range(first, faces)]);
        var file = w.Build();

        Assert.InRange(faces * drawnUnits, file.Length + 1, 4 * file.Length);
        Assert.Equal(TooMuchGeometry, MalformedWithin(file, 4 << 20));
    }

    [Fact]
    public void Quads_sharing_one_mesh_vertex_pattern_load()
    {
        const int quads = 200;
        var w = OneQuad();
        for (var k = 1; k < quads; k++)
            w.AddQuad(0, -1, new(0, 0, k), new(1, 0, k), new(1, 1, k), new(0, 1, k));
        for (var k = 0; k < quads; k++)
            w.Faces[k] = w.Faces[k] with { MeshVertex = 0 }; // every quad: mesh vertices 0, 1, 2, 0, 2, 3
        w.MeshVertices.RemoveRange(6, w.MeshVertices.Count - 6);
        w.Leaves[0] = (0, [.. Enumerable.Range(0, quads)]);

        var data = BspFile.Parse(w.Build(), 0, out var problem);

        Assert.Null(problem);
        Assert.Equal(quads * 6, Assert.Single(data!.Surfaces).Triangles.Count);
        Assert.Equal(quads * 4, data.CollisionVertices.Count);
    }

    [Fact]
    public void Deep_tree_does_not_overflow_the_stack()
    {
        const int nodes = 100_000;
        var w = OneQuad();
        var quad = w.Leaves[0];
        w.Leaves.Clear();
        for (var k = 0; k < nodes; k++)
            w.Leaves.Add((0, []));
        w.Leaves.Add(quad); // the last leaf, behind the last node: reached at the bottom of the chain

        var data = BspFile.Parse(w.Build(), 0, out var problem);

        Assert.Null(problem);
        Assert.Equal(6, Assert.Single(data!.Surfaces).Triangles.Count);
    }

    [Theory]
    [InlineData(float.NaN, false)]
    [InlineData(float.PositiveInfinity, false)]
    [InlineData(float.NegativeInfinity, false)]
    [InlineData(float.NaN, true)]
    [InlineData(float.PositiveInfinity, true)]
    public void Non_finite_vertex_data_is_kept_out_of_the_boxes(float value, bool normal)
    {
        BspWriter.Vertex Spoil(BspWriter.Vertex v) => normal
            ? v with { Normal = v.Normal with { Y = value } }
            : v with { Position = v.Position with { Z = value } };

        // a quad's vertex
        var w = OneQuad();
        w.Vertices[2] = Spoil(w.Vertices[2]);
        Assert.Equal("vertex 2 is not a finite number", Malformed(w.Build()));

        // a patch's control point
        w = OneQuad();
        var p = w.AddPatch(0, -1, 3, 3, PatchControl());
        w.Leaves[0] = (0, [0, p]);
        w.Vertices[4 + 4] = Spoil(w.Vertices[4 + 4]);
        Assert.Equal("vertex 8 is not a finite number", Malformed(w.Build()));

        // a vertex no kept face uses: one of a face that is not solid, and one no face names
        w = OneQuad();
        w.Textures.Add(("air", 0, 0));
        var air = w.AddQuad(1, -1, new(0, 0, 1), new(1, 0, 1), new(1, 1, 1), new(0, 1, 1));
        w.Leaves[0] = (0, [0, air]);
        w.Vertices[4] = Spoil(w.Vertices[4]);
        w.Vertices.Add(Spoil(w.Vertices[0]));
        var data = BspFile.Parse(w.Build(), 0, out var problem);
        Assert.Null(problem);
        Assert.True(float.IsFinite(data!.DrawBox.B.Y));
        Assert.All(data.CollisionVertices, v => Assert.True(float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z)));
    }
}
