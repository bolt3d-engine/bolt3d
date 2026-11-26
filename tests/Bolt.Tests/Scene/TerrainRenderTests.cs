using System.Numerics;
using Bolt.Scene;
using Bolt.Scene.Collision;
using Bolt.Scene.Geom;

namespace Bolt.Tests.Scene;

/// <summary>The geometry of a terrain's draw chunks, without a graphics device (terrainrep.cpp <c>render</c> at full
/// detail, <c>getNormal</c>): what each chunk's engine mesh is built from.</summary>
public sealed class TerrainRenderTests
{
    static (Vertex3D[] Vertices, uint[] Indices) Chunk(Terrain t, int cx, int cz)
    {
        var vertices = new Vertex3D[t.ChunkVertexCount];
        var indices = new uint[t.ChunkTriangleCount * 3];
        t.BuildChunk(cx, cz, vertices, indices);
        return (vertices, indices);
    }

    static Terrain Random(World world, int size, int seed)
    {
        var t = world.CreateTerrain(size);
        var random = new Random(seed);
        for (var z = 0; z < size; z++)
            for (var x = 0; x < size; x++)
                t.SetHeight(x, z, random.Next(256) / 255.0f);
        return t;
    }

    [Theory]
    [InlineData(1024, 16, 64)]
    [InlineData(128, 2, 64)]
    [InlineData(64, 1, 64)]
    [InlineData(32, 1, 32)]
    [InlineData(1, 1, 1)]
    public void A_terrain_is_drawn_in_chunks_of_64_by_64_cells(int size, int perSide, int cells)
    {
        using var world = new World();
        var t = world.CreateTerrain(size);
        Assert.Equal(perSide, t.ChunksPerSide);
        Assert.Equal(cells, t.ChunkCells);
        Assert.Equal((cells + 1) * (cells + 1), t.ChunkVertexCount);
        Assert.Equal(cells * cells * 2, t.ChunkTriangleCount);
    }

    [Fact]
    public void Chunk_vertices_are_the_grid_points_with_Blitz3Ds_texture_coordinates()
    {
        // terrainrep.cpp render: position (x, height, z), both coordinate sets (x, size - z), the normal up when
        // shading is off; the last row and column read the heights of the first (wrapping).
        using var world = new World();
        var t = Random(world, 128, 3);
        var (vertices, _) = Chunk(t, 1, 0);
        for (var lz = 0; lz <= 64; lz++)
            for (var lx = 0; lx <= 64; lx++)
            {
                int x = 64 + lx, z = lz;
                var v = vertices[lz * 65 + lx];
                Assert.Equal(new Vector3(x, t.GetHeight(x & 127, z & 127), z), v.Position);
                Assert.Equal(new Vector2(x, 128 - z), v.TexCoord0);
                Assert.Equal(new Vector2(x, 128 - z), v.TexCoord1);
                Assert.Equal(Vector3.UnitY, v.Normal);
                Assert.Equal(Color.White, v.Color);
            }
        Assert.Equal(t.GetHeight(0, 5), vertices[5 * 65 + 64].Position.Y);
    }

    [Fact]
    public void Chunk_triangles_are_those_the_collisions_test()
    {
        // The same triangles, wound the same way (index order = the order terrainrep.cpp hands them to
        // triangleCollide: v0, v2, v1), as the collision tree's cell halves: picture and collisions agree.
        using var world = new World();
        var t = Random(world, 16, 9);
        var (vertices, indices) = Chunk(t, 0, 0);
        var drawn = new HashSet<(Vector3, Vector3, Vector3)>();
        for (var i = 0; i < indices.Length; i += 3)
            Assert.True(drawn.Add(Canonical(vertices[indices[i]].Position, vertices[indices[i + 1]].Position, vertices[indices[i + 2]].Position)));
        Assert.Equal(16 * 16 * 2, drawn.Count);

        var sweep = new RecordingSweep();
        var result = HitResult.None;
        t.HitTest(new HitQuery(new BLine(new BVector(8, 3, 8), new BVector(0, -3, 0)), 20, t.WorldTform), ref result, sweep);
        var cellHalves = 0;
        foreach (var (a, b, c) in sweep.Triangles)
        {
            if (MathF.Max(a.X, MathF.Max(b.X, c.X)) - MathF.Min(a.X, MathF.Min(b.X, c.X)) > 1) continue;   // a flat subtree tested whole
            cellHalves++;
            Assert.Contains(Canonical(a.ToNumerics(), b.ToNumerics(), c.ToNumerics()), drawn);
        }
        Assert.True(cellHalves > 400, $"only {cellHalves} cell halves recorded");
    }

    [Fact]
    public void Each_cell_is_cut_along_Blitz3Ds_diagonal_and_faces_up()
    {
        // x + z even: (x,z)-(x+1,z+1); odd: (x+1,z)-(x,z+1). Front face clockwise seen from above, as Blitz3D winds
        // it: (v1 - v0) x (v2 - v0) points up.
        using var world = new World();
        var t = Random(world, 128, 4);
        var (vertices, indices) = Chunk(t, 1, 1);
        var halves = new Dictionary<(int, int), int>();
        for (var i = 0; i < indices.Length; i += 3)
        {
            Vector3 a = vertices[indices[i]].Position, b = vertices[indices[i + 1]].Position, c = vertices[indices[i + 2]].Position;
            Assert.True(Vector3.Cross(b - a, c - a).Y > 0, "faces down");
            int x = (int)MathF.Min(a.X, MathF.Min(b.X, c.X)), z = (int)MathF.Min(a.Z, MathF.Min(b.Z, c.Z));
            Assert.InRange(x, 64, 127);
            Assert.InRange(z, 64, 127);
            var even = (x + z) % 2 == 0;
            // exactly one of the two corners off the diagonal is in the triangle
            Vector2 off1 = even ? new(x + 1, z) : new(x, z), off2 = even ? new(x, z + 1) : new(x + 1, z + 1);
            Vector3[] vs = [a, b, c];
            Assert.True(vs.Any(v => v.X == off1.X && v.Z == off1.Y) ^ vs.Any(v => v.X == off2.X && v.Z == off2.Y));
            halves[(x, z)] = halves.GetValueOrDefault((x, z)) + 1;
        }
        Assert.Equal(64 * 64, halves.Count);
        Assert.All(halves.Values, n => Assert.Equal(2, n));
    }

    [Fact]
    public void Shaded_normals_are_terrainrep_getNormal()
    {
        // Hand values. Flat ground: up. Beside a single raised point h at (4,4), at (5,4): of the four planes around
        // the point, (vt,v1,v0) and (vt,v2,v1) are flat (0,1,0), (vt,v3,v2) and (vt,v0,v3) both (h,1,0)/sqrt(1+h*h);
        // the sum normalized. At the raised point itself the four tilts cancel in x and z: up.
        using var world = new World();
        var t = world.CreateTerrain(8);
        t.SetHeight(4, 4, 0.8f);
        var h = t.GetHeight(4, 4);
        Assert.Equal(Vector3.UnitY, t.GridNormal(1, 1));
        var len = MathF.Sqrt(1 + h * h);
        var expected = Vector3.Normalize(new Vector3(2 * h / len, 2 + 2 / len, 0));
        AssertNear(expected, t.GridNormal(5, 4));
        AssertNear(new Vector3(-expected.X, expected.Y, 0), t.GridNormal(3, 4));
        AssertNear(new Vector3(0, expected.Y, expected.X), t.GridNormal(4, 5));
        AssertNear(Vector3.UnitY, t.GridNormal(4, 4));

        t.Shading = true;
        var (vertices, _) = Chunk(t, 0, 0);
        Assert.Equal(t.GridNormal(5, 4), vertices[4 * 9 + 5].Normal);
    }

    [Fact]
    public void Normals_wrap_at_the_edge_as_heights_do()
    {
        // getNormal reads its neighbours through the wrapping getHeight: at x = 0 the one before is x = size - 1.
        using var world = new World();
        var t = world.CreateTerrain(8);
        t.SetHeight(7, 3, 1);
        Assert.True(t.GridNormal(0, 3).X > 0.1f);
        Assert.Equal(t.GridNormal(0, 3), t.GridNormal(8, 3));
    }

    [Fact]
    public void Vertices_on_chunk_borders_are_identical_in_both_chunks()
    {
        using var world = new World();
        var t = Random(world, 128, 6);
        t.Shading = true;
        var (a, _) = Chunk(t, 0, 0);
        var (right, _) = Chunk(t, 1, 0);
        var (above, _) = Chunk(t, 0, 1);
        for (var i = 0; i <= 64; i++)
        {
            Assert.Equal(a[i * 65 + 64].Position, right[i * 65].Position);
            Assert.Equal(a[i * 65 + 64].Normal, right[i * 65].Normal);
            Assert.Equal(a[64 * 65 + i].Position, above[i].Position);
            Assert.Equal(a[64 * 65 + i].Normal, above[i].Normal);
        }
    }

    static void AssertNear(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) < 1e-6f, $"expected {expected}, got {actual}");
    }

    /// <summary>A triangle as its three corners starting from the smallest, keeping the winding.</summary>
    static (Vector3, Vector3, Vector3) Canonical(Vector3 a, Vector3 b, Vector3 c)
    {
        static bool Less(Vector3 p, Vector3 q) => p.X != q.X ? p.X < q.X : p.Z != q.Z ? p.Z < q.Z : p.Y < q.Y;
        if (Less(b, a) && Less(b, c)) return (b, c, a);
        if (Less(c, a) && Less(c, b)) return (c, a, b);
        return (a, b, c);
    }

    sealed class RecordingSweep : ITriangleSweep
    {
        public readonly List<(BVector, BVector, BVector)> Triangles = [];

        public bool TriangleCollide(in BLine line, float radius, BVector v0, BVector v1, BVector v2, ref HitResult result)
        {
            Triangles.Add((v0, v1, v2));
            return false;
        }
    }
}

