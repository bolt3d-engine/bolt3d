using System.Globalization;
using System.Numerics;
using System.Text;
using Bolt.Scene;
using static Bolt.Tests.Scene.Collision.CollideLoopOracle;

namespace Bolt.Tests.Scene.Collision;

/// <summary>
/// <see cref="World.Update"/>'s collide loop (world.cpp <c>World::collide</c>) against real Blitz3D. Each oracle test
/// builds, with the scene layer, the scene of one Blitz program in <see cref="CollideLoopOracle"/>, makes the same
/// moves, prints the same lines through <see cref="Probe"/> and compares them with what Blitz3D 1.98 printed
/// (confirmed on Blitz3D 1.98, tools/BlitzOracle, 2026-11-26).
/// </summary>
/// <remarks>
/// Comparison as in EntityTests: a printed float and ours are rounded to 6 significant digits and compared as digit
/// strings; a printed 0.0 demands exactly zero; NaN must be NaN; a value written <c>~v</c> is a known x87 difference
/// (real Blitz3D evaluates some expressions at extended precision), checked to 4 significant digits (absolute 1e-4
/// near zero). Names, counts, surface indices and triangle indices compare exactly.
/// </remarks>
public class CollideLoopTests
{
    // ---------------------------------------------------------------- the Blitz program's helpers, in C#

    /// <summary>The header and library of <see cref="CollideLoopOracle"/> in C#: registered entities, the printing of
    /// <c>Show</c> and <c>U</c>, and the scene builders <c>Ball</c>, <c>Boxy</c>, <c>Wall</c>, <c>SmallWall</c>,
    /// <c>Tri</c>.</summary>
    sealed class Probe
    {
        public readonly World W = new();
        readonly List<Entity> _ents = [];
        readonly List<string> _names = [];
        readonly List<bool> _dead = [];
        readonly StringBuilder _out = new();

        /// <summary>Blitz <c>ents(i)</c>, 1-based.</summary>
        public Entity this[int i] => _ents[i - 1];

        public T Reg<T>(T e, string name) where T : Entity
        {
            _ents.Add(e);
            _names.Add(name);
            _dead.Add(false);
            return e;
        }

        public void Kill(int i) => _dead[i - 1] = true;

        public void Print(string s) => _out.Append(s).Append('\n');

        public string Output => _out.ToString();

        public string Who(Entity? e)
        {
            if (e is null) return "0";
            var i = _ents.IndexOf(e);
            return i >= 0 ? _names[i] : "?";
        }

        int SurfIdx(Entity? e, Surface? s)
        {
            if (s is null) return 0;
            if (e is null) return -2;
            if (e.IsFreed) return -3;
            if (e is not Model m) return -1;
            var i = 0;
            foreach (var t in m.Surfaces)
            {
                i++;
                if (t == s) return i;
            }
            return -1;
        }

        public static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);

        public void Show(Entity e)
        {
            Print($"{Who(e)} {F(e.GetX(true))} {F(e.GetY(true))} {F(e.GetZ(true))} {e.Collisions.Count}");
            foreach (var c in e.Collisions)
                Print($"  {F(c.Position.X)} {F(c.Position.Y)} {F(c.Position.Z)} {F(c.Normal.X)} {F(c.Normal.Y)} {F(c.Normal.Z)} " +
                      $"{F(c.Time)} {Who(c.Entity)} {SurfIdx(c.Entity, c.Surface)} {c.Triangle}");
        }

        public void U(string label)
        {
            W.Update();
            Print("-- " + label);
            for (var i = 0; i < _ents.Count; i++)
                if (!_dead[i]) Show(_ents[i]);
        }

        public static void Tri(Surface s, float x0, float y0, float z0, float x1, float y1, float z1, float x2, float y2, float z2)
        {
            var a = s.AddVertex(x0, y0, z0);
            var b = s.AddVertex(x1, y1, z1);
            var c = s.AddVertex(x2, y2, z2);
            s.AddTriangle(a, b, c);
        }

        public Pivot Ball(float x, float y, float z, int t, float r)
        {
            var b = W.CreatePivot();
            b.SetPosition(x, y, z);
            b.CollisionType = t;
            b.SetRadius(r);
            return b;
        }

        public Pivot Boxy(float x, float y, float z, int t)
        {
            var b = W.CreatePivot();
            b.SetPosition(x, y, z);
            b.CollisionType = t;
            b.SetBox(-1, -1, -1, 2, 2, 2);
            return b;
        }

        public Model Wall(float x, float y, float z, int t)
        {
            var m = W.CreateModel();
            Tri(m.CreateSurface(), -20, -20, 0, -20, 40, 0, 40, -20, 0);
            m.SetPosition(x, y, z);
            m.CollisionType = t;
            return m;
        }

        public Model SmallWall(float x, float y, float z, int t)
        {
            var m = W.CreateModel();
            Tri(m.CreateSurface(), -2, -2, 0, -2, 4, 0, 4, -2, 0);
            m.SetPosition(x, y, z);
            m.CollisionType = t;
            return m;
        }

        /// <summary>s12/s13 <c>Plane</c>: a vertical wall through (ox, 0, oz) facing (nx, 0, nz), two big
        /// triangles.</summary>
        public Model VerticalWall(float nx, float nz, float ox, float oz, int t)
        {
            var m = W.CreateModel();
            var s = m.CreateSurface();
            float tx = -nz, tz = nx;
            Tri(s, ox - tx * 20, -20, oz - tz * 20, ox - tx * 20, 20, oz - tz * 20, ox + tx * 20, 20, oz + tz * 20);
            Tri(s, ox - tx * 20, -20, oz - tz * 20, ox + tx * 20, 20, oz + tz * 20, ox + tx * 20, -20, oz + tz * 20);
            m.CollisionType = t;
            return m;
        }

        public Model Mesh(float x, float y, float z, int t, params float[][] tris)
        {
            var m = W.CreateModel();
            var s = m.CreateSurface();
            foreach (var v in tris) Tri(s, v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7], v[8]);
            m.SetPosition(x, y, z);
            m.CollisionType = t;
            return m;
        }
    }

    // ---------------------------------------------------------------- comparison

    static string? Mismatch(string expected, string actual)
    {
        var loose = expected.StartsWith('~');
        var text = loose ? expected[1..] : expected;
        var isFloat = float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var e)
            && (text.Contains('.') || text.Contains('e') || text is "NaN" or "Infinity" or "-Infinity");
        if (!isFloat) return expected == actual ? null : $"expected {expected}, got {actual}";
        if (!float.TryParse(actual, NumberStyles.Float, CultureInfo.InvariantCulture, out var a))
            return $"expected {expected}, got {actual}";
        bool ok;
        if (float.IsNaN(e)) ok = float.IsNaN(a);
        else if (loose || (!ReferenceMaths.Exact && float.IsFinite(e) && float.IsFinite(a))) ok = MathF.Abs(a - e) <= 1e-4f * MathF.Max(1, MathF.Abs(e));   // see ReferenceMaths
        else if (e == 0) ok = a == 0;
        else ok = Sig6(e) == Sig6(a);
        return ok ? null : $"expected {expected}, got {actual}";
    }

    static string Sig6(float v) => v.ToString("E5", CultureInfo.InvariantCulture);

    static void AssertPrinted(string expected, string actual)
    {
        var e = expected.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var a = actual.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var errors = new List<string>();
        for (var n = 0; n < Math.Max(e.Length, a.Length); n++)
        {
            var el = n < e.Length ? e[n] : "(none)";
            var al = n < a.Length ? a[n] : "(none)";
            var et = el.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var at = al.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (et.Length != at.Length)
            {
                errors.Add($"line {n + 1}: expected [{el}], got [{al}]");
                continue;
            }
            for (var k = 0; k < et.Length; k++)
                if (Mismatch(et[k], at[k]) is { } m)
                    errors.Add($"line {n + 1} [{el}] token {k}: {m}");
        }
        Assert.True(errors.Count == 0, string.Join("\n", errors.Take(400)));
    }

    // ---------------------------------------------------------------- x87: degenerate triangles, degenerate motion

    [Fact]
    public void X1_zero_area_triangles_are_never_hit_and_nearer_real_triangles_still_are()
    {
        var p = new Probe();
        p.Reg(p.Mesh(0, 0, 0, 11, [-1, 0, 0, 0, 0, 0, 1, 0, 0]), "m1");
        p.Reg(p.Mesh(10, 0, 0, 12, [-1, -1, 0, -1, -1, 0, 1, 1, 0]), "m2");
        p.Reg(p.Mesh(20, 0, 0, 13, [-1, 0, 0, 0, 0, 0, 1, 0, 0], [-2, -2, 1, -2, 4, 1, 4, -2, 1]), "m3");
        p.Reg(p.Mesh(30, 0, 0, 14, [-2, -2, 1, -2, 4, 1, 4, -2, 1], [-1, 0, 0, 0, 0, 0, 1, 0, 0]), "m4");
        p.Reg(p.Mesh(40, 0, 0, 15, [-2, -2, 1, -2, 4, 1, 4, -2, 1], [-1, -1, 0, -1, -1, 0, 1, 1, 0], [-2, -2, 3, -2, 4, 3, 4, -2, 3]), "m5");
        for (var k = 1; k <= 5; k++)
        {
            var b = p.W.CreatePivot();
            b.SetPosition((k - 1) * 10, 0, -2);
            b.CollisionType = k;
            b.SetRadius(0.5f);
            p.Reg(b, "p" + k);
            p.W.Collisions(k, 10 + k, 2, 1);
        }
        for (var k = 1; k <= 5; k++) p[5 + k].Translate(0, 0, 4);
        p.U("move 4");
        for (var k = 1; k <= 5; k++) p[5 + k].Translate(0, 0, 1);
        p.U("move 1");
        AssertPrinted(X1Printed, p.Output);
    }

    [Fact]
    public void X2_still_overlapping_radius_zero_and_NaN_motion()
    {
        var p = new Probe();
        p.Reg(p.Ball(0, 0, 0, 10, 1), "dS1");
        p.Reg(p.Ball(100, 0, 1, 10, 1), "dS2");
        p.Reg(p.Ball(200, 0, 1.5f, 10, 1), "dS3");
        p.Reg(p.Wall(0, 100, 0, 11), "dW");
        p.Reg(p.Boxy(0, 200, 1.5f, 12), "dB");
        p.Reg(p.Ball(300, 0, 1, 13, 0), "dS0");
        var nan = MathF.Sqrt(-1);
        p.Print("nan " + Probe.F(nan));
        p.Reg(p.Ball(0.5f, 0, 0, 1, 1), "still");
        p.W.Collisions(1, 10, 1, 1);
        p.Reg(p.Ball(100, 0, 0, 2, 1), "ovS+");
        p.Reg(p.Ball(100.5f, 0, 0, 2, 1), "ovS-");
        p.W.Collisions(2, 10, 1, 2);
        p.Reg(p.Ball(0, 100, -0.5f, 3, 1), "ovW");
        p.Reg(p.Ball(5, 100, -0.9995f, 3, 1), "ovW2");
        p.W.Collisions(3, 11, 2, 2);
        p.Reg(p.Ball(0, 200, 0, 4, 1), "ovB");
        p.W.Collisions(4, 12, 3, 2);
        p.Reg(p.Ball(200, 0, 0, 5, 0), "r0S");
        p.Reg(p.Ball(300, 0, 0, 5, 0), "r0S0");
        p.Reg(p.Ball(10, 100, -2, 5, 0), "r0W");
        p.Reg(p.Ball(0, 200, -2, 5, 0), "r0B");
        p.W.Collisions(5, 10, 1, 1);
        p.W.Collisions(5, 13, 1, 1);
        p.W.Collisions(5, 11, 2, 1);
        p.W.Collisions(5, 12, 3, 1);
        p.Reg(p.Ball(400, 0, -2, 6, 1), "nanS");
        p.Reg(p.Ball(400, 0, 0, 10, 1), "dS4");
        p.Reg(p.Ball(20, 100, -2, 6, 1), "nanW");
        p.Reg(p.Ball(10, 200, -2, 6, 1), "nanB");
        p.Reg(p.Boxy(10, 200, 0, 12), "dB2");
        p.W.Collisions(6, 10, 1, 1);
        p.W.Collisions(6, 11, 2, 1);
        p.W.Collisions(6, 12, 3, 1);
        p.U("setup");
        p[8].Translate(0, 0, 0.1f);
        p[9].Translate(0, 0, -0.1f);
        p[10].Translate(0, 0, 0.1f);
        p[11].Translate(0, 0, 0.1f);
        p[12].Translate(0, 0, 0.1f);
        for (var k = 13; k <= 16; k++) p[k].Translate(0, 0, 3);
        p[17].Translate(0, nan, 3);
        p[19].Translate(0, 0, nan);
        p[20].Translate(nan, nan, nan);
        p.U("move");
        AssertPrinted(X2Printed, p.Output);
    }

    [Fact]
    public void X3_NaN_radius_NaN_destination_and_an_infinite_move()
    {
        var p = new Probe();
        var nan = MathF.Sqrt(-1);
        var inf = 1000000000.0f;
        inf = inf * inf * inf * inf * inf;
        p.Print("inf " + Probe.F(inf));
        p.Reg(p.SmallWall(0, 0, 0, 10), "wall");
        p.Reg(p.Ball(10, 0, 0, 11, 1), "ball");
        p.Reg(p.Boxy(20, 0, 0, 12), "box");
        var dn = p.Ball(30, 0, 0, 11, 1);
        dn.SetPosition(30, nan, 0);
        p.Reg(dn, "nanDest");
        p.Reg(p.Ball(0, 0, -2, 1, 1), "rW").SetRadius(nan);
        p.Reg(p.Ball(10, 0, -3, 1, 1), "rS").SetRadius(nan);
        p.Reg(p.Ball(20, 0, -3, 1, 1), "rB").SetRadius(nan);
        p.Reg(p.Ball(30, 0, -3, 1, 1), "toNan");
        p.Reg(p.Ball(0.5f, 0.5f, -2, 1, 1), "infW");
        p.Reg(p.Ball(5, 0, -2, 1, 1), "ry").SetRadius(1, nan);
        p.W.Collisions(1, 10, 2, 1);
        p.W.Collisions(1, 11, 1, 1);
        p.W.Collisions(1, 12, 3, 1);
        for (var k = 5; k <= 8; k++) p[k].Translate(0, 0, 3);
        p[9].Translate(0, 0, inf);
        p[10].Translate(0, 0, 3);
        p.U("move");
        AssertPrinted(X3Printed, p.Output);
    }

    // ---------------------------------------------------------------- methods and responses

    [Fact]
    public void S1_sphere_to_sphere_with_each_response()
    {
        var p = new Probe();
        p.Reg(p.Ball(0, 0, 0, 10, 1), "dA");
        p.Reg(p.Ball(0, 0, -6, 1, 1), "stop");
        p.Reg(p.Ball(0.5f, 0, 6, 1, 1), "stopB");
        p.Reg(p.Ball(10, 0, 0, 10, 1), "dB");
        p.Reg(p.Ball(10.6f, 0, -6, 2, 1), "slide");
        p.Reg(p.Ball(20, 0, 0, 10, 1), "dC");
        p.Reg(p.Ball(20, 0.6f, -6, 3, 1), "noclimb");
        p.Reg(p.Ball(30, 0.6f, -6, 2, 1), "climb");
        p.Reg(p.Ball(30, 0, 0, 10, 1), "dD");
        p.Reg(p.Ball(40, 0, 0, 10, 2), "dE");
        p.Reg(p.Ball(40.3f, -0.4f, -6, 2, 0.5f), "small");
        p.W.Collisions(1, 10, 1, 1);
        p.W.Collisions(2, 10, 1, 2);
        p.W.Collisions(3, 10, 1, 3);
        for (var s = 1; s <= 4; s++)
        {
            p[2].Move(0, 0, 1.5f);
            p[3].Move(0, 0, -1.5f);
            for (var k = 5; k <= 8; k++)
                if (k != 6) p[k].Translate(0, 0, 1.5f);
            p[11].Translate(0, 0, 1.5f);
            p.U("step " + s);
        }
        AssertPrinted(S1Printed, p.Output);
    }

    [Fact]
    public void S2_sphere_to_polygons_cube_sphere_ramp_and_a_two_triangle_floor()
    {
        var p = new Probe();
        var c = p.W.CreateCube();
        c.CollisionType = 10;
        p.Reg(c, "cube");
        var sp = p.W.CreateSphere(8);
        sp.SetPosition(10, 0, 0);
        sp.CollisionType = 10;
        p.Reg(sp, "sph");
        p.Reg(p.Mesh(20, 0, 0, 10, [-2, 0, -2, -2, 0, 2, 2, 2, -2], [-2, 0, 2, 2, 2, 2, 2, 2, -2]), "ramp");
        var f = p.W.CreateModel();
        var s = f.CreateSurface();
        int v0 = s.AddVertex(-2, 0, -2), v1 = s.AddVertex(-2, 0, 2), v2 = s.AddVertex(2, 0, 2), v3 = s.AddVertex(2, 0, -2);
        s.AddTriangle(v0, v1, v2);
        s.AddTriangle(v0, v2, v3);
        f.SetPosition(40, 0, 0);
        f.CollisionType = 10;
        p.Reg(f, "floor");
        p.Reg(p.Ball(0.3f, 0.2f, -4, 1, 0.5f), "toCube");
        p.Reg(p.Ball(10.2f, 0.3f, -4, 1, 0.5f), "toSph");
        p.Reg(p.Ball(16.5f, 0.6f, 0.5f, 1, 0.5f), "toRamp");
        p.Reg(p.Ball(40.5f, 2, 0.7f, 1, 0.5f), "face");
        p.Reg(p.Ball(41, 2, 1, 1, 0.5f), "edge");
        p.Reg(p.Ball(42.3f, 2, -2.2f, 1, 0.5f), "corner");
        p.Reg(p.Ball(46, 0.5f, 0, 1, 0.5f), "side");
        p.W.Collisions(1, 10, 2, 2);
        for (var st = 1; st <= 3; st++)
        {
            p[5].Translate(0, 0, 1.5f);
            p[6].Translate(0, -0.1f, 1.5f);
            p[7].Translate(1.5f, 0, 0);
            for (var k = 8; k <= 10; k++) p[k].Translate(0, -0.9f, 0);
            p[11].Translate(-1.5f, 0, 0);
            p.U("step " + st);
        }
        AssertPrinted(S2Printed, p.Output);
    }

    [Fact]
    public void S3_sphere_to_boxes_face_edge_corner_rotated_and_scaled()
    {
        var p = new Probe();
        p.Reg(p.Boxy(0, 0, 0, 10), "box");
        var b2 = p.Boxy(10, 0, 0, 10);
        b2.SetRotation(0, 30, 0);
        b2.SetScale(2, 1, 0.5f);
        p.Reg(b2, "rbox");
        var b3 = p.W.CreatePivot();
        b3.SetPosition(20, 0, 0);
        b3.CollisionType = 11;
        b3.SetBox(0, 0, 0, 1, 2, 3);
        p.Reg(b3, "obox");
        p.Reg(p.Ball(0.2f, 0.3f, -4, 1, 0.5f), "face");
        p.Reg(p.Ball(1.2f, 0, -4, 1, 0.5f), "edge");
        p.Reg(p.Ball(1.3f, 1.3f, -4, 1, 0.5f), "corner");
        p.Reg(p.Ball(10.5f, 0.2f, -4, 1, 0.5f), "rot");
        p.Reg(p.Ball(23, 1, 1, 2, 0.5f), "stopX");
        p.W.Collisions(1, 10, 3, 2);
        p.W.Collisions(2, 11, 3, 1);
        for (var st = 1; st <= 3; st++)
        {
            for (var k = 4; k <= 7; k++) p[k].Translate(0, 0, 1.5f);
            p[8].Translate(-1.5f, 0.1f, 0.2f);
            p.U("step " + st);
        }
        AssertPrinted(S3Printed, p.Output);
    }

    [Fact]
    public void S4_sliding_into_a_corner_and_on_a_slope_with_responses_2_and_3()
    {
        var p = new Probe();
        p.Reg(p.Wall(0, 0, 0, 10), "wallA");
        p.Reg(p.Mesh(3, 0, 0, 10, [0, -20, -20, 0, -20, 40, 0, 40, -20]), "wallB");
        p.Reg(p.Mesh(100, 0, 0, 10, [-10, -5, -10, -10, -5, 10, 10, 5, -10], [-10, -5, 10, 10, 5, 10, 10, 5, -10]), "slope");
        p.Reg(p.Ball(0, 0, -2, 1, 1), "corner");
        p.Reg(p.Ball(100, 1.2f, 0, 1, 1), "up2");
        p.Reg(p.Ball(100, 1.2f, 4, 2, 1), "up3");
        p.Reg(p.Ball(104, 3.5f, -4, 1, 1), "fall2");
        p.Reg(p.Ball(104, 3.5f, -8, 2, 1), "fall3");
        p.W.Collisions(1, 10, 2, 2);
        p.W.Collisions(2, 10, 2, 3);
        for (var st = 1; st <= 4; st++)
        {
            p[4].Translate(0.8f, 0, 1.1f);
            p[5].Translate(1, 0, 0);
            p[6].Translate(1, 0, 0);
            p[7].Translate(0, -1, 0);
            p[8].Translate(0, -1, 0);
            p.U("step " + st);
        }
        AssertPrinted(S4Printed, p.Output);
    }

    [Fact]
    public void S5_ellipsoids_against_a_floor_a_sphere_and_a_box()
    {
        var p = new Probe();
        p.Reg(p.Mesh(0, 0, 0, 10, [-20, 0, -20, -20, 0, 20, 20, 0, 20], [-20, 0, -20, 20, 0, 20, 20, 0, -20]), "floor");
        p.Reg(p.Ball(30, 0, 0, 10, 1), "dS");
        p.Reg(p.Boxy(50, 0, 0, 10), "dB");
        p.Reg(p.Ball(0, 3, 0, 1, 1), "flat").SetRadius(1, 0.5f);
        p.Reg(p.Ball(5, 3, 0, 1, 1), "tall").SetRadius(0.5f, 2);
        p.Reg(p.Ball(10, 3, 0, 1, 1), "round").SetRadius(0.7f, 0);
        p.Reg(p.Ball(30.3f, 0.2f, -4, 2, 1), "toS").SetRadius(1, 0.5f);
        p.Reg(p.Ball(50.2f, 0.4f, -4, 3, 1), "toB").SetRadius(0.5f, 1.5f);
        p.W.Collisions(1, 10, 2, 2);
        p.W.Collisions(2, 10, 1, 2);
        p.W.Collisions(3, 10, 3, 2);
        for (var st = 1; st <= 3; st++)
        {
            for (var k = 4; k <= 6; k++) p[k].Translate(0.1f, -1.2f, 0);
            p[7].Translate(0, 0, 1.5f);
            p[8].Translate(0, 0, 1.5f);
            p.U("step " + st);
        }
        AssertPrinted(S5Printed, p.Output);
    }

    [Fact]
    public void S6_a_type_colliding_with_itself()
    {
        var p = new Probe();
        p.Reg(p.Ball(0, 0, -3, 1, 1), "a");
        p.Reg(p.Ball(0.4f, 0, 3, 1, 1), "b");
        p.Reg(p.Ball(5, 0, 0, 1, 1), "rest");
        p.Reg(p.Ball(5, 0, -4, 1, 1), "c");
        p.W.Collisions(1, 1, 1, 2);
        for (var st = 1; st <= 3; st++)
        {
            p[1].Translate(0, 0, 1);
            p[2].Translate(0, 0, -1);
            p[4].Translate(0, 0, 1.2f);
            p.U("step " + st);
        }
        AssertPrinted(S6Printed, p.Output);
    }

    [Fact]
    public void S7_moving_rotated_and_scaled_targets()
    {
        var p = new Probe();
        var c1 = p.W.CreateCube();
        c1.CollisionType = 10;
        p.Reg(c1, "early");
        p.Reg(p.Ball(0, 0, -4, 1, 0.5f), "s1");
        p.Reg(p.Ball(10, 0, -4, 1, 0.5f), "s2");
        var c2 = p.W.CreateCube();
        c2.SetPosition(10, 0, 0);
        c2.CollisionType = 10;
        p.Reg(c2, "late");
        var c3 = p.W.CreateCube();
        c3.SetPosition(20, 0, 0);
        c3.SetRotation(0, 45, 0);
        c3.SetScale(1, 2, 1);
        c3.CollisionType = 10;
        p.Reg(c3, "rotsc");
        p.Reg(p.Ball(20.3f, 0.5f, -5, 1, 0.5f), "s3");
        var sp = p.W.CreateSphere(8);
        sp.SetPosition(30, 0, 0);
        sp.SetScale(2, 1, 1);
        sp.CollisionType = 11;
        p.Reg(sp, "scsph");
        p.Reg(p.Ball(31.4f, 0.2f, -5, 1, 0.5f), "s4");
        var c5 = p.Ball(40, 0, 0, 11, 1);
        c5.SetScale(3, 3, 3);
        p.Reg(c5, "scball");
        p.Reg(p.Ball(40, 0, -5, 2, 0.5f), "s5");
        p.W.Collisions(1, 10, 2, 2);
        p.W.Collisions(1, 11, 2, 2);
        p.W.Collisions(2, 11, 1, 1);
        for (var st = 1; st <= 4; st++)
        {
            c1.Translate(0, 0, -0.3f);
            c2.Translate(0, 0, -0.3f);
            p[2].Translate(0, 0, 0.6f);
            p[3].Translate(0, 0, 0.6f);
            for (var k = 6; k <= 10; k += 2) p[k].Translate(0, 0, 1.2f);
            p.U("step " + st);
        }
        AssertPrinted(S7Printed, p.Output);
    }

    [Fact]
    public void S8_a_child_collides_after_its_parent_moved()
    {
        var p = new Probe();
        p.Reg(p.Wall(0, 0, 0, 10), "wall");
        var par = p.W.CreatePivot();
        par.SetPosition(0, 0, -3);
        p.Reg(par, "parent");
        var ch = p.W.CreatePivot(par);
        ch.SetPosition(0.5f, 0, 0);
        ch.CollisionType = 1;
        ch.SetRadius(1);
        p.Reg(ch, "child");
        var p2 = p.W.CreatePivot();
        p2.SetPosition(10, 0, -3);
        p2.CollisionType = 1;
        p2.SetRadius(1);
        p.Reg(p2, "cparent");
        var ch2 = p.W.CreatePivot(p2);
        ch2.SetPosition(0, 0, 1);
        ch2.CollisionType = 1;
        ch2.SetRadius(0.5f);
        p.Reg(ch2, "cchild");
        var p3 = p.W.CreatePivot();
        p3.SetPosition(20, 0, -3);
        p3.SetScale(2, 2, 2);
        p3.SetRotation(0, 30, 0);
        p.Reg(p3, "sparent");
        var ch3 = p.W.CreatePivot(p3);
        ch3.SetPosition(0.25f, 0, 0);
        ch3.CollisionType = 1;
        ch3.SetRadius(1);
        p.Reg(ch3, "schild");
        p.W.Collisions(1, 10, 2, 2);
        for (var st = 1; st <= 3; st++)
        {
            par.Translate(0, 0, 1);
            p2.Translate(0.1f, 0, 1);
            p3.Translate(0, 0, 1);
            p.U("step " + st);
            p.Print($"local {Probe.F(ch.GetX())} {Probe.F(ch.GetY())} {Probe.F(ch.GetZ())} / {Probe.F(ch2.GetX())} {Probe.F(ch2.GetY())} " +
                    $"{Probe.F(ch2.GetZ())} / {Probe.F(ch3.GetX())} {Probe.F(ch3.GetY())} {Probe.F(ch3.GetZ())}");
        }
        AssertPrinted(S8Printed, p.Output);
    }

    // ---------------------------------------------------------------- rules, resets, hiding, freeing

    [Fact]
    public void S9_a_rule_added_twice_ClearCollisions_and_Collided()
    {
        var p = new Probe();
        var c = p.W.CreateCube();
        c.CollisionType = 10;
        p.Reg(c, "cube");
        p.Reg(p.Wall(10, 0, 0, 11), "wall");
        p.Reg(p.Ball(0.5f, 0, -5, 1, 0.5f), "a");
        p.Reg(p.Ball(10, 0, -5, 1, 0.5f), "b");
        p.W.Collisions(1, 10, 1, 1);
        p.W.Collisions(1, 10, 2, 2);
        p.W.Collisions(1, 11, 2, 2);
        p.Print($"type {p[3].CollisionType} {p[1].CollisionType} {p[2].CollisionType}");
        for (var st = 1; st <= 2; st++)
        {
            p[3].Translate(0, 0, 2);
            p[4].Translate(0, 0, 2);
            p.U("step " + st);
            p.Print($"collided {p.Who(p[3].Collided(10))} {p.Who(p[3].Collided(11))} {p.Who(p[4].Collided(11))} {p.Who(p[2].Collided(1))}");
        }
        p.W.ClearCollisions();
        p[3].SetPosition(0.5f, 0, -3);
        p[3].Reset();
        p[4].SetPosition(10, 0, -3);
        p[4].Reset();
        p[3].Translate(0, 0, 2);
        p[4].Translate(0, 0, 2);
        p.U("cleared");
        p.W.Collisions(1, 10, 2, 1);
        p[3].Translate(0, 0, 1);
        p[4].Translate(0, 0, 4);
        p.U("new rule");
        AssertPrinted(S9Printed, p.Output);
    }

    [Fact]
    public void S10_Reset_and_CollisionType_reset_the_sweep_and_the_recursive_type()
    {
        var p = new Probe();
        for (var k = 0; k < 5; k++) p.Reg(p.SmallWall(k * 5, 0, 0, 10), "w" + k * 5);
        p.Reg(p.Ball(0, 0, -2, 1, 1), "reset");
        p.Reg(p.Ball(5, 0, -2, 1, 1), "noreset");
        p.Reg(p.Ball(10, 0, -2, 1, 1), "retype");
        var par = p.W.CreatePivot();
        par.SetPosition(15, 0, -2);
        p.Reg(par, "par");
        var k1 = p.W.CreatePivot(par);
        k1.SetPosition(0, 0, 0);
        k1.SetRadius(0.5f);
        p.Reg(k1, "kid1");
        var k2 = p.W.CreatePivot(k1);
        k2.SetPosition(5, 0, 0);
        p.Reg(k2, "kid2");
        p.W.Collisions(1, 10, 2, 1);
        p.U("start");
        p[6].SetPosition(0, 0, 3);
        p[6].Reset();
        p[7].SetPosition(5, 0, 3);
        p[8].SetPosition(10, 0, 3);
        p[8].CollisionType = 1;
        par.SetCollisionType(1, recursive: true);
        p.Print($"types {par.CollisionType} {k1.CollisionType} {k2.CollisionType}");
        p.U("teleported");
        p[6].SetPosition(0, 0, -2);
        p[7].SetPosition(5, 0, -2);
        p[8].SetPosition(10, 0, -2);
        p.U("back");
        par.SetPosition(15, 0, 3);
        p.U("parent through");
        par.SetPosition(15, 0, -2);
        par.CollisionType = 0;
        p.U("parent untyped");
        par.SetCollisionType(0, recursive: true);
        par.SetPosition(15, 0, 3);
        p.U("untyped");
        AssertPrinted(S10Printed, p.Output);
    }

    [Fact]
    public void S11_a_freed_destination_hidden_destinations_and_hidden_entities_keeping_records()
    {
        var p = new Probe();
        p.Reg(p.SmallWall(0, 0, 0, 10), "wall");
        var w2 = p.Reg(p.SmallWall(10, 0, 0, 10), "wall2");
        var d = p.Reg(p.Ball(20, 0, 0, 11, 1), "ball");
        p.Reg(p.Ball(10, 0, -2, 1, 1), "toHid");
        p.Reg(p.Ball(20, 0, -4, 1, 1), "toBall");
        p.Reg(p.Ball(0, 0, -2, 1, 1), "hid");
        p.W.Collisions(1, 10, 2, 1);
        p.W.Collisions(1, 11, 1, 1);
        p[4].Translate(0, 0, 1.5f);
        p[5].Translate(0, 0, 3);
        p[6].Translate(0, 0, 1.5f);
        p.U("first");
        d.Free();
        p.Kill(3);
        p.Show(p[5]);
        // the record keeps the freed entity (CollisionEntity is still its handle); Collided skips it
        p.Print($"after free {(p[5].Collided(11) == d ? 1 : 0)} {(p[5].Collisions[0].Entity == d ? 1 : 0)}");
        Assert.True(p[5].Collisions[0].Entity.IsFreed);
        w2.Hidden = true;
        p[6].Hidden = true;
        p[4].SetPosition(10, 0, -2);
        p[4].Translate(0, 0, 3);
        p[5].Translate(0, 0, 3);
        p.U("hidden");
        AssertPrinted(S11Printed, p.Output);
    }

    // ---------------------------------------------------------------- the hit limit and ties

    [Fact]
    public void S12_wedges_and_corners_within_the_hit_limit()
    {
        var p = new Probe();
        p.Reg(p.VerticalWall(-0.98f, -0.2f, 0, 0, 10), "wL");
        p.Reg(p.VerticalWall(0.98f, -0.2f, 0, 0, 10), "wR");
        p.Reg(p.Ball(0, 0, -8, 1, 1), "wedge");
        p.Reg(p.Ball(0.05f, 0.1f, -8, 1, 1), "wedge2");
        p.Reg(p.Mesh(0, 0, 0, 11, [20, 0, -20, 20, 0, 20, 40, 0, 20], [20, 0, -20, 40, 0, 20, 40, 0, -20]), "floor");
        p.Reg(p.VerticalWall(0, -1, 30, 0, 11), "wZ");
        p.Reg(p.VerticalWall(-1, 0, 33, 0, 11), "wX");
        p.Reg(p.Ball(30, 1.5f, -3, 2, 1), "corner");
        p.W.Collisions(1, 10, 2, 2);
        p.W.Collisions(2, 11, 2, 2);
        p.W.Collisions(3, 11, 2, 3);
        p.Reg(p.Ball(25, 1.2f, -5, 3, 1), "diag");
        for (var st = 1; st <= 4; st++)
        {
            p[3].Translate(0, 0, 3);
            p[4].Translate(0, 0, 3);
            p[8].Translate(1, -1, 1.2f);
            p[9].Translate(0.3f, -0.4f, 2.5f);
            p.U("step " + st);
        }
        AssertPrinted(S12Printed, p.Output);
    }

    static float BlitzSin(float degrees) => (float)Math.Sin(degrees * 0.0174532925199432957692369076848861f);

    static float BlitzCos(float degrees) => (float)Math.Cos(degrees * 0.0174532925199432957692369076848861f);

    [Fact]
    public void S13_ten_hits_in_one_update_put_the_source_back_where_it_started()
    {
        var p = new Probe();
        var b = p.W.CreateSphere(32);
        MeshOps.Flip(b);
        MeshOps.Scale(b, 5, 5, 5);
        b.CollisionType = 10;
        p.Reg(b, "bowl");
        p.Reg(p.Ball(0, 0, -4.4f, 1, 0.5f), "slider");
        p.Reg(p.Ball(0, 0, -4.4f, 1, 0.5f), "slider2");
        p.W.Collisions(1, 10, 2, 2);
        p[2].Translate(6, 0, 0.3f);
        p[3].Translate(2, 0, 0);
        p.U("slide");
        var a = 0.0004f;
        float sin = BlitzSin(a * 57.29578f), cos = BlitzCos(a * 57.29578f);
        var pl = p.VerticalWall(-sin, -cos, 0, 0, 11);
        pl.SetPosition(100, 0, 0);
        p.Reg(pl, "pL");
        var pr = p.VerticalWall(sin, -cos, 0, 0, 11);
        pr.SetPosition(100, 0, 0);
        p.Reg(pr, "pR");
        p.Reg(p.Ball(100.3f, 0, -6, 2, 1), "sq1");
        p.Reg(p.Ball(99.6f, 0, -6, 2, 1), "sq2");
        p.Reg(p.Ball(100, 0, -6, 2, 1), "sq3");
        p.W.Collisions(2, 11, 2, 2);
        for (var st = 1; st <= 3; st++)
        {
            p[6].Translate(-0.5f, 0, 3);
            p[7].Translate(0.5f, 0, 3);
            p[8].Translate(0, 0, 3);
            p.U("squish " + st);
        }
        AssertPrinted(S13Printed, p.Output);
    }

    [Fact]
    public void T1_equal_time_hits_at_a_triangle_vertex_a_box_corner_and_a_box_edge()
    {
        var p = new Probe();
        p.Reg(p.Mesh(0, 0, 0, 10, [0, 0, 0, 0, 0, 2, 2, 0, 0]), "tri");
        p.Reg(p.Boxy(10, 0, 0, 11), "box");
        p.Reg(p.Ball(-0.3f, 2, -0.3f, 1, 0.5f), "vtx");
        p.Reg(p.Ball(-0.5f, 1, 0.6f, 1, 0.5f), "edgeV");
        p.Reg(p.Ball(12.5f, 2.5f, 2.5f, 1, 0.5f), "bcorner");
        p.Reg(p.Ball(12, 2, 0.3f, 1, 0.5f), "bedge");
        p.W.Collisions(1, 10, 2, 1);
        p.W.Collisions(1, 11, 3, 1);
        p[3].Translate(0, -3, 0);
        p[4].Translate(0, -3, 0);
        p[5].Translate(-2, -2, -2);
        p[6].Translate(-2, -2, 0);
        p.U("hit");
        AssertPrinted(T1Printed, p.Output);
    }

    [Fact]
    public void S14_box_method_with_response_3_and_a_nearer_sphere_or_box_hit_found_after_a_polygon_hit()
    {
        var p = new Probe();
        p.Reg(p.Boxy(0, 0, 0, 12), "b1");
        var b2 = p.Reg(p.Boxy(10, 0, 0, 12), "b2");
        b2.SetRotation(0, 30, 0);
        var r1 = p.Reg(p.Ball(-3, 0, 0.5f, 1, 0.5f), "r1");
        var r2 = p.Reg(p.Ball(10, 3, -1, 1, 0.5f), "r2");
        var r3 = p.Reg(p.Ball(7, 0, -1, 1, 0.5f), "r3");
        p.W.Collisions(1, 12, 3, 3);
        r1.Translate(3, 0, 1);
        r2.Translate(1, -2, 0.5f);
        r3.Translate(3, 0, 2);
        p.U("box slide xz");
        r2.Translate(1, -1, 1);
        p.U("box slide xz again");
        // the C++ keeps one Collision per pass: the sphere and box tests do not reset its surface and triangle, so the
        // nearer sphere/box hit found after the wall keeps the wall's surface (printed -1: not the pivot's) and index 0
        p.Reg(p.Wall(100, 0, 5, 11), "w");
        p.Reg(p.Ball(100, 0, 3, 13, 1), "s");
        p.Reg(p.Wall(200, 0, 5, 11), "w2");
        p.Reg(p.Boxy(200, 0, 3, 12), "bx");
        var q = p.Reg(p.Ball(100, 0, 0, 2, 0.5f), "q");
        var q2 = p.Reg(p.Ball(200, 0, 0, 2, 0.5f), "q2");
        p.W.Collisions(2, 11, 2, 1);
        p.W.Collisions(2, 13, 1, 1);
        p.W.Collisions(2, 12, 3, 1);
        q.Translate(0, 0, 6);
        q2.Translate(0, 0, 6);
        p.U("polygon then nearer sphere/box");
        AssertPrinted(S14Printed, p.Output);
    }

    [Fact]
    public void S15_squeezed_between_a_floor_and_a_ceiling_goes_back_to_where_it_started()
    {
        var p = new Probe();
        Model Flat(float x, float y, bool up)
        {
            var m = up ? p.Mesh(x, y, 0, 11, [-20, 0, -20, -20, 0, 40, 40, 0, -20])
                       : p.Mesh(x, y, 0, 11, [-20, 0, -20, 40, 0, -20, -20, 0, 40]);
            return m;
        }
        p.Reg(Flat(0, 0, true), "f1");
        p.Reg(Flat(0, 2.0005f, false), "c1");
        p.Reg(Flat(100, 0, true), "f2");
        p.Reg(Flat(100, 2.01f, false), "c2");
        var a = p.Reg(p.Ball(0, 0.9995f, 0, 1, 1), "a");
        var b = p.Reg(p.Ball(100, 0.9995f, 0, 1, 1), "b");
        p.W.Collisions(1, 11, 2, 2);
        a.Translate(1, -0.1f, 0);
        b.Translate(1, -0.1f, 0);
        p.U("squeeze");
        AssertPrinted(S15Printed, p.Output);
    }

    [Fact]
    public void Enumerating_the_collision_list_across_an_update_throws()
    {
        var p = new Probe();
        p.Ball(0, 0, 3, 10, 1);
        var e = p.Ball(0, 0, 0, 1, 1);
        p.W.Collisions(1, 10, 1, 1);
        e.Translate(0, 0, 2);
        p.W.Update();
        Assert.Single(e.Collisions);
        var en = e.Collisions.GetEnumerator();
        p.W.Update();   // clears the list at e's turn
        Assert.Throws<InvalidOperationException>(() => en.MoveNext());
    }

    // ---------------------------------------------------------------- engine contract

    [Fact]
    public void Defaults_are_Blitz3Ds()
    {
        var w = new World();
        var e = w.CreatePivot();
        Assert.Equal(0, e.CollisionType);
        Assert.Equal(1, e.RadiusX);
        Assert.Equal(1, e.RadiusY);
        Assert.Empty(e.Collisions);
        Assert.Null(e.Collided(0));
        e.SetRadius(2);
        Assert.Equal((2f, 2f), (e.RadiusX, e.RadiusY));
        e.SetRadius(2, 3);
        Assert.Equal((2f, 3f), (e.RadiusX, e.RadiusY));
    }

    [Fact]
    public void Types_outside_0_to_999_are_refused()
    {
        var w = new World();
        var e = w.CreatePivot();
        Assert.Throws<ArgumentOutOfRangeException>(() => e.CollisionType = 1000);
        Assert.Throws<ArgumentOutOfRangeException>(() => e.SetCollisionType(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => w.Collisions(1000, 1, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => w.Collisions(1, -1, 1, 1));
        e.CollisionType = 999;
        w.Collisions(999, 0, 1, 1);
        w.Update();
    }

    [Fact]
    public void Unknown_methods_never_hit_and_unknown_responses_slide_without_a_length_limit()
    {
        // world.cpp hitTest returns false for any other method; any response but 1, 2, 3 slides with no clamp
        var w = new World();
        var wall = w.CreateModel();
        Probe.Tri(wall.CreateSurface(), -20, -20, 0, -20, 40, 0, 40, -20, 0);
        wall.CollisionType = 10;
        var a = w.CreatePivot();
        a.SetPosition(0, 0, -2);
        a.CollisionType = 1;
        var b = w.CreatePivot();
        b.SetPosition(5, 0, -2);
        b.CollisionType = 2;
        w.Collisions(1, 10, 7, 1);
        w.Collisions(2, 10, 2, 0);
        a.Translate(0, 0, 3);
        b.Translate(0.5f, 0, 3);
        w.Update();
        Assert.Empty(a.Collisions);
        Assert.Equal(1, a.GetZ(), 5);
        Assert.Single(b.Collisions);
        Assert.Equal(-1.001f, b.GetZ(), 5);
    }

    [Fact]
    public void Copies_keep_type_radius_and_box_and_start_without_collisions()
    {
        var w = new World();
        var wall = w.CreateModel();
        Probe.Tri(wall.CreateSurface(), -20, -20, 0, -20, 40, 0, 40, -20, 0);
        wall.CollisionType = 10;
        var a = w.CreatePivot();
        a.SetPosition(0, 0, -2);
        a.CollisionType = 1;
        a.SetRadius(0.5f, 0.25f);
        a.SetBox(0, 0, 0, 1, 1, 1);
        w.Collisions(1, 10, 2, 1);
        a.Translate(0, 0, 3);
        w.Update();
        Assert.Single(a.Collisions);
        var c = a.Copy();
        Assert.Equal(1, c.CollisionType);
        Assert.Equal((0.5f, 0.25f), (c.RadiusX, c.RadiusY));
        Assert.Equal(a.CollisionBoxMin, c.CollisionBoxMin);
        Assert.Equal(new Vector3(1, 1, 1), c.CollisionBoxMax);
        Assert.Empty(c.Collisions);
    }

    [Fact]
    public void Showing_and_reparenting_clear_the_list_as_Blitz3Ds_reset()
    {
        var w = new World();
        var wall = w.CreateModel();
        Probe.Tri(wall.CreateSurface(), -20, -20, 0, -20, 40, 0, 40, -20, 0);
        wall.CollisionType = 10;
        var a = w.CreatePivot();
        a.SetPosition(0, 0, -2);
        a.CollisionType = 1;
        w.Collisions(1, 10, 2, 1);
        a.Translate(0, 0, 3);
        w.Update();
        Assert.Single(a.Collisions);
        Assert.Single(wall.Collisions);
        a.Hidden = false;   // ShowEntity resets
        Assert.Empty(a.Collisions);
        wall.Parent = w.CreatePivot();   // EntityParent with global 0 resets
        Assert.Empty(wall.Collisions);
    }

    [Fact]
    public void A_freed_entity_refuses_its_collision_members()
    {
        var w = new World();
        var e = w.CreatePivot();
        e.Free();
        Assert.Throws<ObjectDisposedException>(() => e.CollisionType);
        Assert.Throws<ObjectDisposedException>(() => e.SetRadius(1));
        Assert.Throws<ObjectDisposedException>(() => e.SetBox(0, 0, 0, 1, 1, 1));
        Assert.Throws<ObjectDisposedException>(() => e.Reset());
        Assert.Throws<ObjectDisposedException>(() => e.Collisions);
        Assert.Throws<ObjectDisposedException>(() => e.Collided(1));
    }

    [Fact]
    public void An_update_with_collisions_allocates_nothing_once_warm()
    {
        var p = new Probe();
        var f = p.Mesh(0, 0, 0, 10, [-20, 0, -20, -20, 0, 20, 20, 0, 20], [-20, 0, -20, 20, 0, 20, 20, 0, -20]);
        var s = p.Ball(0, 0, 0, 10, 1);
        var balls = new List<Entity>();
        for (var k = 0; k < 10; k++) balls.Add(p.Ball(k * 3, 2, 0, 1, 1));
        p.W.Collisions(1, 10, 2, 2);
        p.W.Collisions(1, 10, 1, 2);
        p.W.Collisions(1, 1, 1, 2);
        void Step()
        {
            foreach (var b in balls) b.Translate(0.1f, -0.5f, 0);
            p.W.Update();
        }
        for (var k = 0; k < 50; k++) Step();
        // a round can catch the runtime's own work (tiered JIT) on this thread: one clean round of five is enough
        var least = long.MaxValue;
        for (var round = 0; round < 5 && least != 0; round++)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var k = 0; k < 20; k++) Step();
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        Assert.Equal(0, least);
        Assert.NotEmpty(balls[0].Collisions);
        Assert.NotNull(f);
        Assert.NotNull(s);
    }
}
