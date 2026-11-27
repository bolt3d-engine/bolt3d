using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using Bolt.Scene;
using Bolt.Scene.Collision;
using Bolt.Scene.Geom;

namespace Bolt.Tests.Scene;

/// <summary>
/// <see cref="Terrain"/> (blitz3d/terrain.cpp, terrainrep.cpp and the terrain commands of bbruntime/bbblitz3d.cpp)
/// against real Blitz3D. Every printed value below is what a Blitz program printed, confirmed on Blitz3D 1.98
/// (tools/BlitzOracle, 2026-11-26); the Blitz lines are quoted in the comments. Comparison as in EntityTests: rounded
/// to 6 significant digits; a printed 0.0 demands exactly zero; <c>~v</c> marks a known x87 difference (4 digits).
/// </summary>
public sealed class TerrainTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("bolt-t1-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    // ---------------------------------------------------------------- comparison helpers

    /// <summary>Whether <paramref name="actual"/> prints as <paramref name="expected"/> (Blitz3D prints 6 significant
    /// digits). A value marked <c>~</c> is an x87 last-digit difference: within 2e-6 relative. <c>~~</c> (used once,
    /// with the observed difference beside it) is within 1e-5 relative. <c>~a</c> is within 4e-7 absolute (3e-7 observed: 0.00101885 printed, 0.0010191505 here): the
    /// collision time of a sphere resting on a slope (about 0.001, the epsilon over a move of length 1), where a
    /// last-bit difference in the resting position shows directly.</summary>
    static string? Mismatch(string expected, float actual, string what)
    {
        var absolute = expected.StartsWith("~a");
        var tolerance = expected.StartsWith("~~") ? 1e-5f : expected.StartsWith('~') ? 2e-6f : 0;
        var loose = tolerance > 0;
        var e = float.Parse(expected.TrimStart('~', 'a'), NumberStyles.Float, CultureInfo.InvariantCulture);
        bool ok;
        if (absolute) ok = MathF.Abs(actual - e) <= 4e-7f;
        else if (loose) ok = MathF.Abs(actual - e) <= tolerance * MathF.Abs(e);
        else if (e == 0) ok = actual == 0;
        else ok = e.ToString("E5", CultureInfo.InvariantCulture) == actual.ToString("E5", CultureInfo.InvariantCulture);
        return ok ? null : $"{what}: expected {expected}, got {actual:R}";
    }

    static void AssertPrinted(string expected, string what, params float[] actual)
    {
        var parts = expected.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(parts.Length, actual.Length);
        var all = parts.Select((p, n) => Mismatch(p, actual[n], $"{what}[{n}]")).OfType<string>().ToList();
        Assert.True(all.Count == 0, string.Join("; ", all));
    }

    static void AssertPrinted(string expected, float actual, string what = "") => AssertPrinted(expected, what, actual);

    // ---------------------------------------------------------------- creation

    [Fact]
    public void CreateTerrain_starts_flat_with_Blitz3D_defaults()
    {
        using var world = new World();
        var t = world.CreateTerrain(8);
        Assert.Equal(8, t.Size);                         // Print "size " + TerrainSize(t)  -> size 8
        Assert.Equal(0f, t.GetHeight(3, 3));             // TerrainHeight(t,3,3)        -> 0.0
        Assert.Equal(2000, t.Detail);                    // terrainrep.cpp: setDetail( 2000,false )
        Assert.False(t.DetailMorph);
        Assert.False(t.Shading);
        Assert.Null(t.Parent);
        Assert.Equal(Vector3.Zero, t.GetPosition());
        Assert.Contains(t, world.Entities);
    }

    [Fact]
    public void CreateTerrain_takes_a_parent()
    {
        using var world = new World();
        var p = world.CreatePivot();
        p.SetPosition(1, 2, 3);
        var t = world.CreateTerrain(4, p);
        Assert.Same(p, t.Parent);
        Assert.Equal(new Vector3(1, 2, 3), t.GetPosition(global: true));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(1024, true)]
    [InlineData(16384, true)]    // CreateTerrain(16384) works on Blitz3D 1.98
    [InlineData(0, false)]       // runtime error "Illegal terrain size" (confirmed: 0, -4, 3 stop the program)
    [InlineData(-4, false)]
    [InlineData(3, false)]
    [InlineData(100, false)]
    [InlineData(32768, false)]   // terrainrep.cpp: end_tri_id = size*size*2 overflows an int
    [InlineData(int.MinValue, false)]
    public void IsValidSize_is_a_power_of_two_the_triangle_ids_fit(int size, bool valid)
    {
        Assert.Equal(valid, Terrain.IsValidSize(size));
        if (valid) return;
        using var world = new World();
        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreateTerrain(size));
        Assert.Empty(world.Entities);
    }

    [Fact]
    public void Detail_and_shading_are_stored()
    {
        using var world = new World();
        var t = world.CreateTerrain(4);
        t.SetDetail(500, morph: true);
        t.Shading = true;
        Assert.Equal(500, t.Detail);
        Assert.True(t.DetailMorph);
        Assert.True(t.Shading);
    }

    // ---------------------------------------------------------------- heights

    [Fact]
    public void Heights_are_stored_as_one_byte_like_Blitz3D()
    {
        // ModifyTerrain t,2,2,v : Print TerrainHeight(t,2,2)
        using var world = new World();
        var t = world.CreateTerrain(8);
        (float Set, string Printed)[] cases =
        [
            (0.5f, "0.498039"), (2.0f, "0.996078"), (1.5f, "0.494118"), (-0.5f, "0.505882"), (-0.001f, "0.0"),
            (-1.0f, "0.00392157"), (1000.0f, "~0.0941177"), (10000000000.0f, "0.0"), (-10000000000.0f, "0.0"),
            (0.999f, "0.996078"), (0.3f, "0.298039"), (0.7f, "0.698039"), (float.NaN, "0.0"),
        ];
        foreach (var (set, printed) in cases)
        {
            t.SetHeight(2, 2, set);
            AssertPrinted(printed, t.GetHeight(2, 2), $"height {set}");
        }
    }

    [Fact]
    public void Every_byte_value_reads_back_as_itself()
    {
        // For i=0 To 255 : ModifyTerrain t,1,1,i/255.0 : v=Int(TerrainHeight(t,1,1)*255.0) : ... no differences,
        // and the same for (i+0.5)/255.0.
        using var world = new World();
        var t = world.CreateTerrain(8);
        for (var i = 0; i < 256; i++)
        {
            t.SetHeight(1, 1, i / 255.0f);
            Assert.Equal(i / 255.0f, t.GetHeight(1, 1));
            t.SetHeight(1, 1, (i + 0.5f) / 255.0f);
            Assert.Equal(i / 255.0f, t.GetHeight(1, 1));
        }
    }

    [Fact]
    public void Grid_indices_wrap_at_the_far_edge_and_read_0_beyond()
    {
        using var world = new World();
        var t = world.CreateTerrain(8);
        t.SetHeight(0, 0, 0.6f);
        // Print TerrainHeight 8,0 / 0,8 / 8,8 / 9,0 / -1,0 / 16,0 -> 0.6 0.6 0.6 0.0 0.0 0.0
        AssertPrinted("0.6 0.6 0.6 0.0 0.0 0.0", "edge",
            t.GetHeight(8, 0), t.GetHeight(0, 8), t.GetHeight(8, 8), t.GetHeight(9, 0), t.GetHeight(-1, 0),
            t.GetHeight(16, 0));
        Assert.Equal(0f, t.GetHeight(int.MinValue, int.MaxValue));

        // ModifyTerrain t,8,3,0.4 : TerrainHeight(t,0,3) TerrainHeight(t,8,3) -> 0.4 0.4
        t.SetHeight(8, 3, 0.4f);
        AssertPrinted("0.4 0.4", "m8", t.GetHeight(0, 3), t.GetHeight(8, 3));
        // ModifyTerrain t,9,4,0.4 : TerrainHeight(t,1,4) -> 0.0 ; ModifyTerrain t,-1,5,0.4 : TerrainHeight(t,7,5) -> 0.0
        t.SetHeight(9, 4, 0.4f);
        t.SetHeight(-1, 5, 0.4f);
        t.SetHeight(int.MaxValue, int.MinValue, 0.4f);
        AssertPrinted("0.0 0.0", "beyond", t.GetHeight(1, 4), t.GetHeight(7, 5));
        // ModifyTerrain t,3,6,0.8,1 -> 0.8
        t.SetHeight(3, 6, 0.8f, realtime: true);
        AssertPrinted("0.8", t.GetHeight(3, 6));
    }

    [Fact]
    public void A_one_cell_terrain_reads_its_one_height_at_every_corner()
    {
        // t1=CreateTerrain(1) : ModifyTerrain t1,1,1,0.2 : TerrainSize, TerrainHeight 0,0 and 1,0 -> 1 0.2 0.2
        using var world = new World();
        var t = world.CreateTerrain(1);
        t.SetHeight(1, 1, 0.2f);
        Assert.Equal(1, t.Size);
        AssertPrinted("0.2 0.2", "t1", t.GetHeight(0, 0), t.GetHeight(1, 0));
    }

    // ---------------------------------------------------------------- TerrainX/Y/Z

    static readonly float[][] Points =
    [
        [0.5f, 0, 0.5f], [1.25f, 7, 2.75f], [3.5f, 0, 3.5f], [3.9f, 1, 0.1f], [-0.5f, 0, 1], [4.5f, 0, 2], [2, 0, 2],
        [0.3f, 0, 3.8f],
    ];

    [Fact]
    public void TerrainXYZ_interpolate_between_grid_points_on_a_moved_scaled_and_turned_terrain()
    {
        // t=CreateTerrain(4) : ModifyTerrain t,gx,gz,((gx*37+gz*91) Mod 255)/255.0 for gx,gz in 0..3
        using var world = new World();
        var t = world.CreateTerrain(4);
        for (var gz = 0; gz < 4; gz++)
            for (var gx = 0; gx < 4; gx++)
                t.SetHeight(gx, gz, (gx * 37 + gz * 91) % 255 / 255.0f);

        string[] a =
        [
            "0.5 0.25098 0.5", "1.25 0.350245 2.75", "3.5 0.252941 3.5", "3.9 0.0792156 0.1", "-0.5 0.178431 1.0",
            "4.5 0.356863 2.0", "2.0 0.00392157 2.0", "0.3 0.0576471 3.8",
        ];
        for (var i = 0; i < Points.Length; i++)
        {
            var p = Points[i];
            AssertPrinted(a[i], $"A{i + 1}", t.TerrainX(p[0], p[1], p[2]), t.TerrainY(p[0], p[1], p[2]), t.TerrainZ(p[0], p[1], p[2]));
        }

        // PositionEntity t,10,-2,5 : ScaleEntity t,2,30,3 ; points x*2+10, y, z*3+5
        t.SetPosition(10, -2, 5);
        t.SetScale(2, 30, 3);
        string[] b =
        [
            "11.0 5.52941 6.5", "12.5 8.50735 13.25", "17.0 5.58823 15.5", "17.8 0.376476 5.3", "9.0 3.35294 8.0",
            "19.0 8.70588 11.0", "14.0 -1.88235 11.0", "10.6 -0.270587 16.4",
        ];
        for (var i = 0; i < Points.Length; i++)
        {
            var p = Points[i];
            var v = t.TerrainPoint(new Vector3(p[0] * 2 + 10, p[1], p[2] * 3 + 5));
            AssertPrinted(b[i], $"B{i + 1}", v.X, v.Y, v.Z);
        }

        // p=CreatePivot() : TurnEntity p,10,30,5 : PositionEntity p,1,2,3 : EntityParent t,p,False
        var pivot = world.CreatePivot();
        pivot.Turn(10, 30, 5);
        pivot.SetPosition(1, 2, 3);
        t.SetParent(pivot, keepGlobal: false);
        string[] c =
        [
            "0.476235 0.143939 0.515585", "2.35761 0.291265 2.02355", "3.44915 0.30799 3.53335",
            "3.93906 0.763426 0.0743809", "-0.488926 -0.0670765 0.992736", "4.39711 0.623227 2.06748",
            "1.96269 0.225965 2.02447", "0.338265 -0.231773 3.7749",
        ];
        for (var i = 0; i < Points.Length; i++)
        {
            var p = Points[i];
            AssertPrinted(c[i], $"C{i + 1}", t.TerrainX(p[0], p[1], p[2]), t.TerrainY(p[0], p[1], p[2]), t.TerrainZ(p[0], p[1], p[2]));
        }
    }

    [Fact]
    public void TerrainY_of_NaN_and_huge_coordinates_does_not_throw()
    {
        using var world = new World();
        var t = world.CreateTerrain(4);
        t.SetHeight(1, 1, 1);
        Assert.True(float.IsNaN(t.TerrainY(float.NaN, 0, 0)));
        Assert.Equal(0f, t.TerrainY(1e20f, 0, 1e20f));
        Assert.Equal(0f, t.TerrainY(-1e20f, 0, 3));
    }

    // ---------------------------------------------------------------- copy

    [Fact]
    public void A_copy_is_not_a_terrain()
    {
        // c=CopyEntity(t) : EntityClass$(c) -> Pivot (terrain.h does not override clone(), so Object::clone runs)
        using var world = new World();
        var t = world.CreateTerrain(8);
        t.SetHeight(1, 1, 0.5f);
        t.Name = "land";
        t.SetPosition(1, 2, 3);
        var child = world.CreatePivot(t);
        var copy = t.Copy();
        Assert.IsNotType<Terrain>(copy);
        Assert.Empty(((Model)copy).Surfaces);
        Assert.Equal("land", copy.Name);
        Assert.Equal(new Vector3(1, 2, 3), copy.GetPosition());
        Assert.Single(copy.Children);
        Assert.IsType<Pivot>(copy.Children[0]);
        var result = HitResult.None;
        Assert.False(copy.TestHit(new HitQuery(new BLine(new BVector(1, 5, 1), new BVector(0, -10, 0)), 0, copy.WorldTform), ref result));
        _ = child;
    }

    [Fact]
    public void Freed_terrain_throws()
    {
        using var world = new World();
        var t = world.CreateTerrain(4);
        t.Free();
        Assert.Throws<ObjectDisposedException>(() => t.GetHeight(0, 0));
        Assert.Throws<ObjectDisposedException>(() => t.SetHeight(0, 0, 1));
        Assert.Throws<ObjectDisposedException>(() => t.TerrainY(0, 0, 0));
        Assert.Throws<ObjectDisposedException>(() => _ = t.Size);
    }

    // ---------------------------------------------------------------- loading

    static void WriteBmp(string path, int w, int h, Func<int, int, (int R, int G, int B)> pixel)
    {
        var row = (w * 3 + 3) & ~3;
        var data = new byte[row * h];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var (r, g, b) = pixel(x, y);
                var o = (h - 1 - y) * row + x * 3;
                data[o] = (byte)b;
                data[o + 1] = (byte)g;
                data[o + 2] = (byte)r;
            }
        using var f = new BinaryWriter(File.Create(path));
        f.Write("BM"u8);
        f.Write(54 + data.Length); f.Write(0); f.Write(54);
        f.Write(40); f.Write(w); f.Write(h); f.Write((short)1); f.Write((short)24); f.Write(0); f.Write(data.Length);
        f.Write(2835); f.Write(2835); f.Write(0); f.Write(0);
        f.Write(data);
    }

    string Four()
    {
        var path = Path.Combine(_dir, "four.bmp");
        WriteBmp(path, 4, 4, (x, y) => (x * 60 % 256, y * 70 % 256, x * y * 20 % 256));
        return path;
    }

    static void AssertRows(string[] rows, Terrain t, int columns)
    {
        for (var z = 0; z < rows.Length; z++)
            AssertPrinted(rows[z], $"z{z}", Enumerable.Range(0, columns).Select(x => t.GetHeight(x, z)).ToArray());
    }

    [Fact]
    public void LoadTerrain_takes_the_brightest_channel_bottom_row_first()
    {
        // t=LoadTerrain("four.bmp") : TerrainSize, then TerrainHeight(t,x,z) for z,x in 0..4
        // (pixel x,y = R x*60, G y*70, B x*y*20: the manual says red, real Blitz3D takes the largest channel)
        using var world = new World();
        var t = world.LoadTerrain(Four(), null, out var error);
        Assert.Equal(TerrainLoadError.None, error);
        Assert.NotNull(t);
        Assert.Equal(4, t.Size);
        AssertRows(
        [
            "0.823529 0.823529 0.823529 0.823529 0.823529",
            "0.54902 0.54902 0.54902 0.705882 0.54902",
            "0.27451 0.27451 0.470588 0.705882 0.27451",
            "0.0 0.235294 0.470588 0.705882 0.0",
            "0.823529 0.823529 0.823529 0.823529 0.823529",
        ], t, 5);
    }

    [Fact]
    public void LoadTerrain_of_a_one_pixel_image_is_a_one_cell_terrain()
    {
        // one.bmp: 1x1, R200 G10 B30 -> TerrainSize 1, TerrainHeight 0,0 and 1,1 -> 1 0.784314 0.784314
        var path = Path.Combine(_dir, "one.bmp");
        WriteBmp(path, 1, 1, (_, _) => (200, 10, 30));
        using var world = new World();
        var t = world.LoadTerrain(path);
        Assert.NotNull(t);
        Assert.Equal(1, t.Size);
        AssertPrinted("0.784314 0.784314", "one", t.GetHeight(0, 0), t.GetHeight(1, 1));
    }

    [Fact]
    public void LoadTerrain_of_a_PNG()
    {
        // p8.png: 8x8 RGB, pixel x,y = R x*30, G y*30, B 7 -> 8 0.705882 0.823529 0.027451 0.705882
        var path = Path.Combine(_dir, "p8.png");
        File.WriteAllBytes(path, Png8());
        using var world = new World();
        var t = world.LoadTerrain(path);
        Assert.NotNull(t);
        Assert.Equal(8, t.Size);
        AssertPrinted("0.705882 0.823529 0.027451 0.705882", "p8", t.GetHeight(1, 1), t.GetHeight(7, 0), t.GetHeight(0, 7), t.GetHeight(6, 6));
    }

    static byte[] Png8()
    {
        static byte[] Chunk(string type, byte[] data)
        {
            var t = System.Text.Encoding.ASCII.GetBytes(type);
            var crc = Crc32([.. t, .. data]);
            return [.. BigEndian((uint)data.Length), .. t, .. data, .. BigEndian(crc)];
        }
        static uint Crc32(byte[] bytes)
        {
            var c = 0xFFFFFFFFu;
            foreach (var b in bytes)
            {
                c ^= b;
                for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            }
            return ~c;
        }
        static byte[] BigEndian(uint v) => [(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v];
        var raw = new List<byte>();
        for (var y = 0; y < 8; y++)
        {
            raw.Add(0);
            for (var x = 0; x < 8; x++) raw.AddRange([(byte)(x * 30), (byte)(y * 30), 7]);
        }
        var z = new MemoryStream();
        using (var zs = new ZLibStream(z, CompressionLevel.Optimal, leaveOpen: true)) zs.Write(raw.ToArray());
        byte[] ihdr = [.. BigEndian(8), .. BigEndian(8), 8, 2, 0, 0, 0];
        return [0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10, .. Chunk("IHDR", ihdr), .. Chunk("IDAT", z.ToArray()), .. Chunk("IEND", [])];
    }

    [Theory]
    // Each stops real Blitz3D with a runtime error (bbLoadTerrain's RTEX): "Terrain must be square",
    // "Illegal terrain size", "Unable to load heightmap image".
    [InlineData("wide", TerrainLoadError.NotSquare)]          // 5000x3
    [InlineData("four_by_eight", TerrainLoadError.NotSquare)] // 4x8
    [InlineData("three", TerrainLoadError.IllegalSize)]       // 3x3
    [InlineData("hdr", TerrainLoadError.Unreadable)]          // the first 20 bytes of four.bmp
    [InlineData("missing", TerrainLoadError.Unreadable)]
    [InlineData("p8t", TerrainLoadError.Unreadable)]          // the first half of p8.png
    [InlineData("garbage", TerrainLoadError.Unreadable)]
    public void LoadTerrain_fails_as_Blitz3D_stops(string name, TerrainLoadError expected)
    {
        var path = Path.Combine(_dir, name + (name == "p8t" ? ".png" : ".bmp"));
        switch (name)
        {
            case "wide": WriteBmp(path, 5000, 3, (x, y) => (x % 256, y * 50, 0)); break;
            case "four_by_eight": WriteBmp(path, 4, 8, (x, y) => (x * 60, y * 30, 0)); break;
            case "three": WriteBmp(path, 3, 3, (x, y) => (x * 80, y * 80, 10)); break;
            case "hdr": File.WriteAllBytes(path, File.ReadAllBytes(Four())[..20]); break;
            case "p8t": var png = Png8(); File.WriteAllBytes(path, png[..(png.Length / 2)]); break;
            case "garbage": File.WriteAllBytes(path, [1, 2, 3, 4, 5, 6, 7, 8, 9]); break;
        }
        using var world = new World();
        Assert.Null(world.LoadTerrain(path, null, out var error));
        Assert.Equal(expected, error);
        Assert.Null(world.LoadTerrain(path));
        Assert.Empty(world.Entities);
    }

    [Fact]
    public void LoadTerrain_of_a_huge_claimed_size_fails_without_decoding()
    {
        // A BMP header claiming 100000x100000 pixels and no data: not a terrain size (larger than any valid one).
        var path = Path.Combine(_dir, "huge.bmp");
        var bytes = File.ReadAllBytes(Four())[..54];
        BitConverter.GetBytes(100000).CopyTo(bytes, 18);
        BitConverter.GetBytes(100000).CopyTo(bytes, 22);
        File.WriteAllBytes(path, bytes);
        using var world = new World();
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Null(world.LoadTerrain(path, null, out var error));
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 10_000_000);
        Assert.Equal(TerrainLoadError.IllegalSize, error);
    }

    [Theory]
    [InlineData(16384)]
    [InlineData(4096)]
    public void LoadTerrain_of_a_valid_claimed_size_with_no_data_fails_without_decoding(int side)
    {
        // A BMP header claiming side x side (a valid terrain size, more than 4M pixels) and no pixel data. Blitz3D
        // would allocate the image (1 GB for 16384) and make a flat terrain; here a claim larger than DecodeFirstPixels
        // must be backed by the file's length, so this is unreadable, allocating next to nothing. (Short BMPs within
        // that limit still load with black pixels, as on Blitz3D.)
        var path = Path.Combine(_dir, "claim.bmp");
        var bytes = File.ReadAllBytes(Four())[..54];
        BitConverter.GetBytes(side).CopyTo(bytes, 18);
        BitConverter.GetBytes(side).CopyTo(bytes, 22);
        File.WriteAllBytes(path, bytes);
        using var world = new World();
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Null(world.LoadTerrain(path, null, out var error));
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 10_000_000);
        Assert.Equal(TerrainLoadError.Unreadable, error);
        Assert.Empty(world.Entities);
    }

    [Theory]
    [InlineData(12, 1)]    // OS/2 BITMAPCOREHEADER: 16-bit sizes, bit count at 24
    [InlineData(16, 1)]    // OS/2 2.x short header: bit count at 28
    [InlineData(64, 1)]    // OS/2 2.x full header
    [InlineData(40, 0)]    // a bit count of 0 holds nothing
    public void LoadTerrain_of_a_small_bmp_claiming_a_huge_size_fails_without_decoding(int headerSize, int bits)
    {
        // 16384x16384 claimed by a file of a few dozen bytes: unreadable, allocating next to nothing, whatever the
        // header kind.
        var bytes = new byte[14 + headerSize + 8];
        bytes[0] = (byte)'B'; bytes[1] = (byte)'M';
        BitConverter.GetBytes(bytes.Length).CopyTo(bytes, 2);
        BitConverter.GetBytes(14 + headerSize + 8).CopyTo(bytes, 10);
        BitConverter.GetBytes(headerSize).CopyTo(bytes, 14);
        if (headerSize == 12)
        {
            BitConverter.GetBytes((ushort)16384).CopyTo(bytes, 18);
            BitConverter.GetBytes((ushort)16384).CopyTo(bytes, 20);
            BitConverter.GetBytes((ushort)1).CopyTo(bytes, 22);
            BitConverter.GetBytes((ushort)bits).CopyTo(bytes, 24);
            bytes[29] = 255;   // palette entry 1 blue: bytes 28.. are no bit count here
        }
        else
        {
            BitConverter.GetBytes(16384).CopyTo(bytes, 18);
            BitConverter.GetBytes(16384).CopyTo(bytes, 22);
            BitConverter.GetBytes((ushort)1).CopyTo(bytes, 26);
            BitConverter.GetBytes((ushort)bits).CopyTo(bytes, 28);
        }
        var path = Path.Combine(_dir, "claim.bmp");
        File.WriteAllBytes(path, bytes);
        using var world = new World();
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Null(world.LoadTerrain(path, null, out var error));
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 10_000_000);
        Assert.Equal(TerrainLoadError.Unreadable, error);
    }

    [Theory]
    [InlineData(3, 32)]    // BI_BITFIELDS: uncompressed rows behind three colour masks
    [InlineData(3, 16)]
    [InlineData(6, 32)]    // BI_ALPHABITFIELDS: the same with an alpha mask
    [InlineData(1, 8)]     // RLE8: at best 255 pixels in two bytes
    [InlineData(2, 4)]     // RLE4
    [InlineData(4, 24)]    // an embedded JPEG
    [InlineData(5, 24)]    // an embedded PNG
    public void LoadTerrain_of_a_small_compressed_bmp_claiming_a_huge_size_fails_without_decoding(int compression, int bits)
    {
        // A BITMAPINFOHEADER claiming 4096x4096 with a compression other than "none" and next to no pixel data. The
        // bit-field kinds hold plain rows, so the file must hold them all, as an uncompressed one; no other kind can
        // pack 16 million pixels into a few bytes either. (Before, any compression skipped the length check and the
        // bit-field file loaded as a flat terrain after decoding 64 MB.)
        var bytes = new byte[54 + 16];
        bytes[0] = (byte)'B'; bytes[1] = (byte)'M';
        BitConverter.GetBytes(bytes.Length).CopyTo(bytes, 2);
        BitConverter.GetBytes(54 + 12).CopyTo(bytes, 10);
        BitConverter.GetBytes(40).CopyTo(bytes, 14);
        BitConverter.GetBytes(4096).CopyTo(bytes, 18);
        BitConverter.GetBytes(4096).CopyTo(bytes, 22);
        BitConverter.GetBytes((ushort)1).CopyTo(bytes, 26);
        BitConverter.GetBytes((ushort)bits).CopyTo(bytes, 28);
        BitConverter.GetBytes(compression).CopyTo(bytes, 30);
        BitConverter.GetBytes(bits == 16 ? 0xF800 : 0xFF0000).CopyTo(bytes, 54);   // the red, green and blue masks
        BitConverter.GetBytes(bits == 16 ? 0x07E0 : 0x00FF00).CopyTo(bytes, 58);
        BitConverter.GetBytes(bits == 16 ? 0x001F : 0x0000FF).CopyTo(bytes, 62);
        var path = Path.Combine(_dir, "claim.bmp");
        File.WriteAllBytes(path, bytes);
        using var world = new World();
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Null(world.LoadTerrain(path, null, out var error));
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 10_000_000);
        Assert.Equal(TerrainLoadError.Unreadable, error);
        Assert.Empty(world.Entities);
    }

    [Fact]
    public void LoadTerrain_of_a_large_bit_field_bmp_that_holds_its_rows_is_decoded()
    {
        // A complete 4096x4096 16-bit 5-6-5 BI_BITFIELDS BMP, all black but the first pixel of the second row from the
        // bottom (full green): long enough for its rows, so it is decoded.
        const int side = 4096, row = side * 2;
        var bytes = new byte[66 + row * side];
        bytes[0] = (byte)'B'; bytes[1] = (byte)'M';
        BitConverter.GetBytes(bytes.Length).CopyTo(bytes, 2);
        BitConverter.GetBytes(66).CopyTo(bytes, 10);
        BitConverter.GetBytes(40).CopyTo(bytes, 14);
        BitConverter.GetBytes(side).CopyTo(bytes, 18);
        BitConverter.GetBytes(side).CopyTo(bytes, 22);
        BitConverter.GetBytes((ushort)1).CopyTo(bytes, 26);
        BitConverter.GetBytes((ushort)16).CopyTo(bytes, 28);
        BitConverter.GetBytes(3).CopyTo(bytes, 30);
        BitConverter.GetBytes(0xF800).CopyTo(bytes, 54);
        BitConverter.GetBytes(0x07E0).CopyTo(bytes, 58);
        BitConverter.GetBytes(0x001F).CopyTo(bytes, 62);
        BitConverter.GetBytes((ushort)0x07E0).CopyTo(bytes, 66 + row);
        var path = Path.Combine(_dir, "fields.bmp");
        File.WriteAllBytes(path, bytes);
        using var world = new World();
        var t = world.LoadTerrain(path, null, out var error);
        Assert.Equal(TerrainLoadError.None, error);
        Assert.NotNull(t);
        Assert.Equal(side, t.Size);
        Assert.Equal(1f, t.GetHeight(0, 1));
        Assert.Equal(0f, t.GetHeight(0, 0));
        Assert.Equal(0f, t.GetHeight(1, 1));
    }

    /// <summary>A grey baseline JPEG of <paramref name="side"/> x <paramref name="side"/> pixels whose every 8x8 block
    /// is the shortest there is (two bits: no change of brightness, end of block), followed by
    /// <paramref name="dataBytes"/> bytes of such blocks: mid grey (128) all over when complete.</summary>
    static byte[] GreyJpeg(int side, int dataBytes)
    {
        var f = new List<byte> { 0xFF, 0xD8 };
        f.AddRange([0xFF, 0xDB, 0, 67, 0]);                        // quantisation table 0: all ones
        f.AddRange(Enumerable.Repeat((byte)1, 64));
        f.AddRange([0xFF, 0xC0, 0, 11, 8, (byte)(side >> 8), (byte)side, (byte)(side >> 8), (byte)side, 1, 1, 0x11, 0]);
        foreach (var table in new byte[] { 0x00, 0x10 })           // DC and AC table 0: one code of one bit, symbol 0
        {
            f.AddRange([0xFF, 0xC4, 0, 20, table, 1]);
            f.AddRange(new byte[15]);
            f.Add(0);
        }
        f.AddRange([0xFF, 0xDA, 0, 8, 1, 1, 0x00, 0, 63, 0]);
        f.AddRange(new byte[dataBytes]);
        f.AddRange([0xFF, 0xD9]);
        return [.. f];
    }

    [Fact]
    public void LoadTerrain_reads_a_jpeg()
    {
        // The JPEG the next two tests are made of, small: 8x8 mid grey, so every height is 128/255.
        var path = Path.Combine(_dir, "grey.jpg");
        File.WriteAllBytes(path, GreyJpeg(8, 1));
        using var world = new World();
        var t = world.LoadTerrain(path, null, out var error);
        Assert.Equal(TerrainLoadError.None, error);
        Assert.NotNull(t);
        Assert.Equal(8, t.Size);
        Assert.Equal(128 / 255f, t.GetHeight(0, 0));
        Assert.Equal(128 / 255f, t.GetHeight(7, 7));
    }

    [Fact]
    public void LoadTerrain_of_a_small_jpeg_claiming_a_huge_size_fails_without_decoding()
    {
        // 4096x4096 claimed by a JPEG of about 130 bytes. The decoder reads zeros past the end of the data, so it
        // would decode this into a flat terrain (after allocating some 150 MB); a JPEG needs at least one bit for
        // each 8x8 block, so a file this short cannot hold the image: unreadable without decoding.
        var path = Path.Combine(_dir, "claim.jpg");
        File.WriteAllBytes(path, GreyJpeg(4096, 1));
        // The length check itself, so that each row fails when its branch lets the file through (the decoder refuses
        // most of these files anyway, which the lines below cannot tell apart).
        Assert.False(World.FileCanHold(path, 4096, 4096));
        using var world = new World();
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Null(world.LoadTerrain(path, null, out var error));
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 10_000_000);
        Assert.Equal(TerrainLoadError.Unreadable, error);
        Assert.Empty(world.Entities);
    }

    [Theory]
    [InlineData(1, 8, new byte[] { 2, 1, 0, 0, 2, 0, 0, 1 })]       // RLE8: two of entry 1, end of line, two of entry 0, end
    [InlineData(2, 4, new byte[] { 2, 0x11, 0, 0, 2, 0, 0, 1 })]    // RLE4: the same
    public void Run_length_bmps_are_not_read(int compression, int bits, byte[] data)
    {
        // A complete, valid 2x2 run-length BMP (palette: black, white). Real Blitz3D reads these; Bolt's image decoder
        // does not, so they are "not loaded" as a picture, a texture and a heightmap (docs/blitz-differences.md).
        var bytes = new byte[62 + data.Length];
        bytes[0] = (byte)'B'; bytes[1] = (byte)'M';
        BitConverter.GetBytes(bytes.Length).CopyTo(bytes, 2);
        BitConverter.GetBytes(62).CopyTo(bytes, 10);
        BitConverter.GetBytes(40).CopyTo(bytes, 14);
        BitConverter.GetBytes(2).CopyTo(bytes, 18);
        BitConverter.GetBytes(2).CopyTo(bytes, 22);
        BitConverter.GetBytes((ushort)1).CopyTo(bytes, 26);
        BitConverter.GetBytes((ushort)bits).CopyTo(bytes, 28);
        BitConverter.GetBytes(compression).CopyTo(bytes, 30);
        BitConverter.GetBytes(data.Length).CopyTo(bytes, 34);
        BitConverter.GetBytes(2).CopyTo(bytes, 46);   // colours used
        bytes[58] = bytes[59] = bytes[60] = 255;      // palette entry 1: white
        data.CopyTo(bytes, 62);
        var path = Path.Combine(_dir, $"rle{bits}.bmp");
        File.WriteAllBytes(path, bytes);
        Assert.Throws<InvalidDataException>(() => Bolt.Texture.LoadPixels(path, out _, out _));
        using var world = new World();
        Assert.Null(world.LoadTerrain(path, null, out var error));
        Assert.Equal(TerrainLoadError.Unreadable, error);
    }

    [Fact]
    public void LoadTerrain_of_a_large_jpeg_that_holds_its_blocks_is_decoded()
    {
        // The same JPEG complete: 4096x4096 is 262144 blocks of two bits, 65536 bytes of data.
        var path = Path.Combine(_dir, "whole.jpg");
        File.WriteAllBytes(path, GreyJpeg(4096, 65536));
        using var world = new World();
        var t = world.LoadTerrain(path, null, out var error);
        Assert.Equal(TerrainLoadError.None, error);
        Assert.NotNull(t);
        Assert.Equal(4096, t.Size);
        Assert.Equal(128 / 255f, t.GetHeight(0, 0));
        Assert.Equal(128 / 255f, t.GetHeight(4095, 4095));
    }

    [Fact]
    public void LoadTerrain_of_a_large_bmp_with_an_os2_header_is_decoded()
    {
        // A complete 4096x4096 one-bit BMP with the 12-byte BITMAPCOREHEADER: no bit count or compression at bytes
        // 28 and 30 (they are the palette there: black, then blue 255), so the length check of FileCanHold does not
        // apply and the image is decoded. Its only blue pixel is the first of the second row from the bottom.
        const int side = 4096, row = side / 8;
        var bytes = new byte[44 + row * side];
        bytes[0] = (byte)'B'; bytes[1] = (byte)'M';
        BitConverter.GetBytes(bytes.Length).CopyTo(bytes, 2);
        BitConverter.GetBytes(44).CopyTo(bytes, 10);   // palette, 12 bytes of padding (the decoder counts the palette from the offset)
        BitConverter.GetBytes(12).CopyTo(bytes, 14);
        BitConverter.GetBytes((ushort)side).CopyTo(bytes, 18);
        BitConverter.GetBytes((ushort)side).CopyTo(bytes, 20);
        BitConverter.GetBytes((ushort)1).CopyTo(bytes, 22);
        BitConverter.GetBytes((ushort)1).CopyTo(bytes, 24);
        bytes[29] = 255;              // palette entry 1: blue 255 (entry 0 black)
        bytes[44 + row] = 0x80;       // second row from the bottom, first pixel: entry 1
        var path = Path.Combine(_dir, "core.bmp");
        File.WriteAllBytes(path, bytes);
        using var world = new World();
        var t = world.LoadTerrain(path, null, out var error);
        Assert.Equal(TerrainLoadError.None, error);
        Assert.NotNull(t);
        Assert.Equal(side, t.Size);
        Assert.Equal(1f, t.GetHeight(0, 1));
        Assert.Equal(0f, t.GetHeight(0, 0));
        Assert.Equal(0f, t.GetHeight(1, 1));
    }

    [Fact]
    public void LoadTerrain_of_a_claimed_size_beyond_its_png_data_fails_without_decoding()
    {
        // A PNG's pixels cannot shrink more than about 1032 times (deflate's limit), so an 8x8 PNG with its header
        // patched to claim 16384x16384 cannot hold that image: unreadable without decoding.
        var path = Path.Combine(_dir, "claim.png");
        var png = Png8();
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(16), 16384);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(20), 16384);
        File.WriteAllBytes(path, png);
        using var world = new World();
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Null(world.LoadTerrain(path, null, out var error));
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 10_000_000);
        Assert.Equal(TerrainLoadError.Unreadable, error);
    }

    [Theory]
    // The first n bytes of four.bmp (54 bytes of header, then rows of 12 bytes bottom row first): real Blitz3D
    // loads what is there and reads the missing pixels as black.
    [InlineData(54, new[] { "0.0 0.0 0.0 0.0", "0.0 0.0 0.0 0.0", "0.0 0.0 0.0 0.0", "0.0 0.0 0.0 0.0" })]
    [InlineData(57, new[] { "0.823529 0.0 0.0 0.0", "0.0 0.0 0.0 0.0", "0.0 0.0 0.0 0.0", "0.0 0.0 0.0 0.0" })]
    [InlineData(60, new[] { "0.823529 0.823529 0.0 0.0", "0.0 0.0 0.0 0.0", "0.0 0.0 0.0 0.0", "0.0 0.0 0.0 0.0" })]
    [InlineData(66, new[] { "0.823529 0.823529 0.823529 0.823529", "0.0 0.0 0.0 0.0", "0.0 0.0 0.0 0.0", "0.0 0.0 0.0 0.0" })]
    [InlineData(80, new[] { "0.823529 0.823529 0.823529 0.823529", "0.54902 0.54902 0.54902 0.705882", "0.27451 0.0 0.0 0.0", "0.0 0.0 0.0 0.0" })]
    [InlineData(101, new[] { "0.823529 0.823529 0.823529 0.823529", "0.54902 0.54902 0.54902 0.705882", "0.27451 0.27451 0.470588 0.705882", "0.0 0.235294 0.470588 0.0" })]
    public void LoadTerrain_of_a_truncated_BMP_reads_missing_pixels_as_black(int length, string[] rows)
    {
        var path = Path.Combine(_dir, $"tr{length}.bmp");
        File.WriteAllBytes(path, File.ReadAllBytes(Four())[..length]);
        using var world = new World();
        var t = world.LoadTerrain(path, null, out var error);
        Assert.Equal(TerrainLoadError.None, error);
        Assert.NotNull(t);
        AssertRows(rows, t, 4);
    }

    // ---------------------------------------------------------------- the corpus heightmaps

    static string? CorpusFile(string relative)
    {
        var env = Environment.GetEnvironmentVariable("BOLT_CORPUS_DIR");
        var root = !string.IsNullOrWhiteSpace(env)
            ? env
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Bolt", "corpus",
                "6beb288cb5962393684a59a4a44ac11524894939");
        var path = Path.Combine(root, "_release", relative);
        return File.Exists(path) ? path : null;
    }

    /// <summary>A fact over a file of the Blitz3D corpus: skipped, with the reason, when the corpus is not cached.</summary>
    public sealed class CorpusFileFactAttribute : FactAttribute
    {
        public CorpusFileFactAttribute(string relative)
        {
            if (CorpusFile(relative) is null)
                Skip = $"the Blitz3D corpus is not cached (%LOCALAPPDATA%/Bolt/corpus or BOLT_CORPUS_DIR): no {relative}";
        }
    }

    Terrain LoadCopy(World world, string relative)
    {
        var path = Path.Combine(_dir, Path.GetFileName(relative));
        File.Copy(CorpusFile(relative)!, path);
        var t = world.LoadTerrain(path, null, out var error);
        Assert.Equal(TerrainLoadError.None, error);
        return t!;
    }

    static void AssertSamples(Terrain t, string samples)
    {
        foreach (var line in samples.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = line.Split(' ');
            var xz = parts[0].Split(',');
            int x = int.Parse(xz[0], CultureInfo.InvariantCulture), z = int.Parse(xz[1], CultureInfo.InvariantCulture);
            AssertPrinted(parts[1], t.GetHeight(x, z), parts[0]);
        }
    }

    [CorpusFileFact("samples/mak/castle/environ/heightmap_256.BMP")]
    public void LoadTerrain_of_the_castle_heightmap_24_bit()
    {
        // t=LoadTerrain("heightmap_256.BMP") : Print TerrainSize(t), then x+","+z+" "+TerrainHeight(t,x,z)
        using var world = new World();
        var t = LoadCopy(world, "samples/mak/castle/environ/heightmap_256.BMP");
        Assert.Equal(256, t.Size);
        AssertSamples(t, """
            0,0 0.0
            255,0 0.0
            0,255 0.0
            255,255 0.0
            256,17 0.0
            128,128 1.0
            17,200 0.0
            200,17 0.270588
            64,64 0.87451
            100,30 0.45098
            30,100 0.0
            77,150 0.745098
            150,77 0.188235
            250,5 0.0
            5,250 0.0
            128,40 0.0
            40,128 0.0
            190,190 0.105882
            222,111 0.0
            111,222 0.729412
            """);
    }

    [CorpusFileFact("samples/mak/xfighter/hmap_1024.BMP")]
    public void LoadTerrain_of_the_xfighter_heightmap_8_bit_palette()
    {
        using var world = new World();
        var t = LoadCopy(world, "samples/mak/xfighter/hmap_1024.BMP");
        Assert.Equal(1024, t.Size);
        AssertSamples(t, """
            0,0 0.294118
            1023,0 0.333333
            0,1023 0.313726
            1023,1023 0.376471
            1024,77 0.0
            512,512 0.705882
            300,700 0.0
            700,300 0.00784314
            100,900 0.0862745
            900,100 0.180392
            256,256 0.0
            768,768 0.882353
            400,450 0.0
            450,400 0.0
            333,666 0.0
            666,333 0.0
            1000,512 0.580392
            512,1000 0.0
            123,456 0.0
            789,321 0.172549
            """);
    }

    // ---------------------------------------------------------------- hit tests (terrainrep.cpp collide)

    static readonly float[][] PickLines =
    [
        [1.5f, 5, 1.5f, 0, -10, 0], [2.25f, 5, 3.75f, 0, -10, 0], [5.5f, 5, 5.5f, 0, -10, 0], [4.1f, 5, 0.3f, 0, -10, 0],
        [6.7f, 5, 6.2f, 0.5f, -10, 0.2f], [-1, 2, 4, 10, -2.5f, 0.5f], [3, -1, 3, 0, 10, 0], [9, 5, 9, 0, -10, 0],
        [7.9f, 5, 1.1f, 0, -10, 0], [0.5f, 0.5f, 7.5f, 7, -0.3f, -7], [1.2f, 3, 1.3f, 0, -5, 0], [2.5f, 3, 5.6f, 0, -5, 0],
    ];

    /// <summary>The lines that run along an edge two triangles share (1: x = z in cell 1,1; 2: x + z = 6 in cell 2,3;
    /// 3: x = z in cell 5,5; 10: in the plane x + z = 8). Both triangles are hit at the same time, and which of the two
    /// is kept (and so the normal) depends on the last bits of the two times: real Blitz3D's x87 arithmetic and ours
    /// pick differently on the turned terrain, so only the point and the time are compared there. Line 10 runs along
    /// such edges all its length (the diagonals of the cells with x + z = 7): where it first meets the surface depends
    /// on whether rounding lets it slip between two triangles, so for it only whether it hits is compared. These
    /// exemptions apply to the turned, scaled and moved terrain, plus one on the unturned terrain: there lines 1, 2, 3
    /// are compared whole (normals included, so the order in which the tree tries the triangles, where an equal time
    /// replaces the earlier hit, is pinned), and line 10 by point and time. Line 10 meets the diagonal of cell (3,4)
    /// exactly; our float sweep finds the point outside the half (3,4),(4,4),(3,5) by rounding (its edge-plane
    /// distance is negative) and keeps the other half, normal (-0.0108, 0.919, 0.393), while real Blitz3D keeps the
    /// first, normal (-0.402137, 0.91558, 0): rounding decides, not the order.</summary>
    static readonly HashSet<int> OnSharedEdge = [1, 2, 3, 10];

    const int AlongEdges = 10;

    /// <summary>LinePick against the terrain (EntityPickMode t,2): what <c>World::traceRay</c> asks of it, a ray in
    /// world space against the terrain at its world transform. Prints hit, PickedX/Y/Z, PickedNX/NY/NZ, PickedTime.</summary>
    static void AssertPicks(Terrain t, string printed, bool tformLines)
    {
        var lines = printed.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal(PickLines.Length, lines.Length);
        var mismatches = new List<string?>();
        for (var i = 0; i < PickLines.Length; i++)
        {
            var p = PickLines[i];
            var o = new BVector(p[0], p[1], p[2]);
            var d = new BVector(p[3], p[4], p[5]);
            if (tformLines)
            {
                // TFormPoint x,y,z,t,0 and TFormVector dx,dy,dz,t,0
                o = BVector.FromNumerics(Entity.TFormPoint(o.ToNumerics(), t, null));
                d = BVector.FromNumerics(Entity.TFormVector(d.ToNumerics(), t, null));
            }
            var line = new BLine(o, d);
            var result = HitResult.None;
            var hit = t.TestHit(new HitQuery(line, 0, t.WorldTform), ref result);
            var parts = lines[i].Split(' ');
            if (parts[0] != (hit ? "1" : "0"))
            {
                mismatches.Add($"line {i + 1}: hit {hit}, expected {parts[0]}");
                continue;
            }
            if (!hit)
            {
                if (result.Time != 1) mismatches.Add($"line {i + 1}: missed but changed the time to {result.Time}");
                continue;
            }
            var tie = OnSharedEdge.Contains(i + 1) && (tformLines || i + 1 == AlongEdges);
            if (tformLines && i + 1 == AlongEdges) continue;
            var at = line * result.Time;
            string[] expected = tie ? [.. parts[1..4], parts[7]] : parts[1..];
            float[] actual = tie
                ? [at.X, at.Y, at.Z, result.Time]
                : [at.X, at.Y, at.Z, result.Normal.X, result.Normal.Y, result.Normal.Z, result.Time];
            mismatches.AddRange(expected.Select((e, n) => Mismatch(e, actual[n], $"line {i + 1}[{n}]")));
        }
        var all = mismatches.OfType<string>().ToList();
        Assert.True(all.Count == 0, string.Join("; ", all));
    }

    static Terrain PickTerrain(World world)
    {
        // t=CreateTerrain(8) : EntityPickMode t,2 : If gx>=4 Then ModifyTerrain t,gx,gz,((gx*37+gz*91) Mod 200)/255.0
        var t = world.CreateTerrain(8);
        for (var gz = 0; gz < 8; gz++)
            for (var gx = 4; gx < 8; gx++)
                t.SetHeight(gx, gz, (gx * 37 + gz * 91) % 200 / 255.0f);
        return t;
    }

    [Fact]
    public void Ray_hits_as_LinePick_on_Blitz3D()
    {
        using var world = new World();
        var t = PickTerrain(world);
        AssertPicks(t, """
            1 1.5 0.0 1.5 0.0 1.0 0.0 0.5
            1 2.25 0.0 3.75 0.0 1.0 0.0 0.5
            1 5.5 0.407843 5.5 -0.135399 0.933152 -0.333007 0.459216
            1 4.1 0.466667 0.3 -0.132248 0.911441 0.389596 0.453333
            1 6.94187 0.162665 6.29675 0.515774 0.806885 -0.287947 0.483733
            1 5.11752 0.470619 4.30588 -0.132248 0.911441 0.389596 0.611752
            0
            0
            1 7.9 0.0588231 1.1 0.50702 0.861934 0.0 0.494118
            1 3.81493 0.357931 4.18507 -0.402137 0.91558 0.0 0.473562
            1 1.2 0.0 1.3 0.0 1.0 0.0 0.6
            1 2.5 0.0 5.6 0.0 1.0 0.0 0.6
            """, tformLines: false);
    }

    [Fact]
    public void Ray_hits_after_realtime_and_deferred_height_changes()
    {
        // ModifyTerrain t,1,1,0.9,1 : ModifyTerrain t,6,2,0.1,1 : ModifyTerrain t,2,6,0.3,0
        using var world = new World();
        var t = PickTerrain(world);
        var warm = HitResult.None;
        t.TestHit(new HitQuery(new BLine(new BVector(1, 5, 1), new BVector(0, -10, 0)), 0, t.WorldTform), ref warm);
        t.SetHeight(1, 1, 0.9f, realtime: true);
        t.SetHeight(6, 2, 0.1f, realtime: true);
        t.SetHeight(2, 6, 0.3f);
        AssertPicks(t, """
            1 1.5 0.449019 1.5 0.0 0.744019 0.668158 0.455098
            1 2.25 0.0 3.75 0.0 1.0 0.0 0.5
            1 5.5 0.407843 5.5 -0.135399 0.933152 -0.333007 0.459216
            1 4.1 0.466667 0.3 -0.132248 0.911441 0.389596 0.453333
            1 6.94187 0.162665 6.29675 0.515774 0.806885 -0.287947 0.483733
            1 5.11752 0.470619 4.30588 -0.132248 0.911441 0.389596 0.611752
            0
            0
            1 7.9 0.0588231 1.1 0.50702 0.861934 0.0 0.494118
            1 3.81493 0.357931 4.18507 -0.402137 0.91558 0.0 0.473562
            1 1.2 0.628627 1.3 0.0 0.744019 0.668158 0.474275
            1 2.5 0.149019 5.6 0.285623 0.958342 0.0 0.570196
            """, tformLines: false);
    }

    [Fact]
    public void Ray_hits_a_moved_scaled_and_turned_terrain()
    {
        using var world = new World();
        var t = PickTerrain(world);
        t.SetHeight(1, 1, 0.9f, realtime: true);
        t.SetHeight(6, 2, 0.1f, realtime: true);
        t.SetHeight(2, 6, 0.3f);
        // PositionEntity t,-3,1,2 : ScaleEntity t,1.5,4,0.75 : TurnEntity t,0,25,0 ; lines through TFormPoint/TFormVector
        t.SetPosition(-3, 1, 2);
        t.SetScale(1.5f, 4, 0.75f);
        t.Turn(0, 25, 0);
        // Observed differences of the ~ values: line 5 time 0.483734, line 6 Y 2.88248 and time
        // 0.611752, line 11 time 0.474275 (each within 2e-6 relative); line 9 Y 1.23529 is 1.2352982 here (6.6e-6
        // relative, so ~~).
        AssertPicks(t, """
            1 -1.43625 2.79608 3.97049 -0.413697 0.204381 0.887177 0.455098
            1 -1.12983 1.0 5.97533 0.0 1.0 0.0 0.5
            1 2.73374 2.63138 9.22512 0.207679 0.457766 -0.864477 0.459216
            1 2.4787 2.86667 4.80302 -0.521625 0.396934 0.755215 0.453333
            1 4.44136 1.65066 10.6807 0.856219 0.364469 -0.366131 ~0.483734
            1 2.59227 ~2.88248 8.17098 -0.521625 0.396934 0.755216 ~0.611752
            0
            0
            1 7.39109 ~~1.23529 7.75573 0.764223 0.537557 0.356363 0.494118
            1 0.859741 2.43173 7.26311 -0.689259 0.649322 -0.321407 0.473562
            1 -1.7807 3.51451 3.64436 -0.413697 0.204381 0.887177 ~0.474275
            1 -1.37634 1.59608 7.39131 0.563901 0.782862 0.262951 0.570196
            """, tformLines: true);
    }

    [Fact]
    public void Realtime_changes_inside_the_grid_hit_as_a_rebuilt_tree_does()
    {
        // terrainrep.cpp setHeight with realtime: only the triangles of the tree holding the point are recomputed,
        // which are all those whose error can change, so rays hit as after a full rebuild.
        using var world = new World();
        var live = world.CreateTerrain(16);
        var rebuilt = world.CreateTerrain(16);
        var random = new Random(11);
        var warm = HitResult.None;
        var down = new HitQuery(new BLine(new BVector(3, 5, 3), new BVector(0, -10, 0)), 0, live.WorldTform);
        live.TestHit(down, ref warm);
        for (var n = 0; n < 60; n++)
        {
            int x = random.Next(1, 16), z = random.Next(1, 16);
            var h = random.Next(256) / 255.0f;
            live.SetHeight(x, z, h, realtime: true);
            rebuilt.SetHeight(x, z, h);
        }
        for (var n = 0; n < 200; n++)
        {
            var o = new BVector(random.NextSingle() * 16, 2, random.NextSingle() * 16);
            var d = new BVector(random.NextSingle() - 0.5f, -4, random.NextSingle() - 0.5f);
            var query = new HitQuery(new BLine(o, d), 0, live.WorldTform);
            HitResult a = HitResult.None, b = HitResult.None;
            Assert.Equal(live.TestHit(query, ref a), rebuilt.TestHit(query, ref b));
            Assert.Equal(b.Time, a.Time);
            Assert.Equal(b.Normal, a.Normal);
        }
    }

    [Fact]
    public void A_hit_further_than_the_current_one_is_not_taken()
    {
        using var world = new World();
        var t = PickTerrain(world);
        var line = new BLine(new BVector(1.5f, 5, 1.5f), new BVector(0, -10, 0));   // hits at time 0.5
        var nearer = new HitResult { Time = 0.25f, Normal = new BVector(1, 0, 0), Index = 7 };
        Assert.False(t.TestHit(new HitQuery(line, 0, t.WorldTform), ref nearer));
        Assert.Equal(0.25f, nearer.Time);
        Assert.Equal(7, nearer.Index);
    }

    /// <summary>Records the triangles the terrain hands to the sweep (in world space) and hits none.</summary>
    sealed class RecordingSweep : ITriangleSweep
    {
        public readonly List<(BVector V0, BVector V1, BVector V2, float Radius)> Triangles = [];

        public bool TriangleCollide(in BLine line, float radius, BVector v0, BVector v1, BVector v2, ref HitResult result)
        {
            Triangles.Add((v0, v1, v2, radius));
            return false;
        }
    }

    [Fact]
    public void A_sphere_is_tested_against_the_cells_its_swept_box_covers_split_along_Blitz3Ds_diagonals()
    {
        // terrainrep.cpp collide: the bintree of triangles walked down to the cells (two triangles each) whose box,
        // from 0 to the subtree's highest point, overlaps the swept sphere's box in terrain space.
        using var world = new World();
        var t = world.CreateTerrain(8);
        var random = new Random(5);
        for (var z = 0; z < 8; z++)
            for (var x = 0; x < 8; x++)
                t.SetHeight(x, z, random.Next(256) / 255.0f);
        var sweep = new RecordingSweep();

        // A sphere of radius 0.25 dropping onto cell (2,5): its box spans x 2.25..2.75, z 5.25..5.75.
        var line = new BLine(new BVector(2.5f, 3, 5.5f), new BVector(0, -3, 0));
        var result = HitResult.None;
        Assert.False(t.HitTest(new HitQuery(line, 0.25f, t.WorldTform), ref result, sweep));
        Assert.Equal(2, sweep.Triangles.Count);
        foreach (var (v0, v1, v2, radius) in sweep.Triangles)
        {
            Assert.Equal(0.25f, radius);
            AssertCellHalf(t, v0, v1, v2, 2, 5);
        }

        // A sphere whose box covers everything: every cell, both halves, each once.
        sweep.Triangles.Clear();
        line = new BLine(new BVector(4, 3, 4), new BVector(0, -3, 0));
        Assert.False(t.HitTest(new HitQuery(line, 10, t.WorldTform), ref result, sweep));
        Assert.Equal(128, sweep.Triangles.Count);
        var cells = new HashSet<(int, int, float)>();
        foreach (var (v0, v1, v2, _) in sweep.Triangles)
        {
            var x = (int)MathF.Min(v0.X, MathF.Min(v1.X, v2.X));
            var z = (int)MathF.Min(v0.Z, MathF.Min(v1.Z, v2.Z));
            AssertCellHalf(t, v0, v1, v2, x, z);
            Assert.True(cells.Add((x, z, v0.X + v1.X + v2.X)), $"cell {x},{z} tested twice");
        }

        // A sphere beside the terrain: nothing to test.
        sweep.Triangles.Clear();
        line = new BLine(new BVector(-3, 3, 4), new BVector(0, -3, 0));
        Assert.False(t.HitTest(new HitQuery(line, 1, t.WorldTform), ref result, sweep));
        Assert.Empty(sweep.Triangles);
    }

    /// <summary>The triangle is half of cell (x,z), cut along (x,z)-(x+1,z+1) when x+z is even and along
    /// (x+1,z)-(x,z+1) when odd (the bintree's pattern), at the cell's grid heights, wound so its normal faces
    /// up.</summary>
    static void AssertCellHalf(Terrain t, BVector v0, BVector v1, BVector v2, int x, int z)
    {
        BVector[] vs = [v0, v1, v2];
        foreach (var v in vs)
        {
            Assert.True(v.X == x || v.X == x + 1, $"{v} not in cell {x},{z}");
            Assert.True(v.Z == z || v.Z == z + 1, $"{v} not in cell {x},{z}");
            Assert.Equal(t.GetHeight((int)v.X, (int)v.Z), v.Y);
        }
        var even = (x + z) % 2 == 0;
        // the two corners off the diagonal: exactly one of them is in the triangle
        (int, int) a = even ? (x + 1, z) : (x, z), b = even ? (x, z + 1) : (x + 1, z + 1);
        var hasA = vs.Any(v => v.X == a.Item1 && v.Z == a.Item2);
        var hasB = vs.Any(v => v.X == b.Item1 && v.Z == b.Item2);
        Assert.True(hasA ^ hasB, $"cell {x},{z}: triangle {v0} {v1} {v2} does not follow the diagonal");
        Assert.True((v1 - v0).Cross(v2 - v0).Y > 0, "triangle faces down");
    }

    [Fact]
    public void A_flat_terrain_is_tested_as_its_two_big_triangles()
    {
        // errors[] are 0 for a flat subtree, so terrainrep.cpp stops at the two root triangles.
        using var world = new World();
        var t = world.CreateTerrain(8);
        var sweep = new RecordingSweep();
        var result = HitResult.None;
        t.HitTest(new HitQuery(new BLine(new BVector(2.5f, 3, 5.5f), new BVector(0, -3, 0)), 0.25f, t.WorldTform), ref result, sweep);
        Assert.Equal(2, sweep.Triangles.Count);
        Assert.Contains(sweep.Triangles, tri => tri.V0.Equals(new BVector(8, 0, 0)) && tri.V1.Equals(new BVector(0, 0, 0)) && tri.V2.Equals(new BVector(8, 0, 8)));
        Assert.Contains(sweep.Triangles, tri => tri.V0.Equals(new BVector(0, 0, 8)) && tri.V1.Equals(new BVector(8, 0, 8)) && tri.V2.Equals(new BVector(0, 0, 0)));
    }

    [Fact]
    public void A_sphere_dropped_on_a_slope_hits_its_face()
    {
        // Hand values. Heights x*32/255 along x (a plane, except where x = 8 wraps to column 0), the terrain scaled
        // (2,4,2): the world surface is Y = k X with k = 64/255. A sphere of radius 0.5 dropping from (5,6,6.5) by 6
        // touches the plane moved out by 0.5 along its normal (-k,1,0)/sqrt(1+k*k) where 6 - 6t - 5k = 0.5
        // sqrt(1+k*k).
        using var world = new World();
        var t = world.CreateTerrain(8);
        for (var z = 0; z <= 8; z++)
            for (var x = 0; x < 8; x++)
                t.SetHeight(x, z, x * 32 / 255.0f);
        t.SetScale(2, 4, 2);
        var line = new BLine(new BVector(5, 6, 6.5f), new BVector(0, -6, 0));
        var result = HitResult.None;
        Assert.True(t.TestHit(new HitQuery(line, 0.5f, t.WorldTform), ref result));
        var k = 64 / 255.0;
        var len = Math.Sqrt(1 + k * k);
        Assert.Equal((6 - 5 * k - 0.5 * len) / 6, result.Time, 5);
        Assert.Equal(-k / len, result.Normal.X, 5);
        Assert.Equal(1 / len, result.Normal.Y, 5);
        Assert.Equal(0, result.Normal.Z, 5);
        Assert.Null(result.Surface);

        // Dropping only by 1 does not reach it.
        result = HitResult.None;
        Assert.False(t.TestHit(new HitQuery(new BLine(new BVector(5, 6, 6.5f), new BVector(0, -1, 0)), 0.5f, t.WorldTform), ref result));
        Assert.Equal(1f, result.Time);
    }

    [Fact]
    public void A_sphere_touching_only_the_terrains_edge_hits_the_edge()
    {
        // Hand values. A flat terrain (y = 0, x and z 0..8). A sphere of radius 0.5 dropping from (-0.3, 2, 4) by 2,
        // beside the terrain: it never meets a face, only the edge x = 0, y = 0 (a side of the root triangle
        // (0,0,8),(0,0,0),(8,0,8)). It touches when its centre is 0.5 from the edge: 0.3^2 + y^2 = 0.25, y = 0.4,
        // at time (2 - 0.4) / 2 = 0.8, normal from the edge to the centre (-0.3, 0.4, 0) / 0.5.
        using var world = new World();
        var t = world.CreateTerrain(8);
        var line = new BLine(new BVector(-0.3f, 2, 4), new BVector(0, -2, 0));
        var result = HitResult.None;
        Assert.True(t.TestHit(new HitQuery(line, 0.5f, t.WorldTform), ref result));
        Assert.Equal(0.8f, result.Time, 5);
        Assert.Equal(-0.6f, result.Normal.X, 5);
        Assert.Equal(0.8f, result.Normal.Y, 5);
        Assert.Equal(0f, result.Normal.Z, 5);

        // 0.6 beside the terrain it misses.
        result = HitResult.None;
        Assert.False(t.TestHit(new HitQuery(new BLine(new BVector(-0.6f, 2, 4), new BVector(0, -2, 0)), 0.5f, t.WorldTform), ref result));
        Assert.Equal(1f, result.Time);
    }

    [Fact]
    public void A_sphere_touching_only_the_terrains_corner_hits_the_corner()
    {
        // Hand values. A flat terrain; a sphere of radius 0.5 dropping from (-0.24, 2, -0.32) by 2, beyond the corner
        // (0,0,0): 0.24^2 + 0.32^2 = 0.16, so it touches the corner when y^2 = 0.25 - 0.16, y = 0.3, at time
        // (2 - 0.3) / 2 = 0.85, normal (-0.24, 0.3, -0.32) / 0.5. Both root triangles hold the corner and agree.
        using var world = new World();
        var t = world.CreateTerrain(8);
        var line = new BLine(new BVector(-0.24f, 2, -0.32f), new BVector(0, -2, 0));
        var result = HitResult.None;
        Assert.True(t.TestHit(new HitQuery(line, 0.5f, t.WorldTform), ref result));
        Assert.Equal(0.85f, result.Time, 5);
        Assert.Equal(-0.48f, result.Normal.X, 5);
        Assert.Equal(0.6f, result.Normal.Y, 5);
        Assert.Equal(-0.64f, result.Normal.Z, 5);
    }

    [Fact]
    public void A_sphere_on_a_ridge_touches_the_ridge_line_between_two_faces()
    {
        // Hand values. Heights 0 except the row x = 4 (0.5): two slopes meeting in a ridge along x = 4, y = 0.5 (in
        // every cell the ridge line is a cell side, not a diagonal). A sphere of radius 0.5 dropping straight onto the
        // ridge from (4, 3, 2.5) touches the ridge line first, at centre y = 1: time (3 - 1) / 2.5 = 0.8, normal up.
        // Each face alone would be met later (its plane moved out by 0.5 lies above the ridge only beyond it).
        using var world = new World();
        var t = world.CreateTerrain(8);
        for (var z = 0; z <= 8; z++) t.SetHeight(4, z, 0.5f);
        var h = t.GetHeight(4, 0);   // 0.498039 (one byte)
        var line = new BLine(new BVector(4, 3, 2.5f), new BVector(0, -2.5f, 0));
        var result = HitResult.None;
        Assert.True(t.TestHit(new HitQuery(line, 0.5f, t.WorldTform), ref result));
        Assert.Equal((3 - (h + 0.5f)) / 2.5f, result.Time, 5);
        Assert.Equal(0f, result.Normal.X, 4);
        Assert.Equal(1f, result.Normal.Y, 4);
        Assert.Equal(0f, result.Normal.Z, 4);
    }

    /// <summary>The program behind <see cref="A_sphere_dropped_on_a_slope_collides_as_on_Blitz3D"/>.</summary>
    const string SlopeDropProgram = """
        Graphics3D 320,240,0,2
        t=CreateTerrain(8)
        For gz=0 To 8 : For gx=0 To 8 : ModifyTerrain t,gx,gz,gx/10.0 : Next : Next
        ScaleEntity t,2,4,2
        EntityType t,2
        For r=1 To 3
        Collisions 1,2,2,r
        s=CreatePivot() : EntityType s,1 : EntityRadius s,0.5
        PositionEntity s,5,6,6
        For f=1 To 8
        TranslateEntity s,0,-1,0
        UpdateWorld
        Print r+" "+f+" "+EntityX(s)+" "+EntityY(s)+" "+EntityZ(s)+" "+CountCollisions(s)
        If CountCollisions(s) Then Print "  "+CollisionX(s,1)+" "+CollisionY(s,1)+" "+CollisionZ(s,1)+" "+CollisionNX(s,1)+" "+CollisionNY(s,1)+" "+CollisionNZ(s,1)+" "+CollisionTime(s,1)
        Next
        FreeEntity s
        ClearCollisions
        Next
        End
        """;

    /// <summary>What <see cref="SlopeDropProgram"/> printed (confirmed on Blitz3D 1.98). Per response r and frame f:
    /// "r f EntityX EntityY EntityZ CountCollisions", then, when there is one, the first collision's
    /// "X Y Z NX NY NZ Time" on its own line.</summary>
    const string SlopeDropPrinted = """
        1 1 5.0 5.0 6.0 0
        1 2 5.0 4.0 6.0 0
        1 3 5.0 3.0 6.0 0
        1 4 5.0 2.0 6.0 0
        1 5 5.0 1.50662 6.0 1
          5.09621 1.01494 6.0 -0.192414 0.981314 0.0 ~0.494401
        1 6 5.0 1.50662 6.0 1
          5.09621 1.01494 6.0 -0.192414 0.981314 0.0 ~a0.00101909
        1 7 5.0 1.50662 6.0 1
          5.09621 1.01494 6.0 -0.192414 0.981314 0.0 ~a0.00101885
        1 8 5.0 1.50662 6.0 1
          5.09621 1.01494 6.0 -0.192414 0.981314 0.0 ~a0.00101885
        2 1 5.0 5.0 6.0 0
        2 2 5.0 4.0 6.0 0
        2 3 5.0 3.0 6.0 0
        2 4 5.0 2.0 6.0 0
        2 5 4.90434 1.48786 6.0 1
          5.09621 1.01494 6.0 -0.192414 0.981314 0.0 ~0.494401
        2 6 4.71552 1.45084 6.0 1
          5.00055 0.996186 6.0 -0.192414 0.981314 0.0 ~a0.00101903
        2 7 4.5267 1.41382 6.0 1
          4.81173 0.959163 6.0 -0.192414 0.981314 0.0 0.00101885
        2 8 4.33788 1.37679 6.0 1
          4.62291 0.922139 6.0 -0.192414 0.981314 0.0 0.00101891
        3 1 5.0 5.0 6.0 0
        3 2 5.0 4.0 6.0 0
        3 3 5.0 3.0 6.0 0
        3 4 5.0 2.0 6.0 0
        3 5 5.0 1.50662 6.0 1
          5.09621 1.01494 6.0 -0.192414 0.981314 0.0 ~0.494401
        3 6 5.0 1.50662 6.0 1
          5.09621 1.01494 6.0 -0.192414 0.981314 0.0 ~a0.00101909
        3 7 5.0 1.50662 6.0 1
          5.09621 1.01494 6.0 -0.192414 0.981314 0.0 ~a0.00101885
        3 8 5.0 1.50662 6.0 1
          5.09621 1.01494 6.0 -0.192414 0.981314 0.0 ~a0.00101885
        """;

    /// <summary>
    /// <see cref="SlopeDropProgram"/> through the scene layer: a terrain sloping along x (heights gx/10, column 8
    /// wrapping to column 0), scaled (2,4,2); a radius-0.5 sphere dropped from (5,6,6) by 1 a frame for 8 frames,
    /// under each response, through the collide loop. Positions and normals match exactly; the first hit's time
    /// (0.4944004 against 0.494401) is <c>~</c>, and the resting times near 0.001 differ by up to 3e-7 (the resting
    /// height's last bit over a move of 1): <c>~a</c>.
    /// </summary>
    [Fact]
    public void A_sphere_dropped_on_a_slope_collides_as_on_Blitz3D()
    {
        using var world = new World();
        var t = world.CreateTerrain(8);
        for (var gz = 0; gz <= 8; gz++)
            for (var gx = 0; gx <= 8; gx++)
                t.SetHeight(gx, gz, gx / 10.0f);
        t.SetScale(2, 4, 2);
        t.CollisionType = 2;
        var printed = new List<(string Line, float[] Values)>();
        for (var r = 1; r <= 3; r++)
        {
            world.Collisions(1, 2, 2, r);
            var s = world.CreatePivot();
            s.CollisionType = 1;
            s.SetRadius(0.5f);
            s.SetPosition(5, 6, 6);
            for (var f = 1; f <= 8; f++)
            {
                s.Translate(0, -1, 0);
                world.Update();
                var p = s.GetPosition(true);
                printed.Add(($"{r} {f}", [p.X, p.Y, p.Z, s.Collisions.Count]));
                if (s.Collisions.Count > 0)
                {
                    var c = s.Collisions[0];
                    printed.Add(("", [c.Position.X, c.Position.Y, c.Position.Z, c.Normal.X, c.Normal.Y, c.Normal.Z, c.Time]));
                }
            }
            s.Free();
            world.ClearCollisions();
        }
        var expected = SlopeDropPrinted.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal(expected.Length, printed.Count);
        var wrong = new List<string>();
        for (var i = 0; i < expected.Length; i++)
        {
            var parts = expected[i].Split(' ');
            var values = parts.Length == 6 ? parts[2..] : parts;
            Assert.Equal(values.Length, printed[i].Values.Length);
            for (var n = 0; n < values.Length; n++)
                if (Mismatch(values[n], printed[i].Values[n], $"line {i + 1}[{n}]") is { } m) wrong.Add(m);
        }
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }
}
