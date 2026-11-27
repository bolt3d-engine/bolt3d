using System.Globalization;
using System.Numerics;
using System.Text;
using Bolt.Scene;
using static Bolt.Tests.Scene.Collision.PickingOracle;

namespace Bolt.Tests.Scene.Collision;

/// <summary>
/// Picking (world.cpp <c>traceRay</c>, <c>checkLOS</c> and the pick commands of bbblitz3d.cpp) against real Blitz3D.
/// Each oracle test builds, with the scene layer, the scene of one Blitz program in <see cref="PickingOracle"/>, makes
/// the same picks, prints the same lines through <see cref="Probe"/> and compares them with what Blitz3D 1.98 printed
/// (confirmed on Blitz3D 1.98, tools/BlitzOracle, 2026-11-26).
/// </summary>
/// <remarks>
/// Comparison as in <see cref="CollideLoopTests"/>: a printed float and ours are rounded to 6 significant digits and
/// compared as digit strings; a printed 0.0 demands exactly zero; NaN must be NaN; a value written <c>~v</c> is a
/// known x87 difference, checked to 4 significant digits (absolute 1e-4 near zero). Names, surfaces and triangle
/// indices compare exactly.
/// </remarks>
public class PickingTests
{
    // ---------------------------------------------------------------- the Blitz program's helpers, in C#

    /// <summary><see cref="PickingOracle.Header"/> in C#: registered entities, <c>P</c>, <c>Wall</c>, <c>Ball</c>,
    /// <c>Tri</c>.</summary>
    sealed class Probe
    {
        public readonly World W = new();
        readonly List<Entity> _ents = [];
        readonly List<string> _names = [];
        readonly StringBuilder _out = new();

        public Probe() => W.SetDefaultViewport(0, 0, 320, 240);   // Graphics3D 320,240,0,2

        public T Reg<T>(T e, string name) where T : Entity
        {
            _ents.Add(e);
            _names.Add(name);
            return e;
        }

        /// <summary>Blitz <c>nNames=nNames-n</c>: forgets the last <paramref name="n"/> registered entities.</summary>
        public void Unreg(int n)
        {
            _ents.RemoveRange(_ents.Count - n, n);
            _names.RemoveRange(_names.Count - n, n);
        }

        public void Print(string s) => _out.Append(s).Append('\n');

        public string Output => _out.ToString();

        string Who(Entity? e)
        {
            if (e is null) return "0";
            var i = _ents.IndexOf(e);
            return i >= 0 ? _names[i] : "?";
        }

        string Surf(Surface? s)
        {
            if (s is null) return "0";
            for (var i = 0; i < _ents.Count; i++)
            {
                if (_ents[i] is not Model m) continue;
                for (var k = 0; k < m.Surfaces.Count; k++)
                    if (m.Surfaces[k] == s) return _names[i] + "." + (k + 1);
            }
            return "?";
        }

        static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);

        /// <summary>Blitz <c>P(label, e)</c>: the returned entity, then the <c>Picked…</c> values.</summary>
        public void P(string label, Entity? e)
        {
            var p = W.LastPick;
            Print($"{label} {Who(e)} {F(p.Position.X)} {F(p.Position.Y)} {F(p.Position.Z)} {F(p.Normal.X)} {F(p.Normal.Y)} " +
                  $"{F(p.Normal.Z)} {F(p.Time)} {Who(p.Entity)} {Surf(p.Surface)} {p.Triangle}");
        }

        public void P(string label, PickResult? r) => P(label, r?.Entity);

        /// <summary>Blitz <c>LinePick</c>.</summary>
        public PickResult? L(float x, float y, float z, float dx, float dy, float dz, float radius = 0) =>
            W.LinePick(new Vector3(x, y, z), new Vector3(dx, dy, dz), radius);

        /// <summary>P5's <c>V(label, a, b)</c>: <c>EntityVisible(a,b)</c> and <c>EntityVisible(b,a)</c>.</summary>
        public void V(string label, Entity a, Entity b) =>
            Print($"{label} {(b.IsVisibleFrom(a) ? 1 : 0)} {(a.IsVisibleFrom(b) ? 1 : 0)}");

        static void Tri(Surface s, float x0, float y0, float z0, float x1, float y1, float z1, float x2, float y2, float z2)
        {
            var a = s.AddVertex(x0, y0, z0);
            var b = s.AddVertex(x1, y1, z1);
            var c = s.AddVertex(x2, y2, z2);
            s.AddTriangle(a, b, c);
        }

        public Model Wall(float x, float y, float z, float h)
        {
            var m = W.CreateModel();
            var s = m.CreateSurface();
            Tri(s, -h, -h, 0, -h, h, 0, h, h, 0);
            Tri(s, -h, -h, 0, h, h, 0, h, -h, 0);
            m.SetPosition(x, y, z);
            return m;
        }

        public Pivot Ball(float x, float y, float z, float r)
        {
            var b = W.CreatePivot();
            b.SetPosition(x, y, z);
            b.SetRadius(r);
            b.SetPickMode(1);
            return b;
        }

        public Model Cube(float x, float y, float z, int mode, Entity? parent = null)
        {
            var c = W.CreateCube(parent);
            c.SetPosition(x, y, z);
            c.SetPickMode(mode);
            return c;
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
        else if (loose) ok = MathF.Abs(a - e) <= 1e-4f * MathF.Max(1, MathF.Abs(e));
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

    // ---------------------------------------------------------------- oracle programs

    [Fact]
    public void P1_each_mode_misses_radius_picks_starting_inside_and_degenerate_lines()
    {
        var p = new Probe();
        p.P("start", (Entity?)null);
        var sp = p.Reg(p.Ball(0, 0, 10, 2), "sp");
        p.Reg(p.Cube(10, 0, 10, 2), "cu");
        var bx = p.Reg(p.W.CreatePivot(), "bx");
        bx.SetPosition(20, 0, 10);
        bx.SetBox(-1, -2, -1, 2, 4, 2);
        bx.SetPickMode(3);
        p.Reg(p.Cube(30, 0, 10, 0), "no");
        p.Reg(p.Cube(40, 0, 10, 4), "m4");
        var pv = p.Reg(p.W.CreatePivot(), "pv");
        pv.SetPosition(50, 0, 10);
        pv.SetPickMode(2);
        p.P("sphere", p.L(0, 0, 0, 0, 0, 20));
        p.P("sphere-off", p.L(1, 1, 0, 0, 0, 20));
        p.P("cube", p.L(10, 0, 0, 0, 0, 20));
        p.P("cube-off", p.L(10.5f, -0.25f, 0, 0, 0, 20));
        p.P("cube-side", p.L(0, 0.5f, 9.5f, 20, 0, 0));
        p.P("box", p.L(20, 0, 0, 0, 0, 20));
        p.P("box-top", p.L(20.5f, 10, 10, 0, -20, 0));
        p.P("none", p.L(30, 0, 0, 0, 0, 20));
        p.P("mode4", p.L(40, 0, 0, 0, 0, 20));
        p.P("pivot2", p.L(50, 0, 0, 0, 0, 20));
        p.P("miss", p.L(100, 0, 0, 0, 0, 20));
        p.P("cube2", p.L(10, 0.5f, 0, 0, 0, 20));
        p.P("sphere-after-cube", p.L(0, 0, 0, 0, 0, 20));
        p.P("box-after-cube", p.L(20, 0, 0, 0, 0, 20));
        p.P("short", p.L(0, 0, 0, 0, 0, 7.9f));
        p.P("reach", p.L(0, 0, 0, 0, 0, 8.1f));
        p.P("rad-graze", p.L(2.9f, 0, 0, 0, 0, 20, 1));
        p.P("rad-miss", p.L(3.1f, 0, 0, 0, 0, 20, 1));
        p.P("rad-cube-face", p.L(10, 0, 0, 0, 0, 20, 0.5f));
        p.P("rad-cube-edge", p.L(11.5f, 0, 0, 0, 0, 20, 0.6f));
        p.P("rad-cube-corner", p.L(11.4f, 1.4f, 0, 0, 0, 20, 0.6f));
        p.P("rad-cube-cmiss", p.L(11.5f, 1.5f, 0, 0, 0, 20, 0.6f));
        p.P("rad-box-edge", p.L(21.5f, 0, 0, 0, 0, 20, 0.6f));
        p.P("rad-box-corner", p.L(21.4f, 2.4f, 0, 0, 0, 20, 0.6f));
        p.P("in-sphere", p.L(0, 0, 10, 0, 0, 20));
        p.P("in-sphere-r", p.L(0, 0, 10, 0, 0, 20, 0.5f));
        p.P("in-cube", p.L(10, 0, 10, 0, 0, 20));
        p.P("in-cube-r", p.L(10, 0, 10, 0, 0, 20, 0.5f));
        p.P("in-box", p.L(20, 0, 10, 0, 0, 20));
        p.P("behind-cube", p.L(10, 0, 20, 0, 0, -20));
        p.P("zero", p.L(0, 0, 5, 0, 0, 0));
        p.P("zero-r", p.L(0, 0, 7.5f, 0, 0, 0, 1));
        var nan = MathF.Sqrt(-1);
        p.P("nan-o", p.L(nan, 0, 0, 0, 0, 20));
        p.P("nan-d", p.L(0, 0, 0, 0, 0, nan));
        p.P("nan-r", p.L(0, 0, 0, 0, 0, 20, nan));
        p.P("nan-cube", p.L(10, nan, 0, 0, 0, 20));
        p.P("nan-box", p.L(20, 0, 0, nan, 0, 20));
        p.P("neg-r", p.L(2.9f, 0, 0, 0, 0, 20, -1));
        p.P("neg-r2", p.L(0, 0, 0, 0, 0, 20, -1));
        p.P("long", p.L(0, 0, -1000, 0, 0, 2000));
        sp.SetRadius(0);
        p.P("sp-r0", p.L(0, 0, 0, 0, 0, 20));
        p.P("sp-r0-r", p.L(0, 0, 0, 0, 0, 20, 1));
        AssertPrinted(P1Printed, p.Output);
    }

    [Fact]
    public void P2_nearest_ties_hidden_entities_and_tree_order()
    {
        var p = new Probe();
        p.Reg(p.Ball(0, 0, 30, 1), "far");
        var near = p.Reg(p.Ball(0, 0, 10, 1), "near");
        p.Reg(p.Ball(0, 0, 20, 1), "mid");
        p.P("nearest", p.L(0, 0, 0, 0, 0, 40));
        p.P("nearest-back", p.L(0, 0, 40, 0, 0, -40));
        near.Hidden = true;
        p.P("near-hidden", p.L(0, 0, 0, 0, 0, 40));
        near.Hidden = false;
        p.Reg(p.Ball(10, 0, 10, 1), "ta");
        p.Reg(p.Ball(10, 0, 10, 1), "tb");
        p.P("tie-ab", p.L(10, 0, 0, 0, 0, 40));
        var tc = p.Reg(p.Cube(20, 0, 10, 2), "tc");
        var tx = p.Reg(p.W.CreatePivot(), "tx");
        tx.SetPosition(20, 0, 10);
        tx.SetPickMode(3);
        p.P("tie-cube-box", p.L(20, 0, 0, 0, 0, 40));
        var ty = p.Reg(p.W.CreatePivot(), "ty");
        ty.SetPosition(20, 0, 9);
        ty.SetPickMode(1);
        ty.SetRadius(0);
        p.P("tie-cube-box-r0", p.L(20, 0, 0, 0, 0, 40));
        var x = p.Reg(p.Ball(30, 0, 10, 1), "x");
        var y = p.Reg(p.Ball(30, 0, 10, 1), "y");
        p.P("tie-xy", p.L(30, 0, 0, 0, 0, 40));
        x.SetParent(y);
        p.P("tie-x-under-y", p.L(30, 0, 0, 0, 0, 40));
        x.SetParent(null);
        p.P("tie-x-root-again", p.L(30, 0, 0, 0, 0, 40));
        var hp = p.Reg(p.W.CreatePivot(), "hp");
        var hc = p.Reg(p.Ball(40, 0, 10, 1), "hc");
        hc.SetParent(hp);
        p.P("child", p.L(40, 0, 0, 0, 0, 40));
        hp.Hidden = true;
        p.P("child-hidden-parent", p.L(40, 0, 0, 0, 0, 40));
        hp.Hidden = false;
        p.P("child-shown", p.L(40, 0, 0, 0, 0, 40));
        var cam = p.Reg(p.W.CreateCamera(), "cam");
        cam.SetPosition(50, 0, 10);
        cam.SetPickMode(1);
        cam.SetRadius(1);
        var lt = p.Reg(p.W.CreateLight(), "lt");
        lt.SetPosition(60, 0, 10);
        lt.SetPickMode(3);
        p.P("camera", p.L(50, 0, 0, 0, 0, 40));
        p.P("light", p.L(60, 0, 0, 0, 0, 40));
        var cp = p.Reg(tc.Copy(), "cp");
        cp.SetPosition(70, 0, 10);
        p.P("copy", p.L(70, 0, 0, 0, 0, 40));
        var fr = p.Ball(80, 0, 10, 1);
        p.P("before-free", p.L(80, 0, 0, 0, 0, 40));
        fr.Free();
        p.P("after-free-miss", p.L(80, 0, 0, 0, 0, 40));
        AssertPrinted(P2Printed, p.Output);
    }

    [Fact]
    public void P3_entity_pick_from_rotated_and_scaled_entities_and_picks_through_a_scaled_rotated_parent()
    {
        var p = new Probe();
        p.Reg(p.Ball(10, 0, 10, 1), "tg");
        var src = p.Reg(p.W.CreatePivot(), "src");
        src.SetRotation(0, -45, 0);
        p.P("ep-reach", src.Pick(13.15f));
        p.P("ep-short", src.Pick(13.13f));
        p.P("ep-neg", src.Pick(-20));
        p.P("ep-zero", src.Pick(0));
        src.SetScale(2, 2, 2);
        p.P("ep-scaled", src.Pick(6.6f));
        src.SetScale(1, 1, 1);
        src.SetRotation(-30, -45, 0);
        p.P("ep-pitched", src.Pick(20));
        src.SetRotation(0, 135, 0);
        p.P("ep-away", src.Pick(20));
        src.Turn(0, 180, 0);
        p.P("ep-turned", src.Pick(20));
        src.SetPickMode(1);
        src.SetRadius(0.5f);
        p.P("ep-self", src.Pick(20));
        src.SetPickMode(0);
        var par = p.Reg(p.W.CreatePivot(), "par");
        par.SetPosition(0, 0, 100);
        par.SetRotation(0, 30, 0);
        par.SetScale(2, 1, 3);
        var c1 = p.Reg(p.Cube(0, 0, 5, 2, par), "c1");
        var c2 = p.Reg(p.W.CreatePivot(par), "c2");
        c2.SetPosition(5, 0, 0);
        c2.SetPickMode(1);
        c2.SetRadius(1);
        var c3 = p.Reg(p.W.CreatePivot(par), "c3");
        c3.SetPosition(-5, 0, 0);
        c3.SetPickMode(3);
        c3.SetBox(-1, -1, -1, 2, 2, 2);
        foreach (var (n, c) in new[] { ("c1", (Entity)c1), ("c2", c2), ("c3", c3) })
            p.Print($"{n} {c.GetX(true).ToString("R", CultureInfo.InvariantCulture)} {c.GetY(true).ToString("R", CultureInfo.InvariantCulture)} {c.GetZ(true).ToString("R", CultureInfo.InvariantCulture)}");
        p.P("par-c1", p.L(c1.GetX(true), 0.3f, c1.GetZ(true) - 20, 0, 0, 40));
        p.P("par-c1-x", p.L(c1.GetX(true) - 20, 0.3f, c1.GetZ(true) + 0.5f, 40, 0, 0));
        p.P("par-c2", p.L(c2.GetX(true), 0.3f, c2.GetZ(true) - 20, 0, 0, 40));
        p.P("par-c3", p.L(c3.GetX(true), 0.3f, c3.GetZ(true) - 20, 0, 0, 40));
        p.P("par-c3-x", p.L(c3.GetX(true) - 20, 0.3f, c3.GetZ(true) + 0.2f, 40, 0, 0));
        p.P("par-c3-r", p.L(c3.GetX(true) + 1.6f, 0.3f, c3.GetZ(true) - 20, 0, 0, 40, 0.5f));
        var ch = p.Reg(p.W.CreatePivot(par), "ch");
        ch.SetPosition(0.1f, 0.05f, -10);   // off the face diagonal: an exact tie between its two triangles is an x87 last-bit matter
        ch.SetRotation(0, 0, 0);
        p.P("ep-child", ch.Pick(30));
        AssertPrinted(P3Printed, p.Output);
    }

    [Fact]
    public void P4_camera_pick_centre_corners_outside_viewport_zoom_range_and_orthographic()
    {
        var p = new Probe();
        var wl = p.Reg(p.Wall(0, 0, 10, 1000), "wl");
        wl.SetPickMode(2);
        var cam = p.Reg(p.W.CreateCamera(), "cam");
        p.P("centre", cam.Pick(160, 120));
        p.P("top-left", cam.Pick(0, 0));
        p.P("bottom-right", cam.Pick(320, 240));
        p.P("last-pixel", cam.Pick(319, 239));
        p.P("outside", cam.Pick(-100, 50));
        p.P("outside2", cam.Pick(500, 300));
        cam.SetViewport(40, 30, 200, 100);
        p.P("vp-centre", cam.Pick(100, 50));
        p.P("vp-origin", cam.Pick(40, 30));
        p.P("vp-0", cam.Pick(0, 0));
        cam.Zoom = 2;
        p.P("zoom-centre", cam.Pick(100, 50));
        p.P("zoom-corner", cam.Pick(200, 100));
        cam.Zoom = 0.5f;
        p.P("zoom-half", cam.Pick(0, 0));
        cam.Zoom = 1;
        (cam.Near, cam.Far) = (2, 50);
        p.P("range", cam.Pick(20, 10));
        (cam.Near, cam.Far) = (1, 9);
        p.P("range-short", cam.Pick(100, 50));
        (cam.Near, cam.Far) = (1, 1000);
        cam.SetPosition(5, 3, -2);
        cam.SetRotation(10, 20, 0);
        p.P("moved", cam.Pick(150, 20));
        cam.SetPosition(0, 0, 0);
        cam.SetRotation(0, 0, 0);
        cam.Projection = CameraProjection.Orthographic;
        p.P("ortho-centre", cam.Pick(100, 50));
        p.P("ortho-corner", cam.Pick(0, 0));
        cam.Zoom = 0.25f;
        p.P("ortho-zoom", cam.Pick(200, 100));
        (cam.Near, cam.Far) = (1, 9);
        p.P("ortho-short", cam.Pick(100, 50));
        (cam.Near, cam.Far) = (1, 1000);
        cam.Zoom = 1;
        cam.Projection = CameraProjection.None;
        p.P("proj0", cam.Pick(100, 50));
        cam.Projection = CameraProjection.Perspective;
        cam.SetScale(2, 2, 2);
        p.P("scaled", cam.Pick(200, 100));
        cam.SetScale(1, 1, 1);
        cam.SetViewport(0, 0, 0, 0);
        p.P("vp-empty", cam.Pick(0, 0));
        AssertPrinted(P4Printed, p.Output);
    }

    [Fact]
    public void P5_entity_visible_with_obscurers_non_obscurers_hidden_entities_and_itself()
    {
        var p = new Probe();
        var a = p.Reg(p.W.CreatePivot(), "a");
        var b = p.Reg(p.W.CreatePivot(), "b");
        b.SetPosition(0, 0, 20);
        p.V("nothing", a, b);
        var w = p.Reg(p.Wall(0, 0, 10, 2), "w");
        p.V("wall-unpickable", a, b);
        w.SetPickMode(2);
        p.V("wall-obscurer", a, b);
        w.SetPickMode(2, obscurer: false);
        p.V("wall-not-obscurer", a, b);
        p.P("pick-through-non-obscurer", p.L(0, 0, 0, 0, 0, 20));
        w.SetPickMode(1);
        w.SetRadius(1);
        p.V("wall-sphere", a, b);
        w.SetPickMode(3);
        p.V("wall-box", a, b);
        w.Hidden = true;
        p.V("wall-hidden", a, b);
        w.Hidden = false;
        w.SetPickMode(0);
        var cu = p.Reg(p.Cube(0, 0, 10, 2), "cu");
        p.V("cube", a, b);
        p.V("self", a, a);
        p.V("self-cube", cu, cu);
        p.V("into-cube", a, cu);
        cu.SetPickMode(2, obscurer: false);
        p.V("cube-non-obscurer", a, b);
        cu.SetPickMode(0);
        a.SetPickMode(1);
        a.SetRadius(5);
        b.SetPickMode(1);
        b.SetRadius(5);
        p.V("ends-pickable", a, b);
        a.SetPickMode(0);
        b.SetPickMode(0);
        var s1 = p.Reg(p.Ball(0, 0, 30, 1), "s1");
        p.V("beyond", a, b);
        s1.SetPosition(0, 0, 20.5f);
        p.V("around-dest", a, b);
        s1.SetPosition(0, 0, 21.5f);
        p.V("just-beyond", a, b);
        s1.SetPosition(0, 0, -0.5f);
        p.V("around-src", a, b);
        s1.SetPosition(0, 0, 100);
        var cu2 = p.Reg(p.Cube(0, 0, 10, 2), "cu2");
        a.Hidden = true;
        p.V("src-hidden-cube", a, b);
        a.Hidden = false;
        b.Hidden = true;
        p.V("dest-hidden-cube", a, b);
        b.Hidden = false;
        cu2.Free();
        p.Unreg(1);
        var par = p.Reg(p.W.CreatePivot(), "par");
        par.SetRotation(0, 90, 0);
        par.SetScale(1, 1, 5);
        p.Reg(p.Cube(0, 0, 0, 2, par), "ob");
        par.SetPosition(3, 0, 10);
        p.V("scaled-parent", a, b);
        par.SetPosition(6, 0, 10);
        p.V("scaled-parent-off", a, b);
        par.Free();
        p.Unreg(2);
        p.P("before", p.L(0, 0, 0, 0, 0, 200));
        var w2 = p.Reg(p.Wall(0, 0, 5, 2), "w2");
        w2.SetPickMode(2);
        p.V("w2", a, b);
        p.P("after", (Entity?)null);
        var nan = MathF.Sqrt(-1);
        b.SetPosition(0, 0, nan);
        p.V("nan-dest", a, b);
        b.SetPosition(0, 0, 20);
        a.SetPosition(0, 0, 10);
        p.V("same-place", a, b);
        AssertPrinted(P5Printed, p.Output);
    }

    // ---------------------------------------------------------------- engine contract

    [Fact]
    public void Defaults_no_pick_mode_obscurer_and_the_initial_pick_state()
    {
        using var w = new World();
        var e = w.CreatePivot();
        Assert.Equal(0, e.PickMode);
        Assert.True(e.Obscurer);
        Assert.Equal(new PickResult(Vector3.Zero, Vector3.Zero, 1, null, null, 65535), w.LastPick);
    }

    [Fact]
    public void Pick_mode_and_obscurer_are_kept_as_given_and_copied()
    {
        using var w = new World();
        var e = w.CreateCube();
        e.PickMode = -7;
        Assert.Equal(-7, e.PickMode);
        e.SetPickMode(2, obscurer: false);
        Assert.Equal(2, e.PickMode);
        Assert.False(e.Obscurer);
        var c = e.Copy();
        Assert.Equal(2, c.PickMode);
        Assert.False(c.Obscurer);
        e.Obscurer = true;
        Assert.True(e.Obscurer);
    }

    [Fact]
    public void A_hit_returns_the_same_values_as_LastPick_and_a_miss_returns_null()
    {
        using var w = new World();
        var c = w.CreateCube();
        c.SetPosition(0, 0, 10);
        c.SetPickMode(2);
        var hit = w.LinePick(Vector3.Zero, new Vector3(0, 0, 20));
        Assert.NotNull(hit);
        Assert.Equal(w.LastPick, hit.Value);
        Assert.Same(c, hit.Value.Entity);
        Assert.Same(c.Surfaces[0], hit.Value.Surface);
        Assert.Null(w.LinePick(new Vector3(100, 0, 0), new Vector3(0, 0, 20)));
        Assert.Null(w.LastPick.Entity);
        Assert.Equal(1, w.LastPick.Time);
        Assert.Equal(hit.Value.Position, w.LastPick.Position);
    }

    [Fact]
    public void Freed_and_foreign_entities_and_null_throw()
    {
        using var w = new World();
        using var other = new World();
        var a = w.CreatePivot();
        var b = w.CreatePivot();
        var cam = w.CreateCamera();
        var f = w.CreatePivot();
        f.Free();
        Assert.Throws<ObjectDisposedException>(() => f.PickMode);
        Assert.Throws<ObjectDisposedException>(() => f.PickMode = 1);
        Assert.Throws<ObjectDisposedException>(() => f.Obscurer);
        Assert.Throws<ObjectDisposedException>(() => f.SetPickMode(1));
        Assert.Throws<ObjectDisposedException>(() => f.Pick(1));
        Assert.Throws<ObjectDisposedException>(() => f.IsVisibleFrom(a));
        Assert.Throws<ObjectDisposedException>(() => a.IsVisibleFrom(f));
        Assert.Throws<ArgumentNullException>(() => a.IsVisibleFrom(null!));
        Assert.Throws<ArgumentException>(() => a.IsVisibleFrom(other.CreatePivot()));
        cam.Free();
        Assert.Throws<ObjectDisposedException>(() => cam.Pick(0, 0));
        Assert.True(b.IsVisibleFrom(a));
    }

    /// <summary>A kind with its own hit test (as terrain and planes): an infinite plane z = 0 in its own space,
    /// facing -z, hit with triangle 0 and no surface.</summary>
    sealed class Slab : Entity
    {
        public Slab(World w) : base(w) => AttachTo(null);
        Slab(Slab s) : base(s) { }
        private protected override Entity Clone() => new Slab(this);

        private protected override bool HitTest(in Bolt.Scene.Collision.HitQuery q, ref Bolt.Scene.Collision.HitResult r)
        {
            var z = q.Transform.V.Z;
            if (q.Line.D.Z <= 0) return false;
            var t = (z - q.Radius - q.Line.O.Z) / q.Line.D.Z;
            if (!r.Update(q.Line, t, new Bolt.Scene.Geom.BVector(0, 0, -1))) return false;
            r.Surface = null;
            r.Index = 0;
            return true;
        }
    }

    [Fact]
    public void Other_kinds_are_picked_and_obscure_through_their_own_hit_test_in_polygon_mode()
    {
        using var w = new World();
        var slab = new Slab(w);
        slab.SetPosition(0, 0, 10);
        var a = w.CreatePivot();
        var b = w.CreatePivot();
        b.SetPosition(0, 0, 20);
        Assert.Null(w.LinePick(Vector3.Zero, new Vector3(0, 0, 20)));
        slab.SetPickMode(2);
        var hit = w.LinePick(Vector3.Zero, new Vector3(0, 0, 20));
        Assert.Equal(new PickResult(new Vector3(0, 0, 10), new Vector3(0, 0, -1), 0.5f, slab, null, 0), hit);
        // the pick state now holds triangle 0 with no surface, a valid hit, and the next pick starts from it
        hit = w.LinePick(new Vector3(0, 0, 5), new Vector3(0, 0, 10));
        Assert.Equal(new PickResult(new Vector3(0, 0, 10), new Vector3(0, 0, -1), 0.5f, slab, null, 0), hit);
        Assert.False(b.IsVisibleFrom(a));
        Assert.True(a.IsVisibleFrom(b));
    }

    [Fact]
    public void A_picked_entity_freed_later_stays_in_LastPick()
    {
        using var w = new World();
        var c = w.CreatePivot();
        c.SetPosition(0, 0, 10);
        c.SetPickMode(1);
        w.LinePick(Vector3.Zero, new Vector3(0, 0, 20));
        c.Free();
        Assert.Same(c, w.LastPick.Entity);
        Assert.True(w.LastPick.Entity!.IsFreed);
    }
}
