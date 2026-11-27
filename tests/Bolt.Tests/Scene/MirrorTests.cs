using System.Numerics;
using Bolt.Scene;
using Bolt.Scene.Geom;

namespace Bolt.Tests.Scene;

/// <summary>
/// <see cref="Mirror"/> (blitz3d/mirror.cpp, world.cpp <c>render</c>, bbblitz3d.cpp <c>bbCreateMirror</c>): the
/// reflected camera transform (<c>t * scale(1,-1,1) * -t * camera</c>, checked against the reflection worked out by
/// hand as <c>p - 2 (p - o).n n</c> through the mirror's plane), the pre-passes of the render list (one per camera and
/// visible mirror, in entity order, drawn with the reflected camera), what the kinds contribute to them, copies and
/// <see cref="World.MirrorScale"/>. Confirmed on Blitz3D 1.98 (tools/BlitzOracle, 2026-11-27): EntityClass of a mirror
/// and of its copy is "Mirror". What the reflection looks like (and where Blitz3D puts it) is in Bolt.SmokeTests'
/// MirrorSmokeTests.
/// </summary>
public sealed class MirrorTests
{
    static (World World, CameraEntity Camera) Scene()
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, 320, 240);
        return (w, w.CreateCamera());
    }

    static void Near(Vector3 expected, BVector actual, string what)
    {
        var a = actual.ToNumerics();
        Assert.True(Vector3.Distance(expected, a) < 1e-5f, $"{what}: expected {expected}, got {a}");
    }

    /// <summary>The reflection of a point through the plane through <paramref name="o"/> with unit normal
    /// <paramref name="n"/>, and of a direction (no origin), by hand.</summary>
    static Vector3 ReflectPoint(Vector3 p, Vector3 o, Vector3 n) => p - 2 * Vector3.Dot(p - o, n) * n;
    static Vector3 ReflectAxis(Vector3 a, Vector3 n) => a - 2 * Vector3.Dot(a, n) * n;

    static void AssertReflected(Mirror mirror, CameraEntity cam)
    {
        var m = mirror.WorldTform;
        var n = Vector3.Normalize(m.M.J.ToNumerics());   // the mirror's own y axis is its plane's normal
        var o = m.V.ToNumerics();
        var c = cam.WorldTform;
        var r = Mirror.Reflect(m, c);
        Near(ReflectPoint(c.V.ToNumerics(), o, n), r.V, "eye");
        Near(ReflectAxis(c.M.I.ToNumerics(), n), r.M.I, "x axis");
        Near(ReflectAxis(c.M.J.ToNumerics(), n), r.M.J, "y axis");
        Near(ReflectAxis(c.M.K.ToNumerics(), n), r.M.K, "z axis");
        Assert.True(r.M.Determinant() < 0, "a reflected camera is left-handed the other way");
    }

    // ---------------------------------------------------------------- the reflected camera

    /// <summary>A mirror at the origin unturned: the camera at (0,1,-4) turned (30,20,0) reflected through y = 0 is
    /// at (0,-1,-4) and each of its axes has its y negated.</summary>
    [Fact]
    public void A_mirror_at_y_zero_negates_the_camera_s_y()
    {
        var (w, cam) = Scene();
        cam.SetPosition(0, 1, -4);
        cam.SetRotation(30, 20, 0);
        var mirror = w.CreateMirror();
        var r = Mirror.Reflect(mirror.WorldTform, cam.WorldTform);
        Near(new Vector3(0, -1, -4), r.V, "eye");
        var c = cam.WorldTform.M;
        Near(c.I.ToNumerics() * new Vector3(1, -1, 1), r.M.I, "x axis");
        Near(c.J.ToNumerics() * new Vector3(1, -1, 1), r.M.J, "y axis");
        Near(c.K.ToNumerics() * new Vector3(1, -1, 1), r.M.K, "z axis");
        AssertReflected(mirror, cam);
    }

    /// <summary>A mirror moved to (1,0.5,2), rolled 30 and pitched 10: the reflection through its tilted plane.</summary>
    [Fact]
    public void A_tilted_mirror_reflects_through_its_own_plane()
    {
        var (w, cam) = Scene();
        cam.SetPosition(0.5f, 3, -6);
        cam.SetRotation(25, -15, 5);
        var mirror = w.CreateMirror();
        mirror.SetPosition(1, 0.5f, 2);
        mirror.SetRotation(10, 0, 30);
        AssertReflected(mirror, cam);
        // the same through a parent: the mirror's world transform counts
        var parent = w.CreatePivot();
        parent.SetPosition(0, -2, 0);
        parent.SetRotation(0, 40, 0);
        mirror.Parent = parent;
        AssertReflected(mirror, cam);
    }

    /// <summary>A scaled mirror reflects through the same plane: scale(1,-1,1) between t and -t cancels the scale.</summary>
    [Fact]
    public void A_scaled_mirror_reflects_through_the_same_plane()
    {
        var (w, cam) = Scene();
        cam.SetPosition(0, 2, -5);
        var mirror = w.CreateMirror();
        mirror.SetScale(3, 0.5f, 2);
        var r = Mirror.Reflect(mirror.WorldTform, cam.WorldTform);
        Near(new Vector3(0, -2, -5), r.V, "eye");
    }

    // ---------------------------------------------------------------- pre-passes

    [Fact]
    public void A_camera_with_a_mirror_gets_one_reflected_pre_pass()
    {
        var (w, cam) = Scene();
        cam.SetPosition(0, 1, -4);
        var mirror = w.CreateMirror();
        var cube = w.CreateCube();
        cube.SetPosition(0, 2, 6);
        var list = w.BuildRenderList(1, 320, 240);
        var pre = Assert.Single(list.PrePasses);
        Assert.Same(cam, pre.Camera);
        Assert.Same(mirror, pre.Source);
        Assert.Same(cam, pre.Pass.Camera);
        Assert.Equal(Mirror.Reflect(mirror.WorldTform, cam.WorldTform).ToNumerics(), pre.Pass.Transform);
        // everything is drawn in the reflected pass as in the camera's own (world.cpp: the same lists)
        Assert.Equal(list.Cameras[0].Items.Select(i => i.Part), pre.Pass.Items.Select(i => i.Part));
        Assert.Equal(cam.WorldMatrix, list.Cameras[0].Transform);
    }

    [Fact]
    public void Without_a_visible_mirror_there_are_no_pre_passes()
    {
        var (w, _) = Scene();
        var mirror = w.CreateMirror();
        mirror.Hidden = true;
        Assert.Empty(w.BuildRenderList(1, 320, 240).PrePasses);
        mirror.Hidden = false;
        var parent = w.CreatePivot();
        mirror.Parent = parent;
        parent.Hidden = true;
        Assert.Empty(w.BuildRenderList(1, 320, 240).PrePasses);
        parent.Hidden = false;
        Assert.Single(w.BuildRenderList(1, 320, 240).PrePasses);
        mirror.Free();
        Assert.Empty(w.BuildRenderList(1, 320, 240).PrePasses);
    }

    /// <summary>world.cpp: for each camera in order, each mirror in entity order, then the camera's own pass. A camera
    /// that draws nothing has none.</summary>
    [Fact]
    public void Pre_passes_go_camera_by_camera_and_mirror_by_mirror_in_entity_order()
    {
        var (w, a) = Scene();
        var b = w.CreateCamera();
        b.Order = 1;   // drawn first
        var off = w.CreateCamera();
        off.Projection = CameraProjection.None;
        var parent = w.CreatePivot();
        var m2 = w.CreateMirror(parent);
        var m1 = w.CreateMirror();
        var m3 = w.CreateMirror(parent);
        var pre = w.BuildRenderList(1, 320, 240).PrePasses;
        Assert.Equal([(b, m2), (b, m3), (b, m1), (a, m2), (a, m3), (a, m1)],
            pre.Select(p => ((Entity)p.Camera, (Entity)p.Source)).ToArray());
    }

    /// <summary>object.cpp getRenderTform: a captured mirror is drawn between its captured and current place.</summary>
    [Fact]
    public void The_mirror_s_render_transform_is_tweened()
    {
        var (w, cam) = Scene();
        cam.SetPosition(0, 3, -4);
        var mirror = w.CreateMirror();
        w.Capture();
        mirror.SetPosition(0, 1, 0);
        var pre = Assert.Single(w.BuildRenderList(0.5f, 320, 240).PrePasses);
        Assert.Equal(-2f, pre.Pass.Transform.Translation.Y, 5);   // through y = 0.5
    }

    [Fact]
    public void Kinds_see_a_reflected_pass()
    {
        var (w, cam) = Scene();
        cam.SetPosition(0, 1, -4);
        w.CreateMirror();
        var sprite = w.CreateSprite();
        sprite.SetPosition(0, 2, 4);
        var list = w.BuildRenderList(1, 320, 240);
        Assert.Same(SpriteDrawSource.Front, list.Cameras[0].Items.Single(i => i.Entity == sprite).Source);
        Assert.Same(SpriteDrawSource.Reflected, list.PrePasses[0].Pass.Items.Single(i => i.Entity == sprite).Source);
    }

    /// <summary>Planes keep their eye-side rule with the reflected eye: a ground plane at the mirror is seen from
    /// below in the reflection (nothing); a plane below the mirror is above the reflected eye and is drawn, as
    /// Blitz3D counts it in TrisRendered (its polygon is then back-facing, see MirrorSmokeTests).</summary>
    [Fact]
    public void Planes_follow_the_eye_side_rule_with_the_reflected_eye()
    {
        var (w, cam) = Scene();
        cam.SetPosition(0, 1, -4);
        w.CreateMirror();
        var ground = w.CreatePlane();
        var below = w.CreatePlane();
        below.SetPosition(0, -3, 0);
        var list = w.BuildRenderList(1, 320, 240);
        Assert.Contains(list.Cameras[0].Items, i => i.Entity == ground);
        Assert.Contains(list.Cameras[0].Items, i => i.Entity == below);
        Assert.DoesNotContain(list.PrePasses[0].Pass.Items, i => i.Entity == ground);
        Assert.Contains(list.PrePasses[0].Pass.Items, i => i.Entity == below);
    }

    /// <summary>Transparent items of the reflected pass are sorted far to near from the reflected eye.</summary>
    [Fact]
    public void Transparent_items_sort_by_the_reflected_eye()
    {
        var (w, cam) = Scene();
        cam.SetPosition(0, 10, 0);
        cam.SetRotation(90, 0, 0);
        var mirror = w.CreateMirror();
        mirror.SetPosition(0, 0, 0);
        var high = w.CreateCube();
        high.SetPosition(0, 4, 0);
        high.Alpha = 0.5f;
        var low = w.CreateCube();
        low.SetPosition(0, -4, 0);
        low.Alpha = 0.5f;
        var list = w.BuildRenderList(1, 320, 240);
        Assert.Equal([low, high], list.Cameras[0].Items.Select(i => i.Entity).Distinct().ToArray());
        // reflected eye at y = -10: the high cube is the farther one
        Assert.Equal([high, low], list.PrePasses[0].Pass.Items.Select(i => i.Entity).Distinct().ToArray());
    }

    // ---------------------------------------------------------------- the entity

    [Fact]
    public void A_mirror_is_created_under_its_parent_and_draws_nothing_itself()
    {
        var (w, cam) = Scene();
        var parent = w.CreatePivot();
        var m = w.CreateMirror(parent);
        Assert.Same(parent, m.Parent);
        Assert.IsType<Mirror>(m);
        var list = w.BuildRenderList(1, 320, 240);
        Assert.Empty(list.Cameras[0].Items);
        Assert.Empty(list.PrePasses[0].Pass.Items);
        Assert.Throws<ArgumentException>(() => w.CreateMirror(new World().CreatePivot()));
        parent.Free();
        Assert.Throws<ObjectDisposedException>(() => w.CreateMirror(parent));
        Assert.True(m.IsFreed);
        _ = cam;
    }

    /// <summary>mirror.h: <c>clone()</c> makes a Mirror (EntityClass of a copy "Mirror", confirmed on Blitz3D 1.98),
    /// shown, with its transform; the copy reflects too.</summary>
    [Fact]
    public void A_copy_of_a_mirror_is_a_mirror()
    {
        var (w, _) = Scene();
        var m = w.CreateMirror();
        m.SetPosition(0, 2, 0);
        m.Hidden = true;
        var copy = m.Copy();
        Assert.IsType<Mirror>(copy);
        Assert.False(copy.Hidden);
        Assert.Equal(new Vector3(0, 2, 0), copy.GetPosition());
        Assert.Same(copy, Assert.Single(w.BuildRenderList(1, 320, 240).PrePasses).Source);
    }

    [Fact]
    public void Mirror_scale_defaults_to_a_half_and_is_clamped()
    {
        var w = new World();
        Assert.Equal(0.5f, w.MirrorScale);
        w.MirrorScale = 1;
        Assert.Equal(1f, w.MirrorScale);
        w.MirrorScale = 0.25f;
        Assert.Equal(0.25f, w.MirrorScale);
        w.MirrorScale = 5;
        Assert.Equal(1f, w.MirrorScale);
        w.MirrorScale = 0;
        Assert.Equal(0.1f, w.MirrorScale);
        w.MirrorScale = -3;
        Assert.Equal(0.1f, w.MirrorScale);
        w.MirrorScale = float.PositiveInfinity;
        Assert.Equal(1f, w.MirrorScale);
        Assert.Throws<ArgumentOutOfRangeException>(() => w.MirrorScale = float.NaN);
        Assert.Equal(1f, w.MirrorScale);
    }

    [Fact]
    public void A_freed_mirror_throws()
    {
        var (w, _) = Scene();
        var m = w.CreateMirror();
        m.Free();
        Assert.Throws<ObjectDisposedException>(() => m.Copy());
        Assert.Throws<ObjectDisposedException>(() => m.SetPosition(0, 1, 0));
    }

    [Fact]
    public void Freeing_every_mirror_counts_down_to_none()
    {
        var (w, _) = Scene();
        var a = w.CreateMirror();
        var b = a.Copy();
        var parent = w.CreatePivot();
        w.CreateMirror(parent);
        Assert.Equal(3, w.MirrorCount);
        a.Free();
        parent.Free();
        Assert.Equal(1, w.MirrorCount);
        w.Clear();
        Assert.Equal(0, w.MirrorCount);
        _ = b;
    }
}
