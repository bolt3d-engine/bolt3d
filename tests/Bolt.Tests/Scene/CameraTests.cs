using System.Globalization;
using System.Numerics;
using Bolt.Scene;

namespace Bolt.Tests.Scene;

/// <summary>
/// <see cref="CameraEntity"/>, <see cref="LightEntity"/> and the vector angle functions against real Blitz3D. Every
/// printed value below is what a Blitz program printed, confirmed on Blitz3D 1.98 (tools/BlitzOracle, 2026-11-26,
/// <c>Graphics3D 320,240,0,2</c>); the Blitz lines are quoted next to the engine calls.
///
/// Comparison as in EntityTests: 6 significant digits, a printed 0.0 demands exactly zero, NaN must be NaN; a value
/// written <c>~v</c> is a known x87 difference checked to 4 digits.
/// </summary>
public class CameraTests
{
    static string? Mismatch(string expected, float actual, string what)
    {
        var loose = expected.StartsWith('~');
        var e = float.Parse(loose ? expected[1..] : expected, NumberStyles.Float, CultureInfo.InvariantCulture);
        bool ok;
        if (loose) ok = MathF.Abs(actual - e) <= 1e-4f * MathF.Max(1, MathF.Abs(e)) || (MathF.Abs(e) == 180 && MathF.Abs(actual) == 180);
        else if (float.IsNaN(e)) ok = float.IsNaN(actual);
        else if (e == 0) ok = actual == 0;
        else ok = e.ToString("E5", CultureInfo.InvariantCulture) == actual.ToString("E5", CultureInfo.InvariantCulture);
        return ok ? null : $"{what}: expected {expected}, got {actual:R}";
    }

    static void AssertNone(IEnumerable<string?> mismatches)
    {
        var all = mismatches.OfType<string>().ToList();
        Assert.True(all.Count == 0, string.Join("; ", all));
    }

    /// <summary>A world whose new cameras get the 320x240 viewport, as after <c>Graphics3D 320,240</c>.</summary>
    static World NewWorld()
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, 320, 240);
        return w;
    }

    /// <summary>One <c>P</c> line of the Blitz program: <c>CameraProject c,x,y,z</c> then ProjectedX/Y/Z.</summary>
    static IEnumerable<string?> Projects(CameraEntity c, string printed, float x, float y, float z)
    {
        var tag = printed[..printed.IndexOf(' ')];
        var parts = printed.Split(' ')[1..];
        var projected = c.Project(new Vector3(x, y, z));
        var inFront = projected is not null;
        var p = projected ?? Vector3.Zero;   // the Blitz layer prints 0,0,0 when nothing was projected
        float[] got = [p.X, p.Y, p.Z];
        for (var n = 0; n < 3; n++) yield return Mismatch(parts[n], got[n], $"{tag}[{n}]");
        // CameraProject sets 0,0,0 exactly when the point is not projected
        var expectedInFront = parts.Any(p => p != "0.0");
        if (inFront != expectedInFront) yield return $"{tag}: Project returned {inFront}";
    }

    [Fact]
    public void Project_matches_CameraProject()
    {
        var w = NewWorld();
        var cam = w.CreateCamera();
        cam.SetPosition(1, 2, -5);        // PositionEntity cam,1,2,-5
        cam.SetRotation(10, 20, 0);       // RotateEntity cam,10,20,0
        var bad = new List<string?>();
        bad.AddRange(Projects(cam, "p0 183.209 152.967 1.0", 0, 0, 0));
        bad.AddRange(Projects(cam, "p1 257.016 151.401 1.0", 3, -1, 4));
        bad.AddRange(Projects(cam, "p2 0.0 0.0 0.0", 1, 2, -10));        // behind
        bad.AddRange(Projects(cam, "p3 0.0 0.0 0.0", 1, 2, -5));         // at the eye
        bad.AddRange(Projects(cam, "p4 0.0 0.0 0.0", 100, 0, 0));        // behind (to the side)
        bad.AddRange(Projects(cam, "p5 0.0 0.0 0.0", 0, 0, 2000));       // beyond the far plane
        bad.AddRange(Projects(cam, "p6 172.772 62.2023 1.0", -2.5f, 4.25f, 7.5f));
        bad.AddRange(Projects(cam, "p7 291.01 91.7877 1.0", 1.3420201f, 2, -4));   // in front, outside the view

        cam.Zoom = 2;                     // CameraZoom cam,2
        cam.Near = 0.5f; cam.Far = 50;    // CameraRange cam,0.5,50
        cam.SetViewport(10, 20, 200, 100);   // CameraViewport cam,10,20,200,100
        bad.AddRange(Projects(cam, "z0 129.011 91.2089 0.5", 0, 0, 0));
        bad.AddRange(Projects(cam, "z1 221.271 89.2518 0.5", 3, -1, 4));
        bad.AddRange(Projects(cam, "z2 0.0 0.0 0.0", 1, 2, 60));
        bad.AddRange(Projects(cam, "z3 115.965 -22.2471 0.5", -2.5f, 4.25f, 7.5f));

        cam.Projection = CameraProjection.Orthographic;   // CameraProjMode cam,2
        bad.AddRange(Projects(cam, "o0 408.163 487.738 0.5", 0, 0, 0));
        bad.AddRange(Projects(cam, "o1 2083.03 691.849 0.5", 3, -1, 4));
        bad.AddRange(Projects(cam, "o2 -584.04 376.352 0.5", 1, 2, -10));   // behind: orthographic projects anyway

        cam.Projection = CameraProjection.None;           // CameraProjMode cam,0: projects as perspective
        bad.AddRange(Projects(cam, "n0 129.011 91.2089 0.5", 0, 0, 0));
        cam.Projection = CameraProjection.Perspective;
        bad.AddRange(Projects(cam, "q0 129.011 91.2089 0.5", 0, 0, 0));
        bad.AddRange(Projects(cam, "q1 0.0 0.0 0.0", 1, 2, -5));

        var cam2 = w.CreateCamera();
        bad.AddRange(Projects(cam2, "d0 160.0 120.0 1.0", 0, 0, 10));
        bad.AddRange(Projects(cam2, "d1 160.0 120.0 1.0", 0, 0, 1000));      // on the far plane
        bad.AddRange(Projects(cam2, "d2 0.0 0.0 0.0", 0, 0, 1000.001f));
        bad.AddRange(Projects(cam2, "d3 160.0 120.0 1.0", 0, 0, 0.5f));      // nearer than the near plane
        bad.AddRange(Projects(cam2, "d4 160.0 120.0 1.0", 0, 0, 0.0001f));
        bad.AddRange(Projects(cam2, "d5 0.0 0.0 0.0", 3, 4, 0));
        cam2.SetViewport(0, 0, 0, 0);
        bad.AddRange(Projects(cam2, "e0 0.0 0.0 0.0", 0, 0, 10));            // zero viewport: never projected
        cam2.SetViewport(0, 0, 320, 240);

        var piv = w.CreatePivot();
        piv.SetPosition(0, 5, 0); piv.Turn(0, 90, 0); piv.SetScale(2, 2, 2);
        var cam3 = w.CreateCamera(piv);
        cam3.SetPosition(1, 0, 0);
        bad.AddRange(Projects(cam3, "c0 0.0 0.0 0.0", 0, 0, 0));
        bad.AddRange(Projects(cam3, "c1 160.0 120.0 1.0", -10, 5, 2));
        AssertNone(bad);
    }

    [Fact]
    public void A_failed_projection_gives_null()
    {
        var w = NewWorld();
        var cam = w.CreateCamera();
        Assert.Equal(new Vector3(160, 120, 1), cam.Project(new Vector3(0, 0, 10)));
        Assert.Null(cam.Project(new Vector3(0, 0, -10)));
    }

    [Fact]
    public void New_cameras_take_the_default_viewport()
    {
        // Viewport 10,20,100,50 : cam=CreateCamera() : CameraProject cam,0,0,10 -> 50 25 1; cam,1,1,10 -> 55 20 1
        var w = new World();
        Assert.Equal(new Rect(0, 0, 0, 0), w.DefaultViewport);
        w.SetDefaultViewport(10, 20, 100, 50);
        var cam = w.CreateCamera();
        Assert.Equal(new Rect(10, 20, 100, 50), cam.Viewport);
        Assert.Equal(new Vector3(50, 25, 1), cam.Project(new Vector3(0, 0, 10)));
        Assert.Equal(new Vector3(55, 20, 1), cam.Project(new Vector3(1, 1, 10)));
        w.SetDefaultViewport(0, 0, 320, 240);
        Assert.Equal(new Rect(10, 20, 100, 50), cam.Viewport);   // existing cameras keep theirs
        Assert.Equal(new Vector3(176, 104, 1), w.CreateCamera().Project(new Vector3(1, 1, 10)));
    }

    [Fact]
    public void IsInView_matches_EntityInView()
    {
        var w = NewWorld();
        var cam = w.CreateCamera();
        cam.SetPosition(1, 2, -5); cam.SetRotation(10, 20, 0);
        var cam2 = w.CreateCamera();
        var piv = w.CreatePivot();
        piv.SetPosition(0, 5, 0); piv.Turn(0, 90, 0); piv.SetScale(2, 2, 2);
        var cam3 = w.CreateCamera(piv);
        cam3.SetPosition(1, 0, 0);

        var bad = new List<string>();
        void V(string tag, bool expected, Entity e, CameraEntity c)
        {
            if (c.IsInView(e) != expected) bad.Add(tag);
        }

        var pv = w.CreatePivot();
        pv.SetPosition(0, 0, 10); V("v0", true, pv, cam2);
        pv.SetPosition(0, 0, -10); V("v1", false, pv, cam2);
        pv.SetPosition(20, 0, 10); V("v2", false, pv, cam2);
        pv.SetPosition(9.9f, 0, 10); V("v3", true, pv, cam2);
        pv.SetPosition(10.1f, 0, 10); V("v4", false, pv, cam2);
        pv.SetPosition(0, 7.4f, 10); V("v5", true, pv, cam2);
        pv.SetPosition(0, 7.6f, 10); V("v6", false, pv, cam2);
        pv.SetPosition(0, 0, 999); V("v7", true, pv, cam2);
        pv.SetPosition(0, 0, 1001); V("v8", false, pv, cam2);
        pv.SetPosition(0, 0, 0.5f); V("v9", false, pv, cam2);
        pv.SetPosition(0, 0, 1); V("v10", true, pv, cam2);

        var cu = w.CreateCube();             // a model is in view when any corner of its mesh box may be
        cu.SetPosition(11, 0, 10); V("b0", true, cu, cam2);
        cu.SetPosition(12, 0, 10); V("b1", true, cu, cam2);
        cu.SetPosition(0, 0, -1.5f); V("b2", false, cu, cam2);
        cu.SetPosition(0, 0, -0.5f); V("b3", false, cu, cam2);
        cu.SetPosition(0, 0, 1002); V("b4", false, cu, cam2);
        cu.SetPosition(0, 0, 1000.5f); V("b5", true, cu, cam2);
        cu.SetScale(10, 10, 10); cu.SetPosition(0, 0, -5); V("b6", true, cu, cam2);

        var em = w.CreateModel();            // empty mesh: Blitz3D's empty box spans +-10000000, so always in view
        em.SetPosition(0, 0, 10); V("m0", true, em, cam2);
        em.SetPosition(0, 0, -10); V("m1", true, em, cam2);
        em.CreateSurface().AddVertex(5, 5, 5); V("m2", false, em, cam2);
        em.SetPosition(0, 0, 10); V("m3", true, em, cam2);

        V("x0", true, cu, cam);
        V("x1", false, pv, cam3);
        cam2.Zoom = 4;
        pv.SetPosition(3, 0, 10); V("zz0", false, pv, cam2);
        pv.SetPosition(2, 0, 10); V("zz1", true, pv, cam2);
        pv.SetPosition(float.NaN, 0, 10); V("nan0", false, pv, cam2);   // NaN compares "behind" every plane on the x87
        cam2.Zoom = 1;
        cam2.SetViewport(0, 0, 0, 0);
        pv.SetPosition(0, 0, 10); V("vp0", false, pv, cam2);
        cam2.SetViewport(0, 0, 320, 0); V("vp1", false, pv, cam2);
        cam2.SetViewport(0, 0, 0, 240); V("vp2", false, pv, cam2);
        cam2.SetViewport(0, 0, 320, 240);
        cam2.Projection = CameraProjection.None; V("pm0", true, pv, cam2);
        cam2.Hidden = true; V("h0", true, pv, cam2);
        Assert.True(bad.Count == 0, "wrong: " + string.Join(", ", bad));
    }

    /// <summary>bbEntityInView takes the mesh box only for a real mesh (<c>getMeshModel()</c>); a sprite is tested by
    /// its position, so its empty "mesh" is not always in view. Confirmed on Blitz3D 1.98 (2026-11-26): a sprite at
    /// (0,0,10) 1, (0,0,-10) 0, (20,0,10) 0, (10.5,0,10) 0 (its quad would reach into view; the position does not),
    /// (0,-8,10) 0.</summary>
    [Fact]
    public void IsInView_tests_a_sprite_by_its_position()
    {
        var w = NewWorld();
        var cam = w.CreateCamera();
        var s = w.CreateSprite();
        var bad = new List<string>();
        foreach (var (x, y, z, expected) in new[] { (0f, 0f, 10f, true), (0f, 0f, -10f, false), (20f, 0f, 10f, false),
                     (10.5f, 0f, 10f, false), (0f, -8f, 10f, false) })
        {
            s.SetPosition(x, y, z);
            if (cam.IsInView(s) != expected) bad.Add($"({x},{y},{z})");
        }
        Assert.True(bad.Count == 0, "wrong: " + string.Join(", ", bad));
    }

    [Fact]
    public void Camera_defaults_and_settings()
    {
        var w = NewWorld();
        var c = w.CreateCamera();
        Assert.Equal(new Rect(0, 0, 320, 240), c.Viewport);
        Assert.Equal(Vector3.Zero, c.ClearRgb);
        Assert.True(c.ClearColorEnabled);
        Assert.True(c.ClearDepthEnabled);
        Assert.Equal((1f, 1000f, 1f), (c.Near, c.Far, c.Zoom));
        Assert.Equal(CameraProjection.Perspective, c.Projection);
        Assert.Equal(FogMode.None, c.Fog);
        Assert.Equal(Vector3.Zero, c.FogRgb);
        Assert.Equal((1f, 1000f), (c.FogNear, c.FogFar));

        c.ClearColor = new Color(255, 51, 0);       // CameraClsColor: times 1/255
        Assert.Equal(new Vector3(255 * (1f / 255), 51 * (1f / 255), 0), c.ClearRgb);
        c.FogColor = new Color(0, 102, 255, 7);      // alpha ignored
        Assert.Equal(new Vector3(0, 102 * (1f / 255), 255 * (1f / 255)), c.FogRgb);
        c.FogRgb = new Vector3(0, 0, 2);             // beyond 1 only through the property
        Assert.Equal(new Vector3(0, 0, 2), c.FogRgb);
        c.Fog = FogMode.Linear;
        c.FogNear = 5; c.FogFar = 50;
        c.ClearColorEnabled = false;
        Assert.Equal((FogMode.Linear, 5f, 50f, false), (c.Fog, c.FogNear, c.FogFar, c.ClearColorEnabled));
        c.Free();
        Assert.Throws<ObjectDisposedException>(() => c.Zoom = 3);
        Assert.Throws<ObjectDisposedException>(() => c.Project(Vector3.Zero));
    }

    [Fact]
    public void Copies_of_cameras_and_lights_are_pivots()
    {
        // cam=CreateCamera() : PositionEntity cam,1,2,3 : NameEntity cam,"cam" : c2=CopyEntity(cam)
        // EntityClass(c2) = "Pivot", EntityX(c2) = 1.0, EntityName(c2) = "cam"; the same for a light and for a
        // camera copied as the child of a copied pivot.
        var w = NewWorld();
        var cam = w.CreateCamera();
        cam.SetPosition(1, 2, 3);
        cam.Name = "cam";
        cam.Order = 2;
        var c2 = cam.Copy();
        Assert.IsType<Pivot>(c2);
        Assert.Equal((1f, "cam", 2), (c2.GetX(), c2.Name, c2.Order));
        Assert.IsType<Pivot>(w.CreateLight(LightKind.Point).Copy());
        var p = w.CreatePivot();
        w.CreateCamera(p);
        Assert.IsType<Pivot>(Assert.Single(p.Copy().Children));
    }

    [Fact]
    public void Light_defaults_and_settings()
    {
        var w = NewWorld();
        var parent = w.CreatePivot();
        var l = w.CreateLight(LightKind.Spot, parent);
        Assert.Same(parent, l.Parent);
        Assert.Equal(LightKind.Spot, l.Kind);
        Assert.Equal(Vector3.One, l.Rgb);
        Assert.Equal(1000f, l.Range);
        Assert.Equal(0f, l.InnerConeDegrees);
        Assert.Equal(90f, l.OuterConeDegrees, 4);
        Assert.Equal(LightKind.Directional, w.CreateLight().Kind);
        Assert.Equal(LightKind.Point, w.CreateLight(LightKind.Point).Kind);
        Assert.Equal(LightKind.Directional, w.CreateLight((LightKind)7).Kind);   // gxLight: any other type is directional
        Assert.Equal(LightKind.Directional, w.CreateLight((LightKind)0).Kind);

        l.Color = new Color(255, 127, 0);          // LightColor: times 1/255
        Assert.Equal(new Vector3(255 * (1f / 255), 127 * (1f / 255), 0), l.Rgb);
        l.Rgb = new Vector3(2, -0.5f, 0);          // not clamped through the property
        Assert.Equal(new Vector3(2, -0.5f, 0), l.Rgb);
        l.Range = 5;
        Assert.Equal(5f, l.Range);
    }

    // bbLightConeAngles: both to radians, inner clamped to 0..PI, outer to inner..PI.
    [Theory]
    [InlineData(10, 30, 10, 30)]
    [InlineData(-10, 30, -1, 30)]       // -1: zero
    [InlineData(200, 100, 999, 999)]    // 999: PI
    [InlineData(20, 10, 20, 20)]
    [InlineData(10, 400, 10, 999)]
    [InlineData(0, 0, 0, 0)]
    public void Light_cone_angles_are_clamped_as_Blitz3D(float inner, float outer, float wantInner, float wantOuter)
    {
        const float dtor = 0.0174532925199432957692369076848861f, pi = 3.14159265359f;
        static float Want(float deg) => deg == -1 ? 0 : deg == 999 ? pi : deg * dtor;
        var l = new World().CreateLight(LightKind.Spot);
        l.SetConeAngles(inner, outer);
        Assert.Equal(Want(wantInner), l.InnerConeRadians);
        Assert.Equal(Want(wantOuter), l.OuterConeRadians);
        Assert.Equal(l.InnerConeRadians * (1 / dtor), l.InnerConeDegrees);
        Assert.Equal(l.OuterConeRadians * (1 / dtor), l.OuterConeDegrees);
    }

    [Fact]
    public void VectorYaw_and_VectorPitch_match_Blitz3D()
    {
        var bad = new List<string?>();
        void Y(string printed, float x, float y, float z)
        {
            var p = printed.Split(' ');
            bad.Add(Mismatch(p[0], Entity.VectorYaw(new Vector3(x, y, z)), $"yaw({x},{y},{z})"));
            bad.Add(Mismatch(p[1], Entity.VectorPitch(new Vector3(x, y, z)), $"pitch({x},{y},{z})"));
        }
        Y("-90.0 0.0", 1, 0, 0);
        Y("90.0 0.0", -1, 0, 0);
        Y("0.0 -90.0", 0, 1, 0);
        Y("0.0 90.0", 0, -1, 0);
        Y("0.0 0.0", 0, 0, 1);
        Y("-180.0 0.0", 0, 0, -1);
        Y("-45.0 -35.2644", 1, 1, 1);
        Y("153.435 -33.8545", -2, 3, -4);
        Y("-170.538 4.69912", 0.5f, -0.25f, -3);
        Y("0.0 0.0", 0, 0, 0);
        AssertNone(bad);
    }
}
