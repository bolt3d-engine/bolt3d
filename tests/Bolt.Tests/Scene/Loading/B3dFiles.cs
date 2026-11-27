using System.Buffers.Binary;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// The small <c>.b3d</c> files the loader tests use, made with <see cref="B3dWriter"/>. The same bytes are checked in
/// under <c>Oracle/b3d/</c> (with the two textures) and were loaded by real Blitz3D 1.98 through
/// <c>Oracle/b3d-probe.bb</c>; a test checks that the writer still makes exactly those bytes.
/// </summary>
public static class B3dFiles
{
    /// <summary>static.b3d: one node "static" at (1, 2, 3) with a mesh whose master brush is brush 0; two textures
    /// (the second with coordinate set 2, a position, a scale and a rotation), two brushes (red with texture 0; blue,
    /// half transparent, with textures 0 and 1); seven vertices with normals (one not unit), colours (one above 1 and
    /// below 0, one 0.6) and two texture-coordinate sets, one vertex unused; triangles with brush 0, brush 1 and
    /// none (-1), so three surfaces, two vertices shared by two of them.</summary>
    public static byte[] Static()
    {
        var w = new B3dWriter().File();
        w.Begin("TEXS")
            .Texture("tex_a.bmp", 1, 2, (0, 0), (1, 1), 0)
            .Texture("tex_b.bmp", 1 | 0x10000, 3, (0.25f, 0.5f), (2, 4), 0.5f)
            .End();
        w.Begin("BRUS").Int(2)
            .Brush("red", (1, 0, 0, 1), 0.5f, 1, 0, 0, -1)
            .Brush("blue", (0, 0, 1, 0.5f), 0, 3, 2, 0, 1)
            .End();
        w.Node("static", (1, 2, 3));
        w.Begin("MESH").Int(0);
        w.Begin("VRTS").Int(3, 2, 2);
        void V(float x, float y, float z, float nx, float ny, float nz, float r, float g, float b, float a,
            float u0, float v0, float u1, float v1) =>
            w.Float(x, y, z, nx, ny, nz, r, g, b, a, u0, v0, u1, v1);
        V(0, 0, 0, 0, 0, -1, 1, 1, 1, 1, 0, 0, 0.5f, 0.5f);
        V(1, 0, 0, 0, 0, -2, 0.6f, 0.2f, 0.1f, 1, 1, 0, 1, 0.5f);
        V(1, 1, 0, 0, 1, 0, 1.5f, -0.5f, 0.5f, 0.25f, 1, 1, 1, 1);
        V(0, 1, 0, 0, 0, -1, 0, 0, 1, 0.5f, 0, 1, 0, 1);
        V(2, 0, 0, 1, 0, 0, 0.3f, 0.7f, 0.9f, 1, 2, 0, 0.25f, 0.75f);
        V(2, 1, 0, 1, 0, 0, 0.4f, 0.8f, 0.05f, 0.75f, 2, 1, 0.125f, 0.375f);
        V(9, 9, 9, 0, 0, 1, 1, 1, 1, 1, 9, 9, 9, 9);
        w.End();
        w.Tris(0, (0, 3, 2), (0, 2, 1));
        w.Tris(1, (1, 2, 5), (1, 5, 4));
        w.Tris(-1, (0, 1, 4));
        w.End(); // MESH
        w.End(); // NODE
        return w.End().ToArray();
    }

    /// <summary>The vertices of the bending strip: 2 columns (x 0 and 1) by 5 rows (y 0..4), index row * 2 + column.</summary>
    static void StripMesh(B3dWriter w)
    {
        w.Begin("MESH").Int(-1);
        w.Begin("VRTS").Int(0, 1, 2);
        for (var r = 0; r < 5; r++)
            for (var c = 0; c < 2; c++)
                w.Float(c, r, 0, c, r / 4f);
        w.End();
        var tris = new List<(int, int, int)>();
        for (var r = 0; r < 4; r++)
        {
            tris.Add((r * 2, r * 2 + 2, r * 2 + 1));
            tris.Add((r * 2 + 1, r * 2 + 2, r * 2 + 3));
        }
        w.Tris(-1, [.. tris]);
        w.End();
    }

    /// <summary>bend.b3d: a 1x4 quad strip "strip" (animation of 20 frames) with bone "bone0" (rows 0-1 weight 1,
    /// row 2 weight 0.5) and under it "bone1" at (0, 2, 0) (row 2 weight 0.5, rows 3-4 weight 1); bone0 has rotation
    /// keys at frames 0 and 20, bone1 position keys at 0, 10, 20 and rotation keys at 0, 10, 20.</summary>
    public static byte[] Bend()
    {
        var w = new B3dWriter().File();
        w.Node("strip", (0, 0, 0));
        StripMesh(w);
        w.Anim(20, 30);
        w.Node("bone0", (0, 0, 0));
        w.Bone((0, 1), (1, 1), (2, 1), (3, 1), (4, 0.5f), (5, 0.5f));
        w.RotationKeys((0, 1, 0, 0, 0), (20, 0.8f, 0.2f, 0.4f, 0.4f));
        w.Node("bone1", (0, 2, 0));
        w.Bone((4, 0.5f), (5, 0.5f), (6, 1), (7, 1), (8, 1), (9, 1));
        w.PositionKeys((0, 0, 2, 0), (10, 0.5f, 2, 0), (20, 0, 2, 0));
        w.RotationKeys((0, 1, 0, 0, 0), (10, 0.9238795f, 0.3826834f, 0, 0), (20, 1, 0, 0, 0));
        w.End(); // bone1
        w.End(); // bone0
        w.End(); // strip
        return w.End().ToArray();
    }

    /// <summary>tree.b3d: "root" at (0, 1, 0) without a mesh (an empty mesh entity) and an animation of 5 frames;
    /// under it "child" at (1, 0, 0), scale (2, 1, 0.5), rotation (1, 1, 1, 1) not unit, a triangle with normals and
    /// no texture coordinates; under that "grand" at (0, 0, 3) turned 30 degrees about z, a quad with colours and one
    /// set of three-float texture coordinates, no normals; then under root "piv", an empty bone (a pivot) at
    /// (0, 0, -1) whose position key at frame 0 is (0, 0, -2).</summary>
    public static byte[] Tree()
    {
        var w = new B3dWriter().File();
        w.Node("root", (0, 1, 0));
        w.Anim(5, 25);
        w.Node("child", (1, 0, 0), (2, 1, 0.5f), (1, 1, 1, 1));
        w.Begin("MESH").Int(-1);
        w.Begin("VRTS").Int(1, 0, 0)
            .Float(0, 0, 0, 0, 0, -1)
            .Float(1, 0, 0, 0, 0, -1)
            .Float(0, 1, 0, 0.6f, 0, -0.8f)
            .End();
        w.Tris(-1, (0, 2, 1));
        w.End(); // MESH
        w.Node("grand", (0, 0, 3), (1, 1, 1), (0.9659258f, 0, 0, 0.258819f));
        w.Begin("MESH").Int(-1);
        w.Begin("VRTS").Int(2, 1, 3)
            .Float(0, 0, 0, 1, 0, 0, 1, 0.1f, 0.2f, 0.3f)
            .Float(1, 0, 0, 0, 1, 0, 1, 0.4f, 0.5f, 0.6f)
            .Float(1, 1, 0, 0, 0, 1, 1, 0.7f, 0.8f, 0.9f)
            .Float(0, 1, 0, 1, 1, 1, 0.5f, 1, 1.1f, 1.2f)
            .End();
        w.Tris(-1, (0, 3, 2), (0, 2, 1));
        w.End(); // MESH
        w.End(); // grand
        w.End(); // child
        w.Node("piv", (0, 0, -1));
        w.Bone();
        w.PositionKeys((0, 0, 0, -2), (5, 0, 3, -2));
        w.End(); // piv
        w.End(); // root
        return w.End().ToArray();
    }

    /// <summary><paramref name="depth"/> nodes, each the only child of the one before, each a triangle mesh only
    /// at the deepest; the deepest is named "last".</summary>
    public static byte[] Deep(int depth)
    {
        var w = new B3dWriter().File();
        for (var i = 0; i < depth; i++)
            w.Node(i == depth - 1 ? "last" : "n", (0, 1, 0));
        w.Begin("MESH").Int(-1);
        w.Begin("VRTS").Int(0, 0, 0).Float(0, 0, 0, 1, 0, 0, 0, 1, 0).End();
        w.Tris(-1, (0, 1, 2));
        w.End();
        for (var i = 0; i < depth; i++) w.End();
        return w.End().ToArray();
    }

    /// <summary>bigsize.b3d: static.b3d with the BB3D chunk claiming 100 bytes more than the file has (real Blitz3D
    /// loads it).</summary>
    public static byte[] BigSize()
    {
        var s = Static();
        BinaryPrimitives.WriteInt32LittleEndian(s.AsSpan(4), BinaryPrimitives.ReadInt32LittleEndian(s.AsSpan(4)) + 100);
        return s;
    }

    /// <summary>A tiny 24-bit BMP of 2x2 pixels of one colour (the textures next to static.b3d).</summary>
    public static byte[] Bmp(byte r, byte g, byte b)
    {
        var data = new byte[54 + 16];
        data[0] = (byte)'B'; data[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(2), data.Length);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(10), 54);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(14), 40);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(18), 2);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(22), 2);
        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(26), 1);
        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(28), 24);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(34), 16);
        for (var row = 0; row < 2; row++)
            for (var px = 0; px < 2; px++)
            {
                var at = 54 + row * 8 + px * 3;
                data[at] = b; data[at + 1] = g; data[at + 2] = r;
            }
        return data;
    }

    /// <summary>Every file of <c>Oracle/b3d/</c> by name, as the writer makes it.</summary>
    public static IReadOnlyDictionary<string, byte[]> All() => new Dictionary<string, byte[]>
    {
        ["static.b3d"] = Static(),
        ["bend.b3d"] = Bend(),
        ["tree.b3d"] = Tree(),
        ["deep1024.b3d"] = Deep(1024),
        ["bigsize.b3d"] = BigSize(),
        ["tex_a.bmp"] = Bmp(255, 0, 0),
        ["tex_b.bmp"] = Bmp(0, 0, 255),
    };
}
