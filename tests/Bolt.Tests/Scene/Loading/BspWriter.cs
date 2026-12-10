using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// Writes Quake 3 <c>.bsp</c> files as Blitz3D's q3bsprep.cpp reads them (test only): the header (magic <c>IBSP</c>,
/// version 46, 17 directory entries of offset and length), then every lump in directory order, each starting on a
/// four-byte boundary. Everything is in Quake coordinates and little-endian.
/// </summary>
/// <remarks>
/// <para>The tree is generated from <see cref="Leaves"/>: node k has leaf k as its front child and node k+1 as its back
/// child, the last node has the last leaf as its back child. With fewer than two leaves, empty leaves (cluster -1) are
/// added so the one node has two leaf children. Every node's plane is the same plane far below everything (normal +z,
/// distance <see cref="PlaneBelow"/>), so every point is in front of every node; every node and leaf box is the box
/// around all vertices, grown by one unit, so Blitz3D's frustum test of the tree never drops anything.</para>
/// <para>The visibility lump has one vector per cluster (the largest leaf cluster plus one) with every bit set, so
/// every cluster sees every other.</para>
/// <para>To break a file: change the lists, <see cref="SetLump"/> to write another directory entry, or
/// <see cref="Patch"/> to change the built bytes.</para>
/// </remarks>
public sealed class BspWriter
{
    // ---------------------------------------------------------------- the format (q3bsprep.cpp's structs)

    public const int LumpEntities = 0, LumpTextures = 1, LumpPlanes = 2, LumpNodes = 3, LumpLeaves = 4,
        LumpLeafFaces = 5, LumpLeafBrushes = 6, LumpModels = 7, LumpBrushes = 8, LumpBrushSides = 9,
        LumpVertices = 10, LumpMeshVertices = 11, LumpEffects = 12, LumpFaces = 13, LumpLightmaps = 14,
        LumpLightVolumes = 15, LumpVisibility = 16;
    public const int LumpCount = 17;
    public const int HeaderSize = 8 + LumpCount * 8;
    public const int TextureSize = 72, TextureNameSize = 64, PlaneSize = 16, NodeSize = 36, LeafSize = 48,
        VertexSize = 44, FaceSize = 104;
    public const int LightmapSide = 128;
    public const int LightmapBytes = LightmapSide * LightmapSide * 3;
    public const int Version = 46;

    /// <summary>Face types (<c>q3_face.type</c>).</summary>
    public const int TypePolygon = 1, TypePatch = 2, TypeMesh = 3, TypeBillboard = 4;

    /// <summary>Texture <c>contents</c> bit: solid.</summary>
    public const int ContentsSolid = 1;

    /// <summary>Texture <c>flags</c> bits Blitz3D does not draw.</summary>
    public const int FlagSky = 0x4, FlagNoDraw = 0x80;

    /// <summary>Distance of every node's plane (normal +z): far below any test geometry.</summary>
    public const float PlaneBelow = -100000;

    static readonly byte[] MagicBytes = "IBSP"u8.ToArray();

    // ---------------------------------------------------------------- records

    /// <summary>A <c>q3_vertex</c>: position, texture uv (<c>tex_coords[0..1]</c>), lightmap uv
    /// (<c>tex_coords[2..3]</c>), normal and four colour bytes.</summary>
    public readonly record struct Vertex(Vector3 Position, Vector2 TextureUv, Vector2 LightmapUv, Vector3 Normal,
        byte R, byte G, byte B, byte A);

    /// <summary>The fields of a <c>q3_face</c> Blitz3D reads; the rest are written as zero.</summary>
    public readonly record struct Face(int Texture, int Type, int Vertex, int VertexCount, int MeshVertex,
        int MeshVertexCount, int Lightmap, int PatchWidth = 0, int PatchHeight = 0);

    public List<(string name, int flags, int contents)> Textures { get; } = [];
    public List<Vertex> Vertices { get; } = [];
    public List<int> MeshVertices { get; } = [];
    public List<Face> Faces { get; } = [];
    public List<(int cluster, int[] faces)> Leaves { get; } = [];

    /// <summary>Lightmaps of <see cref="LightmapBytes"/> each: 128x128 RGB texels, rows first.</summary>
    public List<byte[]> Lightmaps { get; } = [];

    /// <summary>Applied to the bytes <see cref="Build"/> made, last.</summary>
    public Action<byte[]>? Patch { get; set; }

    readonly Dictionary<int, (int offset, int length)> _lumpOverrides = [];

    /// <summary>Writes <paramref name="offset"/> and <paramref name="length"/> in lump <paramref name="lump"/>'s
    /// directory entry instead of the real ones (the lump's bytes are still written).</summary>
    public BspWriter SetLump(int lump, int offset, int length)
    {
        _lumpOverrides[lump] = (offset, length);
        return this;
    }

    /// <summary>Adds a polygon face (type 1) of four corners in Quake coordinates as two triangles (a, b, c) and
    /// (a, c, d): four vertices, six mesh vertices. Texture and lightmap uv run (0,0), (1,0), (1,1), (0,1) around the
    /// corners. Returns the face's index.</summary>
    public int AddQuad(int texture, int lightmap, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
        Vector3? normal = null, (byte r, byte g, byte b)? colour = null)
    {
        var n = normal ?? Vector3.UnitZ;
        var (r, g, bl) = colour ?? ((byte)255, (byte)255, (byte)255);
        Vector2[] uv = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)];
        var first = Vertices.Count;
        Vector3[] corners = [a, b, c, d];
        for (var k = 0; k < 4; k++)
            Vertices.Add(new Vertex(corners[k], uv[k], uv[k], n, r, g, bl, 255));
        var firstMesh = MeshVertices.Count;
        MeshVertices.AddRange([0, 1, 2, 0, 2, 3]);
        Faces.Add(new Face(texture, TypePolygon, first, 4, firstMesh, 6, lightmap));
        return Faces.Count - 1;
    }

    /// <summary>Adds a patch face (type 2) of <paramref name="width"/> x <paramref name="height"/> control points,
    /// rows of <paramref name="width"/>, in Quake coordinates: the control points become consecutive vertices, no mesh
    /// vertices. Sizes are written as given (even ones too), so a test can make a bad patch. Returns the face's
    /// index.</summary>
    public int AddPatch(int texture, int lightmap, int width, int height, Vertex[] control)
    {
        if (control.Length != width * height)
            throw new ArgumentException($"a {width}x{height} patch has {width * height} control points", nameof(control));
        var first = Vertices.Count;
        Vertices.AddRange(control);
        Faces.Add(new Face(texture, TypePatch, first, control.Length, 0, 0, lightmap, width, height));
        return Faces.Count - 1;
    }

    /// <summary>
    /// The standard test level: a closed box room 256 Quake units a side around the origin, seen from inside. Faces in
    /// order: the four walls (texture 0 <c>wall</c>), then the floor and the ceiling (texture 1 <c>floor</c>); both
    /// textures solid (contents 1), flags 0. Every face uses lightmap 0 (one lightmap, a gradient). Normals point into
    /// the room; each face has its own vertex colour. One leaf, cluster 0, lists the six faces in order.
    /// </summary>
    /// <remarks>Corners are chosen in Bolt coordinates (Blitz3D's: x right, y up, z forward, a triangle's front is the
    /// side its corners run clockwise when seen from) so that every triangle faces into the room, then written in
    /// Quake coordinates: Bolt (x, y, z) is Quake (z, -x, y).</remarks>
    public static BspWriter Room()
    {
        const float h = 128;
        var w = new BspWriter();
        w.Textures.Add(("wall", 0, ContentsSolid));
        w.Textures.Add(("floor", 0, ContentsSolid));

        // (inward normal, the face's "right" and "up" when seen from inside), in Bolt coordinates
        (Vector3 inward, Vector3 right, Vector3 up, int texture, (byte, byte, byte) colour)[] sides =
        [
            (-Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY, 0, (255, 64, 64)),   // wall at +z (in front)
            (Vector3.UnitZ, -Vector3.UnitX, Vector3.UnitY, 0, (64, 255, 64)),   // wall at -z (behind)
            (-Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY, 0, (64, 64, 255)),  // wall at +x (right)
            (Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY, 0, (255, 255, 64)),   // wall at -x (left)
            (Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ, 1, (64, 255, 255)),   // floor
            (-Vector3.UnitY, Vector3.UnitX, -Vector3.UnitZ, 1, (255, 64, 255)), // ceiling
        ];
        var faces = new List<int>();
        foreach (var (inward, right, up, texture, colour) in sides)
        {
            var centre = -inward * h;
            // clockwise seen from inside: bottom left, top left, top right, bottom right
            var a = centre + (-right - up) * h;
            var b = centre + (-right + up) * h;
            var c = centre + (right + up) * h;
            var d = centre + (right - up) * h;
            faces.Add(w.AddQuad(texture, 0, ToQuake(a), ToQuake(b), ToQuake(c), ToQuake(d), ToQuake(inward), colour));
        }
        w.Leaves.Add((0, [.. faces]));

        var lightmap = new byte[LightmapBytes];
        for (var y = 0; y < LightmapSide; y++)
            for (var x = 0; x < LightmapSide; x++)
            {
                var at = (y * LightmapSide + x) * 3;
                lightmap[at] = (byte)(64 + x);
                lightmap[at + 1] = (byte)(64 + y);
                lightmap[at + 2] = 128;
            }
        w.Lightmaps.Add(lightmap);
        return w;
    }

    /// <summary>The side of the gallery's generated textures (<see cref="GalleryTexel"/>).</summary>
    public const int GalleryTextureSide = 64;

    /// <summary>
    /// The picture level: <see cref="Room"/> (textures <c>wall</c> and <c>floor</c>, which the picture programs find as
    /// <c>wall.png</c> and <c>floor.png</c> made from <see cref="GalleryTexel"/>) with a second lightmap and an arch.
    /// Faces in order: the room's six, then the arch. The front wall (face 0) and the arch use lightmap 1, a gradient
    /// from blue to orange with four coloured squares; the other walls, the floor and the ceiling keep the room's
    /// lightmap 0. The arch is a 3x3 patch (texture <c>floor</c>, a checkerboard) standing on the floor across the room
    /// between x = -96 and 96, its peak at y = 61, from z = 40 to 120; it faces down and inwards, so it is seen from
    /// below and in front. Its vertex colours (orange, purple, teal by column) differ from both lightmaps, as do the
    /// room's, so lightmaps on and off look plainly different.
    /// </summary>
    public static BspWriter Gallery()
    {
        var w = Room();
        w.Faces[0] = w.Faces[0] with { Lightmap = 1 };

        // columns follow the arch's curve (left foot, the control point above the peak, right foot); rows go from the
        // back (z = 120) to the front (z = 40), so the patch's triangles face down and inwards (see Patch faces in
        // q3bsprep.cpp: (n, n+w, n+1) and (n+w+1, n+1, n+w))
        (float x, float y, Vector3 inward, (byte, byte, byte) colour)[] columns =
        [
            (-96, -128, Vector3.Normalize(new Vector3(378, -96, 0)), (255, 128, 0)),
            (0, 250, -Vector3.UnitY, (128, 0, 255)),
            (96, -128, Vector3.Normalize(new Vector3(-378, -96, 0)), (0, 200, 128)),
        ];
        float[] rows = [120, 80, 40];
        var control = new Vertex[9];
        for (var r = 0; r < 3; r++)
            for (var c = 0; c < 3; c++)
            {
                var (x, y, inward, (red, green, blue)) = columns[c];
                control[r * 3 + c] = new Vertex(ToQuake(new Vector3(x, y, rows[r])), new Vector2(c, r * 0.5f),
                    new Vector2(c * 0.5f, r * 0.5f), ToQuake(inward), red, green, blue, 255);
            }
        var arch = w.AddPatch(1, 1, 3, 3, control);
        w.Leaves[0] = (0, [.. w.Leaves[0].faces, arch]);

        var lightmap = new byte[LightmapBytes];
        (int x, int y, byte r, byte g, byte b)[] squares =
            [(16, 16, 230, 40, 40), (88, 16, 40, 220, 60), (16, 88, 240, 220, 40), (88, 88, 230, 230, 230)];
        const int squareSide = 24;
        for (var y = 0; y < LightmapSide; y++)
            for (var x = 0; x < LightmapSide; x++)
            {
                var at = (y * LightmapSide + x) * 3;
                (lightmap[at], lightmap[at + 1], lightmap[at + 2]) = ((byte)(40 + x), (byte)(40 + x / 2), (byte)(170 - x));
                foreach (var (sx, sy, r, g, b) in squares)
                    if (x >= sx && x < sx + squareSide && y >= sy && y < sy + squareSide)
                        (lightmap[at], lightmap[at + 1], lightmap[at + 2]) = (r, g, b);
            }
        w.Lightmaps.Add(lightmap);
        return w;
    }

    /// <summary>The gallery's textures, <see cref="GalleryTextureSide"/> pixels a side, as (red, green, blue) at
    /// (<paramref name="x"/>, <paramref name="y"/>), y = 0 the top row: <c>wall</c> is brick-like (rows of 32x16 bricks
    /// in three shades, every other row shifted by half a brick, with 2-pixel mortar), <c>floor</c> a checkerboard of
    /// 8-pixel squares.</summary>
    public static (byte R, byte G, byte B) GalleryTexel(string texture, int x, int y)
    {
        const int brickWidth = 32, brickHeight = 16, mortar = 2, square = 8;
        switch (texture)
        {
            case "wall":
                var row = y / brickHeight;
                var shifted = x + (row % 2) * brickWidth / 2;
                if (y % brickHeight < mortar || shifted % brickWidth < mortar)
                    return (200, 196, 180);
                return ((row + shifted / brickWidth) % 3) switch
                {
                    0 => (170, 72, 50),
                    1 => (150, 60, 44),
                    _ => (186, 90, 60),
                };
            case "floor":
                return (x / square + y / square) % 2 == 0 ? ((byte)230, (byte)230, (byte)220) : ((byte)60, (byte)64, (byte)90);
            default:
                throw new ArgumentException($"the gallery has no texture {texture}", nameof(texture));
        }
    }

    /// <summary>Bolt (x, y, z) to Quake: the inverse of the reader's Quake (x, y, z) to Bolt (-y, z, x).</summary>
    public static Vector3 ToQuake(Vector3 bolt) => new(bolt.Z, -bolt.X, bolt.Y);

    // ---------------------------------------------------------------- building

    public byte[] Build()
    {
        var leaves = new List<(int cluster, int[] faces)>(Leaves);
        while (leaves.Count < 2) leaves.Add((-1, []));
        var nodeCount = leaves.Count - 1;

        // the box around everything, as whole units (q3_node and q3_leaf boxes are ints)
        var min = new Vector3(-1);
        var max = new Vector3(1);
        if (Vertices.Count > 0)
        {
            min = new Vector3(float.MaxValue);
            max = new Vector3(float.MinValue);
            foreach (var v in Vertices)
            {
                min = Vector3.Min(min, v.Position);
                max = Vector3.Max(max, v.Position);
            }
        }
        int[] boxMin = [Floor(min.X) - 1, Floor(min.Y) - 1, Floor(min.Z) - 1];
        int[] boxMax = [Ceiling(max.X) + 1, Ceiling(max.Y) + 1, Ceiling(max.Z) + 1];

        var lumps = new Lump[LumpCount];
        for (var k = 0; k < LumpCount; k++) lumps[k] = new Lump();

        lumps[LumpEntities].Bytes(Encoding.ASCII.GetBytes("{\n\"classname\" \"worldspawn\"\n}\n\0"));

        foreach (var (name, flags, contents) in Textures)
        {
            var nameBytes = new byte[TextureNameSize];
            Encoding.ASCII.GetBytes(name).AsSpan(0, Math.Min(name.Length, TextureNameSize - 1)).CopyTo(nameBytes);
            lumps[LumpTextures].Bytes(nameBytes).Int(flags, contents);
        }

        lumps[LumpPlanes].Float(0, 0, 1, PlaneBelow);

        for (var k = 0; k < nodeCount; k++)
        {
            var back = k + 1 < nodeCount ? k + 1 : -(k + 1) - 1;
            lumps[LumpNodes].Int(0, -k - 1, back).Int(boxMin).Int(boxMax);
        }

        var leafFace = 0;
        foreach (var (cluster, faces) in leaves)
        {
            lumps[LumpLeaves].Int(cluster, 0).Int(boxMin).Int(boxMax).Int(leafFace, faces.Length, 0, 0);
            lumps[LumpLeafFaces].Int(faces);
            leafFace += faces.Length;
        }

        foreach (var v in Vertices)
            lumps[LumpVertices]
                .Float(v.Position.X, v.Position.Y, v.Position.Z, v.TextureUv.X, v.TextureUv.Y, v.LightmapUv.X,
                    v.LightmapUv.Y, v.Normal.X, v.Normal.Y, v.Normal.Z)
                .Bytes([v.R, v.G, v.B, v.A]);

        lumps[LumpMeshVertices].Int([.. MeshVertices]);

        foreach (var f in Faces)
            lumps[LumpFaces]
                .Int(f.Texture, -1, f.Type, f.Vertex, f.VertexCount, f.MeshVertex, f.MeshVertexCount, f.Lightmap)
                .Int(0, 0, 0, 0) // lm_start, lm_size
                .Float(0, 0, 0, 0, 0, 0, 0, 0, 0) // lm_origin, lm_vecs
                .Float(0, 0, 1) // normal
                .Int(f.PatchWidth, f.PatchHeight);

        foreach (var lightmap in Lightmaps)
        {
            if (lightmap.Length != LightmapBytes)
                throw new InvalidOperationException($"a lightmap has {LightmapBytes} bytes");
            lumps[LumpLightmaps].Bytes(lightmap);
        }

        var clusters = 0;
        foreach (var (cluster, _) in leaves) clusters = Math.Max(clusters, cluster + 1);
        var vectorSize = (clusters + 7) / 8;
        var visibility = new byte[clusters * vectorSize];
        Array.Fill(visibility, (byte)0xFF);
        lumps[LumpVisibility].Int(clusters, vectorSize).Bytes(visibility);

        // header, then the lumps in order, each on a four-byte boundary
        var file = new List<byte>(MagicBytes);
        file.AddRange(new byte[HeaderSize - MagicBytes.Length]);
        var directory = new (int offset, int length)[LumpCount];
        for (var k = 0; k < LumpCount; k++)
        {
            while (file.Count % 4 != 0) file.Add(0);
            directory[k] = (file.Count, lumps[k].Data.Count);
            file.AddRange(lumps[k].Data);
        }
        var data = file.ToArray();
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4), Version);
        for (var k = 0; k < LumpCount; k++)
        {
            var (offset, length) = _lumpOverrides.TryGetValue(k, out var o) ? o : directory[k];
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(8 + k * 8), offset);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(12 + k * 8), length);
        }
        Patch?.Invoke(data);
        return data;
    }

    static int Floor(float v) => (int)MathF.Floor(v);

    static int Ceiling(float v) => (int)MathF.Ceiling(v);

    sealed class Lump
    {
        public List<byte> Data { get; } = [];

        public Lump Int(params int[] values)
        {
            Span<byte> b = stackalloc byte[4];
            foreach (var v in values)
            {
                BinaryPrimitives.WriteInt32LittleEndian(b, v);
                Data.AddRange(b);
            }
            return this;
        }

        public Lump Float(params float[] values)
        {
            Span<byte> b = stackalloc byte[4];
            foreach (var v in values)
            {
                BinaryPrimitives.WriteSingleLittleEndian(b, v);
                Data.AddRange(b);
            }
            return this;
        }

        public Lump Bytes(byte[] bytes)
        {
            Data.AddRange(bytes);
            return this;
        }
    }
}
