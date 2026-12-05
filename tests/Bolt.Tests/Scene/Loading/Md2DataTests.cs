using System.Buffers.Binary;
using System.Numerics;
using Bolt.Scene.Loading;

namespace Bolt.Tests.Scene.Loading;

/// <summary>Builds MD2 files byte by byte (the layout of md2rep.cpp's <c>md2_header</c>) for hand-calculated and hostile cases.</summary>
public sealed class Md2Builder
{
    public int Magic = 0x32504449, Version = 8, SkinWidth = 64, SkinHeight = 32;
    public List<(short u, short v)> Uvs = [(16, 8), (48, 24), (0, 32)];
    public List<(ushort a, ushort b, ushort c, ushort ua, ushort ub, ushort uc)> Tris = [(0, 1, 2, 0, 1, 2)];
    public int NumVertices = 3;

    /// <summary>A frame: scale, translate (Quake axes) and the vertices (x, y, z, normal index).</summary>
    public List<(Vector3 scale, Vector3 trans, (byte x, byte y, byte z, byte n)[] verts)> Frames =
    [
        (new Vector3(0.5f, 0.25f, 2f), new Vector3(10f, -20f, 30f), [(2, 4, 6, 0), (10, 20, 30, 5), (255, 0, 128, 161)]),
        (new Vector3(1f, 1f, 1f), Vector3.Zero, [(1, 2, 3, 0), (4, 5, 6, 1), (7, 8, 9, 2)]),
    ];

    public int? FrameSizeOverride, NumFramesOverride, NumTexCoordsOverride, NumTrianglesOverride;
    public int? OffsetTexOverride, OffsetTrisOverride, OffsetFramesOverride;

    public byte[] Build()
    {
        var frameSize = FrameSizeOverride ?? 40 + 4 * NumVertices;
        var offTex = 68;
        var offTris = offTex + 4 * Uvs.Count;
        var offFrames = offTris + 12 * Tris.Count;
        var length = offFrames + Frames.Sum(f => 40 + 4 * f.verts.Length);
        var data = new byte[length];
        void Put(int index, int value) => BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(index * 4), value);
        Put(0, Magic); Put(1, Version); Put(2, SkinWidth); Put(3, SkinHeight); Put(4, frameSize);
        Put(5, 0); Put(6, NumVertices); Put(7, NumTexCoordsOverride ?? Uvs.Count); Put(8, NumTrianglesOverride ?? Tris.Count);
        Put(9, 0); Put(10, NumFramesOverride ?? Frames.Count);
        Put(11, 68); Put(12, OffsetTexOverride ?? offTex); Put(13, OffsetTrisOverride ?? offTris);
        Put(14, OffsetFramesOverride ?? offFrames); Put(15, length); Put(16, length);
        var at = offTex;
        foreach (var (u, v) in Uvs)
        {
            BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(at), u);
            BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(at + 2), v);
            at += 4;
        }
        foreach (var t in Tris)
        {
            ushort[] f = [t.a, t.b, t.c, t.ua, t.ub, t.uc];
            foreach (var x in f) { BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(at), x); at += 2; }
        }
        foreach (var fr in Frames)
        {
            foreach (var x in new[] { fr.scale.X, fr.scale.Y, fr.scale.Z, fr.trans.X, fr.trans.Y, fr.trans.Z })
            { BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(at), x); at += 4; }
            "frame".Select(c => (byte)c).ToArray().CopyTo(data, at);
            at += 16;
            foreach (var v in fr.verts) { data[at++] = v.x; data[at++] = v.y; data[at++] = v.z; data[at++] = v.n; }
        }
        return data;
    }
}

public sealed class Md2CorpusFactAttribute : FactAttribute
{
    public Md2CorpusFactAttribute()
    {
        if (Md2DataTests.CorpusFiles().Length == 0)
            Skip = "no .md2 files: the Blitz3D corpus (BOLT_CORPUS_DIR or %LOCALAPPDATA%/Bolt/corpus) was not found";
    }
}

public sealed class Md2DragonFactAttribute : FactAttribute
{
    public Md2DragonFactAttribute()
    {
        if (!Md2DataTests.CorpusFiles().Any(f => Path.GetFileName(f) == "dragon.md2"))
            Skip = "dragon.md2 is not in the Blitz3D corpus (BOLT_CORPUS_DIR or %LOCALAPPDATA%/Bolt/corpus)";
    }
}

public sealed class Md2DataTests
{
    static Md2Data Parse(Md2Builder b) => Md2Data.Parse(b.Build()) ?? throw new Xunit.Sdk.XunitException("Parse returned null");

    [Fact]
    public void Counts_and_triangle_winding()
    {
        var d = Parse(new Md2Builder());
        Assert.Equal(2, d.FrameCount);
        Assert.Equal(3, d.VertexCount);
        Assert.Equal(1, d.TriangleCount);
        // md2rep.cpp setTriangle( k, v0, v2, v1 ): the second and third corners swap
        Assert.Equal(new[] { 0, 2, 1 }, d.Triangles.ToArray());
    }

    [Fact]
    public void Texture_coordinates_are_divided_by_the_skin_size_per_render_vertex()
    {
        var d = Parse(new Md2Builder());
        // st (16,8) (48,24) (0,32) over a 64x32 skin; v is not flipped
        Assert.Equal(new Vector2(0.25f, 0.25f), d.TexCoords[0]);
        Assert.Equal(new Vector2(0.75f, 0.75f), d.TexCoords[1]);
        Assert.Equal(new Vector2(0f, 1f), d.TexCoords[2]);
    }

    [Fact]
    public void Positions_are_byte_times_scale_plus_translate_with_axes_rotated_to_y_z_x()
    {
        var d = Parse(new Md2Builder());
        // frame 0, scale (0.5,0.25,2) translate (10,-20,30), Blitz = (y, z, x) of the Quake value
        // v0 bytes (2,4,6):  Quake (2*.5+10, 4*.25-20, 6*2+30) = (11,-19,42)   -> (-19, 42, 11)
        // v1 bytes (10,20,30): Quake (15,-15,90)                              -> (-15, 90, 15)
        // v2 bytes (255,0,128): Quake (137.5,-20,286)                         -> (-20, 286, 137.5)
        Assert.Equal(new Vector3(-19f, 42f, 11f), d.Position(0, 0));
        Assert.Equal(new Vector3(-15f, 90f, 15f), d.Position(0, 1));
        Assert.Equal(new Vector3(-20f, 286f, 137.5f), d.Position(0, 2));
        // frame 1, scale 1 translate 0: bytes (1,2,3) -> (2,3,1) and so on
        Assert.Equal(new Vector3(2f, 3f, 1f), d.Position(1, 0));
        Assert.Equal(new Vector3(5f, 6f, 4f), d.Position(1, 1));
        Assert.Equal(new Vector3(8f, 9f, 7f), d.Position(1, 2));
    }

    [Fact]
    public void Normals_come_from_the_table_by_index_in_rotated_axes()
    {
        var d = Parse(new Md2Builder());
        // table (Quake): [0] (-0.525731, 0, 0.850651)  [5] (0,0,1)  [161] (-0.688191,-0.587785,-0.425325)
        // [1] (-0.442863,0.238856,0.864188)  [2] (-0.295242,0,0.955423); Blitz = (y, z, x)
        Assert.Equal(new Vector3(0f, 0.850651f, -0.525731f), d.Normal(0, 0));
        Assert.Equal(new Vector3(0f, 1f, 0f), d.Normal(0, 1));
        Assert.Equal(new Vector3(-0.587785f, -0.425325f, -0.688191f), d.Normal(0, 2));
        Assert.Equal(new Vector3(0.238856f, 0.864188f, -0.442863f), d.Normal(1, 1));
        Assert.Equal(new Vector3(0f, 0.955423f, -0.295242f), d.Normal(1, 2));
    }

    [Fact]
    public void Decode_frame_matches_the_single_accessors()
    {
        var d = Parse(new Md2Builder());
        var p = new Vector3[3];
        var n = new Vector3[3];
        d.DecodeFrame(1, p, n);
        for (var v = 0; v < 3; v++)
        {
            Assert.Equal(d.Position(1, v), p[v]);
            Assert.Equal(d.Normal(1, v), n[v]);
        }
    }

    [Fact]
    public void Bounds_cover_every_frame()
    {
        var d = Parse(new Md2Builder());
        Assert.Equal(new Vector3(-20f, 3f, 1f), d.BoundsMin);
        Assert.Equal(new Vector3(8f, 286f, 137.5f), d.BoundsMax);
    }

    [Fact]
    public void Render_vertices_merge_equal_vertex_and_st_pairs_in_order_of_first_use()
    {
        var b = new Md2Builder();
        // second triangle: raw vertices 2,1,0 with st 2,1,1: (2,2) and (1,1) were seen, (0,1) is new -> render vertex 3
        b.Tris.Add((2, 1, 0, 2, 1, 1));
        var d = Parse(b);
        Assert.Equal(4, d.VertexCount);
        Assert.Equal(2, d.TriangleCount);
        Assert.Equal(new[] { 0, 2, 1, 2, 3, 1 }, d.Triangles.ToArray());
        Assert.Equal(d.Position(0, 0), d.Position(0, 3));    // raw vertex 0
        Assert.Equal(d.Normal(1, 0), d.Normal(1, 3));
        Assert.Equal(new Vector2(0.75f, 0.75f), d.TexCoords[3]); // st 1
        Assert.Equal(new Vector2(0.25f, 0.25f), d.TexCoords[0]);
    }

    [Fact]
    public void The_same_raw_vertex_with_two_st_pairs_is_two_render_vertices()
    {
        var b = new Md2Builder();
        b.Tris = [(0, 0, 0, 0, 1, 2)];
        var d = Parse(b);
        Assert.Equal(3, d.VertexCount);
        Assert.Equal(new[] { 0, 2, 1 }, d.Triangles.ToArray());
        Assert.Equal(d.Position(1, 0), d.Position(1, 2));
    }

    [Fact]
    public void A_file_without_frames_or_triangles_loads_with_zero_counts()
    {
        var b = new Md2Builder { Frames = [], Tris = [] };
        var d = Parse(b);
        Assert.Equal(0, d.FrameCount);
        Assert.Equal(0, d.VertexCount);
        Assert.Equal(0, d.TriangleCount);
    }

    [Fact]
    public void A_normal_index_no_render_vertex_uses_is_not_checked()
    {
        var b = new Md2Builder { NumVertices = 4 };
        b.Frames = [(Vector3.One, Vector3.Zero, [(0, 0, 0, 0), (0, 0, 0, 0), (0, 0, 0, 0), (0, 0, 0, 200)])];
        Assert.NotNull(Md2Data.Parse(b.Build()));
    }

    [Fact]
    public void Normal_table_has_162_unit_entries()
    {
        Assert.Equal(162, Md2Normals.Count);
        for (var i = 0; i < Md2Normals.Count; i++)
            Assert.InRange(Md2Normals.Get(i).Length(), 0.9999f, 1.0001f);
        Assert.Equal(new Vector3(0f, 0.850651f, -0.525731f), Md2Normals.Get(0));
        Assert.Equal(new Vector3(-0.587785f, -0.425325f, -0.688191f), Md2Normals.Get(161));
    }

    // Hostile input (Review Focus 1)

    static object[] Case(string name, Action<Md2Builder> tamper) => [name, tamper];

    public static IEnumerable<object[]> Hostile() =>
    [
        Case("wrong magic", (b => b.Magic = 0x49445032)),
        Case("wrong version", b => b.Version = 15),
        Case("negative frame count", b => b.NumFramesOverride = -1),
        Case("huge frame count", b => b.NumFramesOverride = int.MaxValue),
        Case("negative st count", b => b.NumTexCoordsOverride = -5),
        Case("huge st count", b => b.NumTexCoordsOverride = int.MaxValue),
        Case("negative triangle count", b => b.NumTrianglesOverride = -1),
        Case("huge triangle count", b => b.NumTrianglesOverride = 0x7fffffff),
        Case("negative vertex count", b => b.NumVertices = -3),
        Case("st offset past the end", b => b.OffsetTexOverride = 100000),
        Case("negative st offset", b => b.OffsetTexOverride = -4),
        Case("triangle offset past the end", b => b.OffsetTrisOverride = int.MaxValue),
        Case("frame offset past the end", b => b.OffsetFramesOverride = 100000),
        Case("negative frame offset", b => b.OffsetFramesOverride = -40),
        Case("frame size smaller than the vertices need", b => b.FrameSizeOverride = 30),
        Case("negative frame size", b => b.FrameSizeOverride = -1),
        Case("vertex index out of range", b => b.Tris = [(0, 3, 2, 0, 1, 2)]),
        Case("vertex index 65535", b => b.Tris = [(0, 65535, 2, 0, 1, 2)]),
        Case("st index out of range", b => b.Tris = [(0, 1, 2, 0, 1, 3)]),
        Case("normal index 162", b => b.Frames[1] = (Vector3.One, Vector3.Zero, [(1, 2, 3, 0), (4, 5, 6, 162), (7, 8, 9, 2)])),
        Case("normal index 255", b => b.Frames[0] = (Vector3.One, Vector3.Zero, [(1, 2, 3, 255), (4, 5, 6, 1), (7, 8, 9, 2)])),
    ];

    [Theory]
    [MemberData(nameof(Hostile))]
    public void Hostile_headers_and_indices_give_null(string name, Action<Md2Builder> tamper)
    {
        var b = new Md2Builder();
        tamper(b);
        var bytes = b.Build();
        Assert.True(Md2Data.Parse(bytes) is null, name);
    }

    [Fact]
    public void A_normal_index_of_162_used_only_in_a_later_frame_gives_null()
    {
        var b = new Md2Builder();
        b.Frames.Add((Vector3.One, Vector3.Zero, [(1, 2, 3, 0), (4, 5, 6, 1), (7, 8, 9, 162)]));
        Assert.Null(Md2Data.Parse(b.Build()));
        b.Frames[2] = (Vector3.One, Vector3.Zero, [(1, 2, 3, 0), (4, 5, 6, 1), (7, 8, 9, 161)]);
        Assert.Equal(3, Md2Data.Parse(b.Build())?.FrameCount);
    }

    /// <summary>Corners 0..n-1 as (vertex, st): the first 65536 on raw vertex 0 with st = corner, the rest on raw vertex 1.</summary>
    static Md2Builder ManyRenderVertices(int distinct)
    {
        var b = new Md2Builder { NumVertices = 2, Uvs = [], Tris = [] };
        for (var i = 0; i < 65536; i++)
            b.Uvs.Add(((short)(i % 64), (short)(i / 64 % 32)));
        var corners = new List<(ushort v, ushort st)>();
        for (var c = 0; c < distinct; c++)
            corners.Add(c < 65536 ? ((ushort)0, (ushort)c) : ((ushort)1, (ushort)(c - 65536)));
        while (corners.Count % 3 != 0)
            corners.Add(corners[0]);
        for (var k = 0; k < corners.Count; k += 3)
            b.Tris.Add((corners[k].v, corners[k + 1].v, corners[k + 2].v, corners[k].st, corners[k + 1].st, corners[k + 2].st));
        b.Frames = [(Vector3.One, Vector3.Zero, [(1, 2, 3, 0), (4, 5, 6, 1)])];
        return b;
    }

    [Fact]
    public void Exactly_65536_render_vertices_load_and_65537_give_null()
    {
        Assert.Equal(65536, Md2Data.Parse(ManyRenderVertices(65536).Build())?.VertexCount);
        Assert.Null(Md2Data.Parse(ManyRenderVertices(65537).Build()));
    }

    [Fact]
    public void Many_render_vertices_on_one_raw_vertex_over_many_frames_stay_proportional_to_the_file()
    {
        // one raw vertex, 65535 distinct st indices, 6000 frames of 44 bytes: a file under 1 MB whose frames,
        // expanded per render vertex, would be 65535 * 4 * 6000 bytes (1.5 GB)
        var b = new Md2Builder { NumVertices = 1, Uvs = [], Tris = [] };
        for (var i = 0; i < 65535; i++)
            b.Uvs.Add(((short)(i % 64), 0));
        for (var k = 0; k < 65535; k += 3)
            b.Tris.Add((0, 0, 0, (ushort)k, (ushort)(k + 1), (ushort)(k + 2)));
        b.Frames = [];
        for (var f = 0; f < 6000; f++)
            b.Frames.Add((Vector3.One, new Vector3(f, 0, 0), [(1, 2, 3, 4)]));
        var bytes = b.Build();
        Assert.True(bytes.Length < 1_000_000);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var d = Md2Data.Parse(bytes);
        watch.Stop();
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.NotNull(d);
        Assert.Equal(65535, d.VertexCount);
        Assert.Equal(6000, d.FrameCount);
        Assert.True(allocated < 16_000_000, $"allocated {allocated} bytes");
        Assert.True(watch.ElapsedMilliseconds < 2000, $"took {watch.ElapsedMilliseconds} ms");
        // Quake (1,2,3) + (5999,0,0) -> Blitz (2, 3, 6000)
        Assert.Equal(new Vector3(2f, 3f, 6000f), d.Position(5999, 65534));
        Assert.Equal(d.Normal(0, 0), d.Normal(5999, 65534));
    }

    [Fact]
    public void Accessors_out_of_range_throw_argument_exceptions()
    {
        var d = Parse(new Md2Builder());
        Assert.Throws<ArgumentOutOfRangeException>(() => d.Position(2, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => d.Position(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => d.Position(0, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => d.Position(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => d.Normal(2, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => d.Normal(0, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => d.Normal(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => d.DecodeFrame(2, new Vector3[3], new Vector3[3]));
        Assert.Throws<ArgumentException>(() => d.DecodeFrame(0, new Vector3[2], new Vector3[3]));
        Assert.Throws<ArgumentException>(() => d.DecodeFrame(0, new Vector3[3], new Vector3[2]));
    }

    [Fact]
    public void Every_truncation_gives_null_and_never_throws()
    {
        var full = new Md2Builder().Build();
        for (var n = 0; n < full.Length; n++)
            Assert.Null(Md2Data.Parse(full.AsSpan(0, n)));
        Assert.NotNull(Md2Data.Parse(full));
    }

    [Fact]
    public void Random_damage_never_throws()
    {
        var full = new Md2Builder().Build();
        var rng = new Random(2);
        for (var i = 0; i < 3000; i++)
        {
            var copy = (byte[])full.Clone();
            for (var k = 0; k < 1 + i % 6; k++)
                copy[rng.Next(copy.Length)] = (byte)rng.Next(256);
            Md2Data.Parse(copy); // null or data; no exception
        }
    }

    [Fact]
    public void A_missing_or_empty_file_gives_null()
    {
        Assert.Null(Md2Data.Load(Path.Combine(Path.GetTempPath(), "bolt-no-such-file.md2")));
        var empty = Path.Combine(Path.GetTempPath(), "bolt-empty-" + Environment.ProcessId + ".md2");
        File.WriteAllBytes(empty, []);
        try { Assert.Null(Md2Data.Load(empty)); } finally { File.Delete(empty); }
    }

    [Fact]
    public void Load_reads_a_file()
    {
        var path = Path.Combine(Path.GetTempPath(), "bolt-tiny-" + Environment.ProcessId + ".md2");
        File.WriteAllBytes(path, new Md2Builder().Build());
        try { Assert.Equal(2, Md2Data.Load(path)?.FrameCount); } finally { File.Delete(path); }
    }

    // The corpus

    internal static string[] CorpusFiles()
    {
        var env = Environment.GetEnvironmentVariable("BOLT_CORPUS_DIR");
        var root = !string.IsNullOrWhiteSpace(env)
            ? env
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Bolt", "corpus",
                "6beb288cb5962393684a59a4a44ac11524894939");
        var release = Path.Combine(root, "_release");
        return Directory.Exists(release)
            ? Directory.EnumerateFiles(release, "*.md2", new EnumerationOptions { RecurseSubdirectories = true, MatchCasing = MatchCasing.CaseInsensitive }).Order(StringComparer.Ordinal).ToArray()
            : [];
    }

    [Md2DragonFact]
    public void The_dragon_matches_its_header_and_is_plausible()
    {
        var source = CorpusFiles().Single(f => Path.GetFileName(f) == "dragon.md2");
        var copy = Path.Combine(Path.GetTempPath(), "bolt-dragon-" + Environment.ProcessId + ".md2");
        File.Copy(source, copy, true);
        try
        {
            var raw = File.ReadAllBytes(copy);
            int H(int i) => BitConverter.ToInt32(raw, i * 4); // header ints: 6 vertices, 8 triangles, 10 frames
            var d = Md2Data.Load(copy)!;
            Assert.NotNull(d);
            Assert.Equal(H(10), d.FrameCount);
            Assert.Equal(H(8), d.TriangleCount);
            Assert.InRange(d.VertexCount, H(6), 3 * d.TriangleCount);
            CheckSanity(d);
        }
        finally { File.Delete(copy); }
    }

    [Md2CorpusFact]
    public void Every_md2_of_the_corpus_loads()
    {
        foreach (var f in CorpusFiles())
        {
            var d = Md2Data.Load(f);
            Assert.True(d is not null, f);
            Assert.Equal(BitConverter.ToInt32(File.ReadAllBytes(f), 40), d.FrameCount);
            CheckSanity(d);
        }
    }

    static void CheckSanity(Md2Data d)
    {
        Assert.True(d.FrameCount > 0);
        Assert.Equal(d.VertexCount, d.TexCoords.Length);
        foreach (var i in d.Triangles)
            Assert.InRange(i, 0, d.VertexCount - 1);
        var p = new Vector3[d.VertexCount];
        var n = new Vector3[d.VertexCount];
        d.DecodeFrame(0, p, n);
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        foreach (var v in p)
        {
            Assert.True(float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z));
            min = Vector3.Min(min, v);
            max = Vector3.Max(max, v);
        }
        var extent = (max - min).Length();
        Assert.True(extent is > 0.01f and < 100000f, $"extent {extent}");
        foreach (var v in n)
            Assert.InRange(v.Length(), 0.999f, 1.001f);
        Assert.True(d.BoundsMin.X <= min.X && d.BoundsMax.X >= max.X);
    }
}
