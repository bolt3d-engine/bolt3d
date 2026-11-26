using System.Globalization;
using Bolt.World;

namespace Bolt.Tests.World;

/// <summary>
/// The primitive builders (<see cref="Bolt.World.World.CreateCube"/> and friends) against real Blitz3D. Every
/// expected line below was printed by a Blitz program on Blitz3D 1.98 (tools/BlitzOracle, 2026-11-26,
/// <c>Graphics3D 320,240,0,2</c>) that built the primitive and dumped, per surface, its counts, the first, a middle
/// (index count/2) and the last vertex, the first, middle and last triangle, and (for the cube and the smallest
/// cases) every vertex and triangle, then MeshWidth/Height/Depth. Sphere 3 lists all 24 triangles and sphere 8 the
/// odd triangles 111 and 113 around the middle, so the second triangle of each band quad is checked too. Line formats: <c>S surface vertices triangles</c>,
/// <c>V surface index x y z nx ny nz u v</c>, <c>T surface index a b c</c>, <c>D width height depth</c>.
/// Comparison as in EntityTests: 6 significant digits, a printed 0.0 demands exactly zero; a value written
/// <c>~v</c> is a known x87 difference checked to 4 digits.
/// </summary>
public class PrimitiveTests
{
    const string Oracle = """
CASE cube
SURF 1
S 0 24 12
V 0 0 -1.0 1.0 -1.0 0.0 0.0 -1.0 0.0 0.0
V 0 1 1.0 1.0 -1.0 0.0 0.0 -1.0 1.0 0.0
V 0 2 1.0 -1.0 -1.0 0.0 0.0 -1.0 1.0 1.0
V 0 3 -1.0 -1.0 -1.0 0.0 0.0 -1.0 0.0 1.0
V 0 4 1.0 1.0 -1.0 1.0 0.0 0.0 0.0 0.0
V 0 5 1.0 1.0 1.0 1.0 0.0 0.0 1.0 0.0
V 0 6 1.0 -1.0 1.0 1.0 0.0 0.0 1.0 1.0
V 0 7 1.0 -1.0 -1.0 1.0 0.0 0.0 0.0 1.0
V 0 8 1.0 1.0 1.0 0.0 0.0 1.0 0.0 0.0
V 0 9 -1.0 1.0 1.0 0.0 0.0 1.0 1.0 0.0
V 0 10 -1.0 -1.0 1.0 0.0 0.0 1.0 1.0 1.0
V 0 11 1.0 -1.0 1.0 0.0 0.0 1.0 0.0 1.0
V 0 12 -1.0 1.0 1.0 -1.0 0.0 0.0 0.0 0.0
V 0 13 -1.0 1.0 -1.0 -1.0 0.0 0.0 1.0 0.0
V 0 14 -1.0 -1.0 -1.0 -1.0 0.0 0.0 1.0 1.0
V 0 15 -1.0 -1.0 1.0 -1.0 0.0 0.0 0.0 1.0
V 0 16 -1.0 1.0 1.0 0.0 1.0 0.0 0.0 0.0
V 0 17 1.0 1.0 1.0 0.0 1.0 0.0 1.0 0.0
V 0 18 1.0 1.0 -1.0 0.0 1.0 0.0 1.0 1.0
V 0 19 -1.0 1.0 -1.0 0.0 1.0 0.0 0.0 1.0
V 0 20 -1.0 -1.0 -1.0 0.0 -1.0 0.0 0.0 0.0
V 0 21 1.0 -1.0 -1.0 0.0 -1.0 0.0 1.0 0.0
V 0 22 1.0 -1.0 1.0 0.0 -1.0 0.0 1.0 1.0
V 0 23 -1.0 -1.0 1.0 0.0 -1.0 0.0 0.0 1.0
T 0 0 0 1 2
T 0 1 0 2 3
T 0 2 4 5 6
T 0 3 4 6 7
T 0 4 8 9 10
T 0 5 8 10 11
T 0 6 12 13 14
T 0 7 12 14 15
T 0 8 16 17 18
T 0 9 16 18 19
T 0 10 20 21 22
T 0 11 20 22 23
D 2.0 2.0 2.0
CASE sphere 8
SURF 1
S 0 151 224
V 0 0 0.0 1.0 0.0 0.0 1.0 0.0 0.03125 0.0
V 0 75 8.74228e-008 0.0 -1.0 8.74228e-008 0.0 -1.0 0.5 0.5
V 0 150 0.0 -1.0 0.0 0.0 -1.0 0.0 0.96875 1.0
T 0 0 0 17 16
T 0 111 65 83 82
T 0 112 67 68 85
T 0 113 67 85 84
T 0 223 133 134 150
D 2.0 2.0 2.0
CASE sphere 2
SURF 1
S 0 13 8
V 0 0 0.0 1.0 0.0 0.0 1.0 0.0 0.125 0.0
V 0 1 0.0 1.0 0.0 0.0 1.0 0.0 0.375 0.0
V 0 2 0.0 1.0 0.0 0.0 1.0 0.0 0.625 0.0
V 0 3 0.0 1.0 0.0 0.0 1.0 0.0 0.875 0.0
V 0 4 0.0 0.0 1.0 0.0 0.0 1.0 0.0 0.5
V 0 5 -1.0 0.0 -4.37114e-008 -1.0 0.0 -4.37114e-008 0.25 0.5
V 0 6 8.74228e-008 0.0 -1.0 8.74228e-008 0.0 -1.0 0.5 0.5
V 0 7 1.0 0.0 1.19249e-008 1.0 0.0 1.19249e-008 0.75 0.5
V 0 8 0.0 0.0 1.0 0.0 0.0 1.0 1.0 0.5
V 0 9 0.0 -1.0 0.0 0.0 -1.0 0.0 0.125 1.0
V 0 10 0.0 -1.0 0.0 0.0 -1.0 0.0 0.375 1.0
V 0 11 0.0 -1.0 0.0 0.0 -1.0 0.0 0.625 1.0
V 0 12 0.0 -1.0 0.0 0.0 -1.0 0.0 0.875 1.0
T 0 0 0 5 4
T 0 1 1 6 5
T 0 2 2 7 6
T 0 3 3 8 7
T 0 4 4 5 9
T 0 5 5 6 10
T 0 6 6 7 11
T 0 7 7 8 12
D 2.0 2.0 2.0
CASE sphere 3
SURF 1
S 0 26 24
V 0 0 0.0 1.0 0.0 0.0 1.0 0.0 0.0833333 0.0
V 0 13 0.0 -0.5 0.866025 0.0 -0.5 0.866025 0.0 0.666667
V 0 25 0.0 -1.0 0.0 0.0 -1.0 0.0 0.916667 1.0
T 0 0 0 7 6
T 0 1 1 8 7
T 0 2 2 9 8
T 0 3 3 10 9
T 0 4 4 11 10
T 0 5 5 12 11
T 0 6 6 7 14
T 0 7 6 14 13
T 0 8 7 8 15
T 0 9 7 15 14
T 0 10 8 9 16
T 0 11 8 16 15
T 0 12 9 10 17
T 0 13 9 17 16
T 0 14 10 11 18
T 0 15 10 18 17
T 0 16 11 12 19
T 0 17 11 19 18
T 0 18 13 14 20
T 0 19 14 15 21
T 0 20 15 16 22
T 0 21 16 17 23
T 0 22 17 18 24
T 0 23 18 19 25
D 1.5 2.0 1.73205
CASE sphere 16
SURF 1
S 0 559 960
V 0 0 0.0 1.0 0.0 0.0 1.0 0.0 0.015625 0.0
V 0 279 8.74228e-008 0.0 -1.0 8.74228e-008 0.0 -1.0 0.5 0.5
V 0 558 0.0 -1.0 0.0 0.0 -1.0 0.0 0.984375 1.0
T 0 0 0 33 32
T 0 480 263 264 297
T 0 959 525 526 558
D 2.0 2.0 2.0
CASE sphere 100
SURF 1
S 0 20299 39600
V 0 0 0.0 1.0 0.0 0.0 1.0 0.0 0.0025 0.0
V 0 10149 8.74228e-008 0.0 -1.0 8.74228e-008 0.0 -1.0 0.5 0.5
V 0 20298 0.0 -1.0 0.0 0.0 -1.0 0.0 0.9975 1.0
T 0 0 0 201 200
T 0 19800 10049 10050 10251
T 0 39599 20097 20098 20298
D 2.0 2.0 2.0
CASE cylinder 8 1
SURF 2
S 0 18 16
V 0 0 0.0 1.0 1.0 0.0 0.0 1.0 0.0 0.0
V 0 9 8.74228e-008 -1.0 -1.0 8.74228e-008 0.0 -1.0 0.5 1.0
V 0 17 0.0 -1.0 1.0 0.0 0.0 1.0 1.0 1.0
T 0 0 0 2 3
T 0 8 8 10 11
T 0 15 14 17 15
S 1 16 12
V 1 0 0.0 1.0 1.0 0.0 1.0 0.0 0.5 1.0
V 1 8 8.74228e-008 1.0 -1.0 0.0 1.0 0.0 0.5 0.0
V 1 15 0.707107 -1.0 0.707107 0.0 -1.0 0.0 0.853553 0.853554
T 1 0 0 4 2
T 1 6 0 10 8
T 1 11 1 13 15
D 2.0 2.0 2.0
CASE cylinder 3 1
SURF 2
S 0 8 6
V 0 0 0.0 1.0 1.0 0.0 0.0 1.0 0.0 0.0
V 0 1 0.0 -1.0 1.0 0.0 0.0 1.0 0.0 1.0
V 0 2 -0.866025 1.0 -0.5 -0.866025 0.0 -0.5 0.333333 0.0
V 0 3 -0.866025 -1.0 -0.5 -0.866025 0.0 -0.5 0.333333 1.0
V 0 4 0.866025 1.0 -0.5 0.866025 0.0 -0.5 0.666667 0.0
V 0 5 0.866025 -1.0 -0.5 0.866025 0.0 -0.5 0.666667 1.0
V 0 6 0.0 1.0 1.0 0.0 0.0 1.0 1.0 0.0
V 0 7 0.0 -1.0 1.0 0.0 0.0 1.0 1.0 1.0
T 0 0 0 2 3
T 0 1 0 3 1
T 0 2 2 4 5
T 0 3 2 5 3
T 0 4 4 6 7
T 0 5 4 7 5
S 1 6 2
V 1 0 0.0 1.0 1.0 0.0 1.0 0.0 0.5 1.0
V 1 1 0.0 -1.0 1.0 0.0 -1.0 0.0 0.5 1.0
V 1 2 -0.866025 1.0 -0.5 0.0 1.0 0.0 0.0669873 0.25
V 1 3 -0.866025 -1.0 -0.5 0.0 -1.0 0.0 0.0669873 0.25
V 1 4 0.866025 1.0 -0.5 0.0 1.0 0.0 0.933013 0.25
V 1 5 0.866025 -1.0 -0.5 0.0 -1.0 0.0 0.933013 0.25
T 1 0 0 4 2
T 1 1 1 3 5
D 1.73205 2.0 1.5
CASE cylinder 8 0
SURF 1
S 0 18 16
V 0 0 0.0 1.0 1.0 0.0 0.0 1.0 0.0 0.0
V 0 9 8.74228e-008 -1.0 -1.0 8.74228e-008 0.0 -1.0 0.5 1.0
V 0 17 0.0 -1.0 1.0 0.0 0.0 1.0 1.0 1.0
T 0 0 0 2 3
T 0 8 8 10 11
T 0 15 14 17 15
D 2.0 2.0 2.0
CASE cylinder 16 1
SURF 2
S 0 34 32
V 0 0 0.0 1.0 1.0 0.0 0.0 1.0 0.0 0.0
V 0 17 8.74228e-008 -1.0 -1.0 8.74228e-008 0.0 -1.0 0.5 1.0
V 0 33 0.0 -1.0 1.0 0.0 0.0 1.0 1.0 1.0
T 0 0 0 2 3
T 0 16 16 18 19
T 0 31 30 33 31
S 1 32 28
V 1 0 0.0 1.0 1.0 0.0 1.0 0.0 0.5 1.0
V 1 16 8.74228e-008 1.0 -1.0 0.0 1.0 0.0 0.5 0.0
V 1 31 0.382683 -1.0 0.92388 0.0 -1.0 0.0 0.691342 0.96194
T 1 0 0 4 2
T 1 14 0 18 16
T 1 27 1 29 31
D 2.0 2.0 2.0
CASE cylinder 100 1
SURF 2
S 0 202 200
V 0 0 0.0 1.0 1.0 0.0 0.0 1.0 0.0 0.0
V 0 101 8.74228e-008 -1.0 -1.0 8.74228e-008 0.0 -1.0 0.5 1.0
V 0 201 0.0 -1.0 1.0 0.0 0.0 1.0 1.0 1.0
T 0 0 0 2 3
T 0 100 100 102 103
T 0 199 198 201 199
S 1 200 196
V 1 0 0.0 1.0 1.0 0.0 1.0 0.0 0.5 1.0
V 1 100 8.74228e-008 1.0 -1.0 0.0 1.0 0.0 0.5 0.0
V 1 199 0.0627904 -1.0 0.998027 0.0 -1.0 0.0 0.531395 0.999013
T 1 0 0 4 2
T 1 98 0 102 100
T 1 195 1 197 199
D 2.0 2.0 2.0
CASE cone 8 1
SURF 2
S 0 17 8
V 0 0 0.0 1.0 0.0 0.0 1.0 0.0 0.0625 0.0
V 0 8 0.0 -1.0 1.0 0.0 0.0 1.0 0.0 1.0
V 0 16 0.0 -1.0 1.0 0.0 0.0 1.0 1.0 1.0
T 0 0 0 9 8
T 0 4 4 13 12
T 0 7 7 16 15
S 1 8 6
V 1 0 0.0 -1.0 1.0 0.0 0.0 1.0 0.5 1.0
V 1 4 8.74228e-008 -1.0 -1.0 8.74228e-008 0.0 -1.0 0.5 0.0
V 1 7 0.707107 -1.0 0.707107 0.707107 0.0 0.707107 0.853553 0.853554
T 1 0 0 1 2
T 1 3 0 4 5
T 1 5 0 6 7
D 2.0 2.0 2.0
CASE cone 3 1
SURF 2
S 0 7 3
V 0 0 0.0 1.0 0.0 0.0 1.0 0.0 0.166667 0.0
V 0 1 0.0 1.0 0.0 0.0 1.0 0.0 0.5 0.0
V 0 2 0.0 1.0 0.0 0.0 1.0 0.0 0.833333 0.0
V 0 3 0.0 -1.0 1.0 0.0 0.0 1.0 0.0 1.0
V 0 4 -0.866025 -1.0 -0.5 -0.866025 0.0 -0.5 0.333333 1.0
V 0 5 0.866025 -1.0 -0.5 0.866025 0.0 -0.5 0.666667 1.0
V 0 6 0.0 -1.0 1.0 0.0 0.0 1.0 1.0 1.0
T 0 0 0 4 3
T 0 1 1 5 4
T 0 2 2 6 5
S 1 3 1
V 1 0 0.0 -1.0 1.0 0.0 0.0 1.0 0.5 1.0
V 1 1 -0.866025 -1.0 -0.5 -0.866025 0.0 -0.5 0.0669873 0.25
V 1 2 0.866025 -1.0 -0.5 0.866025 0.0 -0.5 0.933013 0.25
T 1 0 0 1 2
D 1.73205 2.0 1.5
CASE cone 8 0
SURF 1
S 0 17 8
V 0 0 0.0 1.0 0.0 0.0 1.0 0.0 0.0625 0.0
V 0 8 0.0 -1.0 1.0 0.0 0.0 1.0 0.0 1.0
V 0 16 0.0 -1.0 1.0 0.0 0.0 1.0 1.0 1.0
T 0 0 0 9 8
T 0 4 4 13 12
T 0 7 7 16 15
D 2.0 2.0 2.0
CASE cone 16 1
SURF 2
S 0 33 16
V 0 0 0.0 1.0 0.0 0.0 1.0 0.0 0.03125 0.0
V 0 16 0.0 -1.0 1.0 0.0 0.0 1.0 0.0 1.0
V 0 32 0.0 -1.0 1.0 0.0 0.0 1.0 1.0 1.0
T 0 0 0 17 16
T 0 8 8 25 24
T 0 15 15 32 31
S 1 16 14
V 1 0 0.0 -1.0 1.0 0.0 0.0 1.0 0.5 1.0
V 1 8 8.74228e-008 -1.0 -1.0 8.74228e-008 0.0 -1.0 0.5 0.0
V 1 15 0.382683 -1.0 0.92388 0.382683 0.0 0.92388 0.691342 0.96194
T 1 0 0 1 2
T 1 7 0 8 9
T 1 13 0 14 15
D 2.0 2.0 2.0
CASE cone 100 1
SURF 2
S 0 201 100
V 0 0 0.0 1.0 0.0 0.0 1.0 0.0 0.005 0.0
V 0 100 0.0 -1.0 1.0 0.0 0.0 1.0 0.0 1.0
V 0 200 0.0 -1.0 1.0 0.0 0.0 1.0 1.0 1.0
T 0 0 0 101 100
T 0 50 50 151 150
T 0 99 99 200 199
S 1 100 98
V 1 0 0.0 -1.0 1.0 0.0 0.0 1.0 0.5 1.0
V 1 50 8.74228e-008 -1.0 -1.0 8.74228e-008 0.0 -1.0 0.5 0.0
V 1 99 0.0627904 -1.0 0.998027 0.0627904 0.0 0.998027 0.531395 0.999013
T 1 0 0 1 2
T 1 49 0 50 51
T 1 97 0 98 99
D 2.0 2.0 2.0
""";

    static readonly Dictionary<string, string[]> Cases = Oracle
        .Split("CASE ", StringSplitOptions.RemoveEmptyEntries)
        .ToDictionary(b => b[..b.IndexOf('\n')].Trim(),
            b => b[(b.IndexOf('\n') + 1)..].Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    public static TheoryData<string> CaseNames()
    {
        var data = new TheoryData<string>();
        foreach (var name in Cases.Keys) data.Add(name);
        return data;
    }

    static int I(string s) => int.Parse(s, CultureInfo.InvariantCulture);

    static Model Build(Bolt.World.World w, string name)
    {
        var p = name.Split(' ');
        return p[0] switch
        {
            "cube" => w.CreateCube(),
            "sphere" => w.CreateSphere(I(p[1])),
            "cylinder" => w.CreateCylinder(I(p[1]), p[2] == "1"),
            "cone" => w.CreateCone(I(p[1]), p[2] == "1"),
            _ => throw new ArgumentException(name)
        };
    }

    static string? Mismatch(string expected, float actual, string what)
    {
        var loose = expected.StartsWith('~');
        var e = float.Parse(loose ? expected[1..] : expected, NumberStyles.Float, CultureInfo.InvariantCulture);
        bool ok = loose ? MathF.Abs(actual - e) <= 1e-4f * MathF.Max(1, MathF.Abs(e))
            : e == 0 ? actual == 0
            : actual.ToString("E5", CultureInfo.InvariantCulture) == e.ToString("E5", CultureInfo.InvariantCulture);
        return ok ? null : $"{what}: expected {expected}, got {actual:R}";
    }

    static void Check(List<string> bad, string[] want, float[] got, string what)
    {
        for (var n = 0; n < want.Length; n++)
            if (Mismatch(want[n], got[n], $"{what}[{n}]") is { } m) bad.Add(m);
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void Primitive_matches_Blitz3D(string name)
    {
        var w = new Bolt.World.World();
        var m = Build(w, name);
        var bad = new List<string>();
        var vertexLines = new Dictionary<int, int>();
        foreach (var line in Cases[name])
        {
            var t = line.Split(' ');
            switch (t[0])
            {
                case "SURF":
                    Assert.Equal(I(t[1]), m.Surfaces.Count);
                    break;
                case "S":
                    var si = I(t[1]);
                    Assert.Equal($"{t[2]} {t[3]}", $"{m.Surfaces[si].VertexCount} {m.Surfaces[si].TriangleCount}");
                    break;
                case "V":
                {
                    var s = m.Surfaces[I(t[1])];
                    var i = I(t[2]);
                    var c = s.GetCoords(i);
                    var n = s.GetNormal(i);
                    var uv = s.GetTexCoords(i, 0);
                    Assert.Equal(uv, s.GetTexCoords(i, 1));
                    Check(bad, t[3..], [c.X, c.Y, c.Z, n.X, n.Y, n.Z, uv.X, uv.Y], $"{name} vertex {t[1]}/{i}");
                    Assert.Equal((255f, 255f, 255f, 1f), (s.GetRed(i), s.GetGreen(i), s.GetBlue(i), s.GetAlpha(i)));
                    vertexLines[I(t[1])] = vertexLines.GetValueOrDefault(I(t[1])) + 1;
                    break;
                }
                case "T":
                {
                    var s = m.Surfaces[I(t[1])];
                    var i = I(t[2]);
                    Assert.Equal($"{t[3]} {t[4]} {t[5]}", $"{s.TriangleVertex(i, 0)} {s.TriangleVertex(i, 1)} {s.TriangleVertex(i, 2)}");
                    break;
                }
                case "D":
                    Check(bad, t[1..], [MeshOps.Width(m), MeshOps.Height(m), MeshOps.Depth(m)], $"{name} dimensions");
                    break;
            }
        }
        Assert.True(bad.Count == 0, string.Join("; ", bad));
        if (name is "cube" or "sphere 2" or "cylinder 3 1" or "cone 3 1")   // full dumps: every vertex was compared
            foreach (var (si, count) in vertexLines) Assert.Equal(m.Surfaces[si].VertexCount, count);
    }

    // The clamps are the world layer's: Blitz3D's debug mode raises "Illegal number of segments" outside the range,
    // and its non-debug runtime builds whatever it is given (a sphere of 1 segment degenerates, 101 works), so the
    // out-of-range cases compare with the meshes at the limits, which the oracle cases above cover.
    [Theory]
    [InlineData(1, 2)]
    [InlineData(0, 2)]
    [InlineData(-5, 2)]
    [InlineData(101, 100)]
    [InlineData(100000, 100)]
    public void Sphere_segments_are_clamped(int given, int used)
    {
        var w = new Bolt.World.World();
        Assert.Equal(Describe(w.CreateSphere(used)), Describe(w.CreateSphere(given)));
    }

    [Theory]
    [InlineData(2, 3)]
    [InlineData(0, 3)]
    [InlineData(-1, 3)]
    [InlineData(101, 100)]
    [InlineData(1000, 100)]
    public void Cylinder_and_cone_segments_are_clamped(int given, int used)
    {
        var w = new Bolt.World.World();
        foreach (var solid in new[] { true, false })
        {
            Assert.Equal(Describe(w.CreateCylinder(used, solid)), Describe(w.CreateCylinder(given, solid)));
            Assert.Equal(Describe(w.CreateCone(used, solid)), Describe(w.CreateCone(given, solid)));
        }
    }

    [Fact]
    public void Defaults_are_eight_segments_and_solid()
    {
        var w = new Bolt.World.World();
        Assert.Equal(Describe(w.CreateSphere(8)), Describe(w.CreateSphere()));
        Assert.Equal(Describe(w.CreateCylinder(8, true)), Describe(w.CreateCylinder()));
        Assert.Equal(Describe(w.CreateCone(8, true)), Describe(w.CreateCone()));
    }

    [Fact]
    public void Primitives_are_new_models_under_the_parent_with_their_own_mesh()
    {
        var w = new Bolt.World.World();
        var parent = w.CreatePivot();
        var a = w.CreateCube(parent);
        var b = w.CreateCube();
        Assert.Same(parent, a.Parent);
        Assert.Null(b.Parent);
        Assert.NotSame(a.Surfaces[0], b.Surfaces[0]);
        a.Surfaces[0].SetCoords(0, 9, 9, 9);
        Assert.Equal(new System.Numerics.Vector3(-1, 1, -1), b.Surfaces[0].GetCoords(0));
        foreach (var m in new Model[] { w.CreateSphere(3, parent), w.CreateCylinder(3, true, parent), w.CreateCone(3, true, parent) })
            Assert.Same(parent, m.Parent);
        parent.Free();
        Assert.True(a.IsFreed);
        Assert.Throws<ObjectDisposedException>(() => w.CreateCone(8, true, parent));
    }

    static string Describe(Model m) =>
        string.Join('|', m.Surfaces.Select(s => $"{s.VertexCount},{s.TriangleCount}:" + string.Join(';',
            Enumerable.Range(0, s.VertexCount).Select(i => $"{s.GetCoords(i)}{s.GetNormal(i)}{s.GetTexCoords(i)}")) + ":" +
            string.Join(';', Enumerable.Range(0, s.TriangleCount).Select(t => $"{s.TriangleVertex(t, 0)},{s.TriangleVertex(t, 1)},{s.TriangleVertex(t, 2)}"))));
}
