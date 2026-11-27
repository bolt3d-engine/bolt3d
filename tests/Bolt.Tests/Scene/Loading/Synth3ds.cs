using System.Text;

namespace Bolt.Tests.Scene.Loading;

/// <summary>Writes <c>.3ds</c> chunks (id, length including the 6-byte header, data, children) for the loader tests.</summary>
internal static class Chunk3ds
{
    public static byte[] C(ushort id, params byte[][] parts)
    {
        var body = Cat(parts);
        return Cat(U16(id), I32(body.Length + 6), body);
    }

    /// <summary>A chunk whose header claims <paramref name="length"/> whatever its contents.</summary>
    public static byte[] Claiming(ushort id, int length, params byte[][] parts) => Cat(U16(id), I32(length), Cat(parts));

    public static byte[] Cat(params byte[][] parts) => parts.SelectMany(p => p).ToArray();
    public static byte[] U16(int v) => BitConverter.GetBytes((ushort)v);
    public static byte[] I32(int v) => BitConverter.GetBytes(v);
    public static byte[] F(params float[] v) => v.SelectMany(BitConverter.GetBytes).ToArray();
    public static byte[] S(string s) => Encoding.Latin1.GetBytes(s + "\0");

    public static byte[] Material(string name, byte[] diffuse, string? texture = null) =>
        C(0xAFFF, C(0xA000, S(name)), C(0xA020, diffuse), texture is null ? [] : C(0xA200, C(0x0030, U16(100)), C(0xA300, S(texture))));

    public static byte[] RgbB(byte r, byte g, byte b) => C(0x0011, [r, g, b]);
    public static byte[] RgbF(float r, float g, float b) => C(0x0010, F(r, g, b));

    public static byte[] Vertices(params float[] xyz) => C(0x4110, U16(xyz.Length / 3), F(xyz));
    public static byte[] Mapping(params float[] uv) => C(0x4140, U16(uv.Length / 2), F(uv));

    /// <summary>A local matrix chunk: X, Y, Z axes and the origin.</summary>
    public static byte[] Matrix(params float[] m) => C(0x4160, F(m));

    /// <summary>A face list: corners in threes (face flags 7 written as the fourth value), then sub-chunks.</summary>
    public static byte[] Faces(int[] corners, params byte[][] subs) =>
        C(0x4120, U16(corners.Length / 3), Cat(Enumerable.Range(0, corners.Length / 3)
            .Select(f => Cat(U16(corners[3 * f]), U16(corners[3 * f + 1]), U16(corners[3 * f + 2]), U16(7))).ToArray()), Cat(subs));

    public static byte[] FaceMaterial(string name, params int[] faces) => C(0x4130, S(name), U16(faces.Length), Cat(faces.Select(f => U16(f)).ToArray()));

    public static byte[] Object(string name, params byte[][] meshChunks) => C(0x4000, S(name), C(0x4100, meshChunks));

    public static byte[] Node(int? id, string name, int parent, params byte[][] more) =>
        C(0xB002, id is { } i ? C(0xB030, U16(i)) : [], C(0xB010, S(name), U16(0x4000), U16(0), U16(parent)), Cat(more));

    public static byte[] Instance(string name) => C(0xB011, S(name));
    public static byte[] Pivot(float x, float y, float z) => C(0xB013, F(x, y, z));

    /// <summary>A key: frame, flags, the spline settings the flags name (5 bits), the values.</summary>
    public static byte[] Key(int frame, int flags, params float[] values)
    {
        var spline = Enumerable.Range(0, 5).Where(b => (flags & (1 << b)) != 0).Select(b => 0.25f * (b + 1)).ToArray();
        return Cat(I32(frame), U16(flags), F(spline), F(values));
    }

    /// <summary>A track: flags, 8 unused bytes, the key count (4 bytes), the keys.</summary>
    public static byte[] Track(ushort id, params byte[][] keys) => C(id, U16(0), new byte[8], I32(keys.Length), Cat(keys));

    public const ushort Position = 0xB020, Rotation = 0xB021, Scale = 0xB022;

    public static byte[] File3ds(params byte[][] parts) => C(0x4D4D, C(0x0002, I32(3)), Cat(parts));
    public static byte[] Scene(params byte[][] parts) => C(0x3D3D, Cat(parts));
    public static byte[] KeyFramer(int length, params byte[][] nodes) =>
        C(0xB000, C(0xB00A, U16(5), S(""), U16(length)), C(0xB008, I32(0), I32(length)), Cat(nodes));
}

/// <summary><c>Oracle/synth.3ds</c>, which real Blitz3D loaded for <c>Oracle/3ds-synth.txt</c>: its bytes as
/// <see cref="Build"/> writes them.</summary>
internal static class Synth3ds
{
    public static byte[] Build()
    {
        const float half = MathF.PI / 2, quarter = MathF.PI / 4;
        return Chunk3ds.File3ds(
            Chunk3ds.Scene(
                Chunk3ds.Material("Red", Chunk3ds.RgbB(255, 0, 0)),
                Chunk3ds.Material("Blue", Chunk3ds.RgbF(0.25f, 0.5f, 1)),
                Chunk3ds.Material("Tex", Chunk3ds.RgbB(10, 20, 30), "missing.bmp"),
                Chunk3ds.Material("NoColour", []),
                // A: four vertices with texture coordinates, a translated local matrix, three faces: one red, one
                // naming a material that does not exist, one with none
                Chunk3ds.Object("A",
                    Chunk3ds.Vertices(1, 2, 3, 3, 2, 3, 3, 2, 5, 1, 3, 5),
                    Chunk3ds.Mapping(0, 0, 1, 0, 1, 1, 0.25f, 0.75f),
                    Chunk3ds.Matrix(1, 0, 0, 0, 1, 0, 0, 0, 1, 1, 2, 3),
                    Chunk3ds.Faces([0, 1, 2, 0, 2, 3, 1, 2, 3], Chunk3ds.FaceMaterial("Red", 0), Chunk3ds.FaceMaterial("Nowhere", 1))),
                // B: a rotated local matrix (90 degrees about the file's Z), blue and textured faces
                Chunk3ds.Object("B",
                    Chunk3ds.Vertices(0, 0, 5, 0, 1, 5, -1, 0, 5, 0, 0, 6),
                    Chunk3ds.Matrix(0, 1, 0, -1, 0, 0, 0, 0, 1, 0, 0, 5),
                    Chunk3ds.Faces([0, 1, 2, 0, 1, 3], Chunk3ds.FaceMaterial("Tex", 1), Chunk3ds.FaceMaterial("Blue", 0))),
                // C: no keyframer node; an uncoloured material (black)
                Chunk3ds.Object("C",
                    Chunk3ds.Vertices(0, 0, 0, 1, 0, 0, 0, 1, 0),
                    Chunk3ds.Faces([0, 1, 2], Chunk3ds.FaceMaterial("NoColour", 0))),
                // a light: no mesh
                Chunk3ds.C(0x4000, Chunk3ds.S("Light"), Chunk3ds.C(0x4600, Chunk3ds.F(0, 0, 10)))),
            Chunk3ds.KeyFramer(10,
                Chunk3ds.Node(0, "A", 65535, Chunk3ds.Pivot(0.5f, 0, 0),
                    Chunk3ds.Track(Chunk3ds.Position, Chunk3ds.Key(0, 0, 1, 2, 3), Chunk3ds.Key(10, 1, 1, 2, 13), Chunk3ds.Key(12, 0, 9, 9, 9)),
                    Chunk3ds.Track(Chunk3ds.Rotation, Chunk3ds.Key(0, 0, 0, 0, 0, 1), Chunk3ds.Key(5, 0x18, half, 0, 0, 1),
                        Chunk3ds.Key(7, 0, 1, 0, 0, 0), Chunk3ds.Key(10, 2, half, 1, 0, 0)),
                    Chunk3ds.Track(Chunk3ds.Scale, Chunk3ds.Key(0, 0, 1, 1, 1), Chunk3ds.Key(10, 0, -1, 2, 1))),
                Chunk3ds.Node(1, "$$$DUMMY", 0, Chunk3ds.Instance("D"), Chunk3ds.Track(Chunk3ds.Position, Chunk3ds.Key(0, 0, 0, 0, 1))),
                Chunk3ds.Node(2, "B", 1, Chunk3ds.Pivot(0, 0, 1),
                    Chunk3ds.Track(Chunk3ds.Position, Chunk3ds.Key(0, 0, 0, 3, 0), Chunk3ds.Key(10, 0, 0, 6, 0)),
                    Chunk3ds.Track(Chunk3ds.Rotation, Chunk3ds.Key(0, 0, quarter, 0, 1, 0), Chunk3ds.Key(10, 0, quarter, 0, 1, 0))),
                Chunk3ds.Node(3, "B", 65535, Chunk3ds.Track(Chunk3ds.Position, Chunk3ds.Key(0, 0, 50, 50, 50))),
                Chunk3ds.Node(4, "$$$DUMMY", 4, Chunk3ds.Instance("Self")),
                Chunk3ds.Node(5, "$$$DUMMY", 9, Chunk3ds.Instance("Forward")),
                Chunk3ds.Node(null, "$$$DUMMY", 1, Chunk3ds.Instance("NoId")),
                Chunk3ds.Node(6, "$$$DUMMY", 65535, Chunk3ds.Instance("Unnamed"), Chunk3ds.Track(Chunk3ds.Rotation, Chunk3ds.Key(3, 0, half, 0, 0, 2))),
                Chunk3ds.Node(7, "Nothing", 65535)));
    }
}
