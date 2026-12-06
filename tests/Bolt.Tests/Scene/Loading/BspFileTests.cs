using System.Buffers.Binary;
using System.Numerics;
using Bolt.Scene.Loading;

namespace Bolt.Tests.Scene.Loading;

/// <summary>The Quake 3 level reader for polygon and mesh faces: which faces are kept, drawn and solid, how they are
/// grouped, and the conversion to Bolt coordinates (q3bsprep.cpp <c>createLeaf</c>, <c>meshFace</c>,
/// <c>createSurfs</c>).</summary>
public sealed class BspFileTests
{
    const int Solid = BspWriter.ContentsSolid;

    static BspData Parse(BspWriter writer)
    {
        var data = BspFile.Parse(writer.Build(), 0, out var problem);
        Assert.Null(problem);
        Assert.NotNull(data);
        return data;
    }

    /// <summary>A writer with textures 0 and 1 (solid, drawn) and nothing else.</summary>
    static BspWriter TwoTextures()
    {
        var w = new BspWriter();
        w.Textures.Add(("a", 0, Solid));
        w.Textures.Add(("b", 0, Solid));
        w.Lightmaps.Add(new byte[BspWriter.LightmapBytes]);
        return w;
    }

    /// <summary>A unit quad at height <paramref name="z"/> (Quake coordinates).</summary>
    static int Quad(BspWriter w, int texture, int lightmap = 0, float z = 0) =>
        w.AddQuad(texture, lightmap, new(0, 0, z), new(1, 0, z), new(1, 1, z), new(0, 1, z));

    [Fact]
    public void Not_a_level_is_silent()
    {
        var good = BspWriter.Room().Build();
        var badMagic = (byte[])good.Clone();
        badMagic[3] = (byte)'Q';
        var badVersion = (byte[])good.Clone();
        BinaryPrimitives.WriteInt32LittleEndian(badVersion.AsSpan(4), 47);

        foreach (var bytes in new byte[][] { [], good[..7], badMagic, badVersion })
        {
            Assert.Null(BspFile.Parse(bytes, 0, out var problem));
            Assert.Null(problem);
        }
    }

    [Fact]
    public void Header_cut_short_is_malformed()
    {
        var cut = BspWriter.Room().Build()[..100];

        Assert.Null(BspFile.Parse(cut, 0, out var problem));
        Assert.Equal("the header is cut short", problem);
    }

    [Fact]
    public void Room_gives_two_surfaces_in_first_met_order()
    {
        var data = Parse(BspWriter.Room());

        Assert.Equal(["wall", "floor"], data.Textures);
        Assert.Collection(data.Surfaces,
            s => { Assert.Equal(0, s.Texture); Assert.Equal(0, s.Lightmap); },
            s => { Assert.Equal(1, s.Texture); Assert.Equal(0, s.Lightmap); });
        Assert.Equal(4 * 4, data.Surfaces[0].Vertices.Count);
        Assert.Equal(4 * 2 * 3, data.Surfaces[0].Triangles.Count);
        Assert.Equal(2 * 4, data.Surfaces[1].Vertices.Count);
        Assert.Equal(2 * 2 * 3, data.Surfaces[1].Triangles.Count);
        Assert.Equal(6 * 2 * 3, data.CollisionTriangles.Count);
        Assert.Equal(6 * 4, data.CollisionVertices.Count);

        // the fixture: every triangle faces into the room (front = corners clockwise seen from it, Blitz3D's rule)
        foreach (var s in data.Surfaces)
            for (var t = 0; t < s.Triangles.Count; t += 3)
            {
                var a = s.Vertices[s.Triangles[t]].Position;
                var b = s.Vertices[s.Triangles[t + 1]].Position;
                var c = s.Vertices[s.Triangles[t + 2]].Position;
                var front = Vector3.Cross(b - a, c - a);
                Assert.True(Vector3.Dot(front, -a) > 0, $"triangle {t / 3} faces out of the room");
                Assert.True(Vector3.Dot(front, s.Vertices[s.Triangles[t]].Normal) > 0, "normal against the winding");
            }
    }

    /// <summary>The picture level: four surfaces, the arch refined and seen from below and in front.</summary>
    [Fact]
    public void Gallery_has_two_lightmaps_and_an_arch_facing_its_viewers()
    {
        var data = Parse(BspWriter.Gallery());

        Assert.Equal(2, data.Lightmaps.Length);
        Assert.Collection(data.Surfaces,
            s => { Assert.Equal((0, 1), (s.Texture, s.Lightmap)); Assert.Equal(6, s.Triangles.Count); },
            s => { Assert.Equal((0, 0), (s.Texture, s.Lightmap)); Assert.Equal(18, s.Triangles.Count); },
            s => { Assert.Equal((1, 0), (s.Texture, s.Lightmap)); Assert.Equal(12, s.Triangles.Count); },
            s => { Assert.Equal((1, 1), (s.Texture, s.Lightmap)); Assert.Equal(25, s.Vertices.Count); });
        var arch = data.Surfaces[3];
        var peak = float.MinValue;
        foreach (var v in arch.Vertices) peak = MathF.Max(peak, v.Position.Y);
        Assert.Equal(61f, peak, 0.5f);
        var below = new Vector3(0, -100, 80);   // under the arch, between its feet
        for (var t = 0; t < arch.Triangles.Count; t += 3)
        {
            var a = arch.Vertices[arch.Triangles[t]];
            var front = Vector3.Cross(arch.Vertices[arch.Triangles[t + 1]].Position - a.Position,
                arch.Vertices[arch.Triangles[t + 2]].Position - a.Position);
            Assert.True(Vector3.Dot(front, below - a.Position) > 0, $"arch triangle {t / 3} faces away");
            Assert.True(Vector3.Dot(front, a.Normal) > 0, "arch normal against the winding");
        }
    }

    [Fact]
    public void Coordinates_are_converted()
    {
        var w = TwoTextures();
        var f = w.AddQuad(0, 0, new(1, 2, 3), new(4, 2, 3), new(4, 5, 3), new(1, 5, 7), normal: Vector3.UnitZ);
        w.Leaves.Add((0, [f]));

        var data = Parse(w);

        var s = Assert.Single(data.Surfaces);
        Assert.Equal(new Vector3(-2, 3, 1), s.Vertices[0].Position);
        Assert.Equal(new Vector3(0, 1, 0), s.Vertices[0].Normal);
        Assert.Equal(new Vector3(-5, 7, 1), s.Vertices[3].Position);
        Assert.Equal([0, 1, 2, 0, 2, 3], s.Triangles);
        Assert.Equal(-5, data.DrawBox.A.X);
        Assert.Equal(3, data.DrawBox.A.Y);
        Assert.Equal(1, data.DrawBox.A.Z);
        Assert.Equal(-2, data.DrawBox.B.X);
        Assert.Equal(7, data.DrawBox.B.Y);
        Assert.Equal(4, data.DrawBox.B.Z);
        Assert.Equal(new Vector3(-2, 3, 1), data.CollisionVertices[0].ToNumerics());
        Assert.Equal(data.DrawBox.A.ToNumerics(), data.CollisionBox.A.ToNumerics());
        Assert.Equal(data.DrawBox.B.ToNumerics(), data.CollisionBox.B.ToNumerics());
    }

    [Fact]
    public void Uv_sets_and_colour()
    {
        var w = TwoTextures();
        var f = Quad(w, 0);
        w.Vertices[0] = w.Vertices[0] with
        {
            TextureUv = new(0.25f, 0.5f), LightmapUv = new(0.75f, 1), R = 10, G = 20, B = 30, A = 40,
        };
        w.Leaves.Add((0, [f]));

        var v = Parse(w).Surfaces[0].Vertices[0];

        Assert.Equal(new Vector2(0.25f, 0.5f), v.TextureUv);
        Assert.Equal(new Vector2(0.75f, 1), v.LightmapUv);
        Assert.Equal((10, 20, 30), (v.R, v.G, v.B));
    }

    public static TheoryData<string> FaceRuleCases =>
    [
        "type 4", "no mesh vertices", "four mesh vertices", "not solid", "no-draw flag", "sky flag", "no texture",
        "listed by no leaf", "listed by two leaves", "only in cluster -1", "lightmap -1", "lightmap past the last",
    ];

    [Theory]
    [MemberData(nameof(FaceRuleCases))]
    public void Face_rules(string rule)
    {
        var w = TwoTextures();
        w.Textures.Add(("c", 0, Solid)); // texture 2: changed by the cases
        var f = Quad(w, 2);
        int[] leaf = [f];
        var cluster = 0;
        bool drawn = true, solid = true;
        var texture = 2;
        var lightmap = 0;
        switch (rule)
        {
            case "type 4":
                w.Faces[f] = w.Faces[f] with { Type = BspWriter.TypeBillboard };
                drawn = solid = false;
                break;
            case "no mesh vertices":
                w.Faces[f] = w.Faces[f] with { MeshVertexCount = 0 };
                drawn = solid = false;
                break;
            case "four mesh vertices":
                w.MeshVertices.AddRange([0, 1, 2, 0]);
                w.Faces[f] = w.Faces[f] with { MeshVertex = 6, MeshVertexCount = 4 };
                drawn = solid = false;
                break;
            case "not solid":
                w.Textures[2] = ("c", 0, 0);
                drawn = solid = false;
                break;
            case "no-draw flag":
                w.Textures[2] = ("c", BspWriter.FlagNoDraw, Solid);
                drawn = false;
                break;
            case "sky flag":
                w.Textures[2] = ("c", BspWriter.FlagSky, Solid);
                drawn = false;
                break;
            case "no texture":
                w.Faces[f] = w.Faces[f] with { Texture = -1 };
                texture = -1;
                break;
            case "listed by no leaf":
                leaf = [];
                drawn = solid = false;
                break;
            case "listed by two leaves":
                w.Leaves.Add((0, [f]));
                break;
            case "only in cluster -1":
                cluster = -1;
                drawn = false;
                break;
            case "lightmap -1":
                w.Faces[f] = w.Faces[f] with { Lightmap = -1 };
                lightmap = -1;
                break;
            case "lightmap past the last":
                w.Faces[f] = w.Faces[f] with { Lightmap = 1 };
                lightmap = -1;
                break;
        }
        w.Leaves.Insert(0, (cluster, leaf));

        var data = Parse(w);

        if (drawn)
        {
            var s = Assert.Single(data.Surfaces);
            Assert.Equal(texture, s.Texture);
            Assert.Equal(lightmap, s.Lightmap);
            Assert.Equal(4, s.Vertices.Count);
            Assert.Equal(6, s.Triangles.Count);
        }
        else
        {
            Assert.Empty(data.Surfaces);
        }
        Assert.Equal(solid ? 6 : 0, data.CollisionTriangles.Count);
        Assert.Equal(solid ? 4 : 0, data.CollisionVertices.Count);
    }

    [Fact]
    public void Grouping_key()
    {
        var w = TwoTextures();
        var f0 = Quad(w, 0, 0, z: 0);
        var f1 = Quad(w, 1, 0, z: 1);
        var f2 = Quad(w, 0, 0, z: 2);
        w.Leaves.Add((0, [f0, f1, f2]));

        var data = Parse(w);

        Assert.Equal(2, data.Surfaces.Count);
        var first = data.Surfaces[0];
        Assert.Equal((0, 0), (first.Texture, first.Lightmap));
        Assert.Equal(8, first.Vertices.Count);
        Assert.Equal([0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7], first.Triangles);
        Assert.Equal(2, first.Vertices[4].Position.Y); // the third face (Quake z 2 is Bolt y 2)
        Assert.Equal((1, 0), (data.Surfaces[1].Texture, data.Surfaces[1].Lightmap));
    }

    [Fact]
    public void Tree_order()
    {
        var w = TwoTextures();
        var back = Quad(w, 0, z: 0);
        var front = Quad(w, 1, z: 1);
        w.Leaves.Add((0, [front]));
        w.Leaves.Add((0, [back]));

        var data = Parse(w);

        Assert.Equal([1, 0], data.Surfaces.Select(s => s.Texture));
        Assert.Equal(1, data.CollisionVertices[0].Y);
    }

    [Fact]
    public void Level_with_nothing_to_draw()
    {
        var w = BspWriter.Room();
        for (var k = 0; k < w.Textures.Count; k++)
            w.Textures[k] = (w.Textures[k].name, 0, 0);

        var data = Parse(w);

        Assert.Empty(data.Surfaces);
        Assert.Empty(data.CollisionTriangles);
        Assert.Empty(data.CollisionVertices);
        Assert.True(data.DrawBox.Empty);
        Assert.True(data.CollisionBox.Empty);
    }

    /// <summary>A 3x3 patch control grid in Quake coordinates: x and y the grid, z raised in the middle row and
    /// column.</summary>
    static BspWriter.Vertex[] ArchControl()
    {
        var control = new BspWriter.Vertex[9];
        for (var j = 0; j < 3; j++)
            for (var i = 0; i < 3; i++)
                control[j * 3 + i] = new BspWriter.Vertex(new Vector3(i, j, (i == 1 ? 1 : 0) + (j == 1 ? 2 : 0)),
                    Vector2.Zero, Vector2.Zero, Vector3.UnitZ, 255, 255, 255, 255);
        return control;
    }

    [Fact]
    public void Patch_face_is_drawn_fine_and_collides_coarse()
    {
        var w = TwoTextures();
        var control = ArchControl();
        var f = w.AddPatch(0, 0, 3, 3, control);
        w.Leaves.Add((0, [f]));

        var data = Parse(w);

        var s = Assert.Single(data.Surfaces);
        Assert.Equal((0, 0), (s.Texture, s.Lightmap));
        Assert.Equal(25, s.Vertices.Count);
        Assert.Equal(32 * 3, s.Triangles.Count);
        Assert.Equal(9, data.CollisionVertices.Count);
        Assert.Equal(8 * 3, data.CollisionTriangles.Count);

        // refined in Quake coordinates, then Quake (x, y, z) is Bolt (-y, z, x)
        static Vector3 ToBolt(Vector3 q) => new(-q.Y, q.Z, q.X);
        var quake = control.Select(v => new BspVertex(v.Position, v.Normal, v.R, v.G, v.B, v.LightmapUv, v.TextureUv))
            .ToArray();
        var fine = BspPatch.Refine(quake, 3, 3, 1, out _, out _);
        var coarse = BspPatch.Refine(quake, 3, 3, 0, out _, out _);
        Assert.Equal(fine.Select(v => ToBolt(v.Position)), s.Vertices.Select(v => v.Position));
        Assert.Equal(new Vector3(-1, 1.5f, 1), s.Vertices[12].Position); // the centre: Quake (1, 1, 1.5)
        Assert.Equal(new Vector3(0, 1, 0), s.Vertices[0].Normal);
        Assert.Equal(coarse.Select(v => ToBolt(v.Position)), data.CollisionVertices.Select(v => v.ToNumerics()));
        var triangles = new List<int>();
        BspPatch.AddTriangles(triangles, 0, 5, 5);
        Assert.Equal(triangles, s.Triangles);
        triangles.Clear();
        BspPatch.AddTriangles(triangles, 0, 3, 3);
        Assert.Equal(triangles, data.CollisionTriangles);
        Assert.Equal(-2, data.DrawBox.A.X);
        Assert.Equal(1.5f, data.DrawBox.B.Y);
    }

    [Theory]
    [InlineData(2, 3, 0)]
    [InlineData(4, 3, 0)]
    [InlineData(3, 2, 0)]
    [InlineData(3, 3, 1)]
    public void Patch_with_bad_size_is_malformed(int width, int height, int missing)
    {
        var w = TwoTextures();
        var f0 = Quad(w, 0);
        var control = new BspWriter.Vertex[width * height];
        Array.Fill(control, new BspWriter.Vertex(Vector3.Zero, Vector2.Zero, Vector2.Zero, Vector3.UnitZ, 0, 0, 0, 0));
        var f = w.AddPatch(1, 0, width, height, control);
        w.Vertices.RemoveRange(w.Vertices.Count - missing, missing);
        w.Leaves.Add((0, [f0, f]));

        Assert.Null(BspFile.Parse(w.Build(), 0, out var problem));
        Assert.Equal($"face {f} has a patch size that is not valid", problem);
    }

    [Fact]
    public void Lightmaps_become_rgba()
    {
        var w = TwoTextures();
        w.Lightmaps[0][0] = 1;
        w.Lightmaps[0][1] = 2;
        w.Lightmaps[0][2] = 3;
        var second = new byte[BspWriter.LightmapBytes];
        second[^1] = 200;
        w.Lightmaps.Add(second);
        w.Leaves.Add((0, [Quad(w, 0)]));

        var data = Parse(w);

        Assert.Equal(2, data.Lightmaps.Length);
        Assert.All(data.Lightmaps, l => Assert.Equal(BspFile.LightmapSize * BspFile.LightmapSize * 4, l.Length));
        Assert.Equal([1, 2, 3, 255], data.Lightmaps[0][..4]);
        Assert.Equal([0, 0, 200, 255], data.Lightmaps[1][^4..]);

        // a lump one byte short of two lightmaps holds one
        var bytes = w.Build();
        var at = 8 + BspWriter.LumpLightmaps * 8;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at + 4), 2 * BspWriter.LightmapBytes - 1);
        var cut = BspFile.Parse(bytes, 0, out var problem);
        Assert.Null(problem);
        Assert.Single(cut!.Lightmaps);
    }

    [Fact]
    public void Lightmaps_take_the_gamma_table()
    {
        var w = TwoTextures();
        w.Lightmaps[0][0] = 64;
        w.Leaves.Add((0, [Quad(w, 0)]));

        var data = BspFile.Parse(w.Build(), 0.5f, out _)!;

        Assert.Equal([127, 0, 0, 255], data.Lightmaps[0][..4]);
    }

    [Fact]
    public void Gamma_table()
    {
        var identity = BspFile.GammaTable(0);
        Assert.Equal(256, identity.Length);
        for (var k = 0; k < 256; k++)
            Assert.Equal(k, identity[k]);

        Assert.All(BspFile.GammaTable(1), v => Assert.Equal(255, v));

        // gamma 0, 0.5 and 1 at 0, 1, 64, 128, 200 and 255: as real Blitz3D 1.98 drew them (Bolt.Blitz.SmokeTests
        // World3DBspTests, World3DBsp/gamma.txt)
        var half = BspFile.GammaTable(0.5f);
        Assert.Equal(0, half[0]);
        Assert.Equal(15, half[1]);
        Assert.Equal(127, half[64]);
        Assert.Equal(180, half[128]);
        Assert.Equal(225, half[200]);
        Assert.Equal(255, half[255]);

        var two = BspFile.GammaTable(2);
        Assert.Equal(255, two[0]); // 0 to the power -1 is infinity, clamped
        Assert.Equal(255, two[255]);

        // an exponent of NaN: 1 to any power is 1, so entry 255 stays 255; every other power is NaN, which is 0
        var nan = BspFile.GammaTable(float.NaN);
        Assert.Equal(256, nan.Length);
        Assert.All(nan[..255], v => Assert.Equal(0, v));
        Assert.Equal(255, nan[255]);
    }

    [Fact]
    public void Load_reads_a_file()
    {
        var dir = Directory.CreateTempSubdirectory("bolt-bsp-");
        try
        {
            var path = Path.Combine(dir.FullName, "room.bsp");
            var bytes = BspWriter.Room().Build();
            File.WriteAllBytes(path, bytes);

            var loaded = BspFile.Load(path, 0, out var problem);
            var parsed = BspFile.Parse(bytes, 0, out _)!;

            Assert.Null(problem);
            Assert.NotNull(loaded);
            Assert.Equal(parsed.Textures, loaded.Textures);
            Assert.Equal(parsed.Surfaces.Count, loaded.Surfaces.Count);
            for (var k = 0; k < parsed.Surfaces.Count; k++)
            {
                Assert.Equal(parsed.Surfaces[k].Vertices, loaded.Surfaces[k].Vertices);
                Assert.Equal(parsed.Surfaces[k].Triangles, loaded.Surfaces[k].Triangles);
            }
            Assert.Equal(parsed.CollisionTriangles, loaded.CollisionTriangles);

            Assert.Null(BspFile.Load(Path.Combine(dir.FullName, "missing.bsp"), 0, out problem));
            Assert.Null(problem);
        }
        finally
        {
            dir.Delete(true);
        }
    }
}
