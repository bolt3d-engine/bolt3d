using System.Numerics;
using Bolt.Scene;
using Bolt.Scene.Collision;
using Bolt.Scene.Geom;
using Plane = Bolt.Scene.Plane;

namespace Bolt.Tests.Scene;

/// <summary>
/// <see cref="Plane"/> (blitz3d/planemodel.cpp, bbblitz3d.cpp <c>bbCreatePlane</c>): defaults and divisions, the one
/// polygon drawn per camera (the camera's view volume cut by the plane y = 0 in the plane's own space, worked out by
/// hand in each test's comment), the eye-side rule in a camera's pass and a reflected one, texture coordinates, copies
/// and the hit test. Confirmed on Blitz3D 1.98 (tools/BlitzOracle, 2026-11-26): EntityClass of a plane is "Plane";
/// EntityInView tests a plane by its position; the LinePick numbers of <see cref="Hits"/>. What real Blitz3D shows on
/// screen (horizon, texture sliding, one-sidedness) is compared in Bolt.SmokeTests' PlaneSmokeTests.
/// </summary>
[Collection("GraphicsDevice")]
public sealed class PlaneTests
{
    // ---------------------------------------------------------------- helpers

    static (World World, CameraEntity Camera) Scene()
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, 320, 240);
        return (w, w.CreateCamera());
    }

    static IReadOnlyList<DrawItem> Items(World w) => w.BuildRenderList(1, 320, 240).Cameras[0].Items;

    /// <summary>The plane's one draw item of the first camera, or none.</summary>
    static PlaneView? View(World w, Plane p) =>
        Items(w).Where(i => i.Entity == p).Select(i => (PlaneView)i.Part!).SingleOrDefault();

    static Vector3[] Corners(PlaneView v) => v.Vertices.ToArray().Select(x => x.Position).ToArray();

    /// <summary>Every expected corner is one of the polygon's and the polygon has no others (order aside).</summary>
    static void AssertCorners(Vector3[] expected, PlaneView? view, float tolerance = 1e-3f)
    {
        Assert.NotNull(view);
        var actual = Corners(view);
        Assert.True(expected.Length == actual.Length, $"{actual.Length} corners: {string.Join(" ", actual)}");
        foreach (var e in expected)
            Assert.True(actual.Any(a => Vector3.Distance(a, e) < tolerance), $"no corner near {e}: {string.Join(" ", actual)}");
    }

    /// <summary>Twice the signed area of the polygon over (x, z): negative is Blitz3D's front-facing order (clockwise
    /// seen from +y in its left-handed space, as planemodel.cpp's top left, top right, bottom right, bottom left).</summary>
    static float SignedArea(PlaneView v)
    {
        var c = Corners(v);
        float a = 0;
        for (int k = 0; k < c.Length; k++)
        {
            var (p, q) = (c[k], c[(k + 1) % c.Length]);
            a += p.X * q.Z - q.X * p.Z;
        }
        return a;
    }

    // ---------------------------------------------------------------- defaults

    [Fact]
    public void A_created_plane_has_one_division_no_surfaces_and_a_plain_brush()
    {
        var (w, _) = Scene();
        var parent = w.CreatePivot();
        var p = w.CreatePlane(parent: parent);
        Assert.Same(parent, p.Parent);
        Assert.Equal(1, p.Divisions);
        Assert.Empty(p.Surfaces);
        Assert.Equal((MaterialBlend.Replace, MaterialEffects.None), (p.Blend, p.Effects));
        Assert.Equal(20, w.CreatePlane(20).Divisions);
    }

    [Fact]
    public void Divisions_outside_one_to_twenty_throw()
    {
        // bbCreatePlane (debug): "Illegal number of segments" outside 1..20; the Blitz command raises that text.
        var (w, _) = Scene();
        Assert.Throws<ArgumentOutOfRangeException>(() => w.CreatePlane(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => w.CreatePlane(21));
        Assert.Throws<ArgumentOutOfRangeException>(() => w.CreatePlane(-1));
    }

    [Fact]
    public void Freed_planes_and_parents_of_another_world_throw()
    {
        var (w, _) = Scene();
        Assert.Throws<ArgumentException>(() => w.CreatePlane(1, new World().CreatePivot()));
        var p = w.CreatePlane();
        p.Free();
        Assert.Throws<ObjectDisposedException>(() => _ = p.Divisions);
    }

    // ---------------------------------------------------------------- the polygon

    /// <summary>Camera at (0,10,0) looking straight down (pitch 90), 320x240, zoom 1: the view volume is 1 wide and
    /// 0.75 high per unit of distance on each side; the plane is 10 away, nearer than the far range (1000), so the
    /// polygon is the cross-section there: x within 10, z within 7.5 (the camera's up is +z).</summary>
    [Fact]
    public void Seen_from_above_the_polygon_is_the_view_volume_s_cross_section()
    {
        var (w, cam) = Scene();
        cam.SetPosition(0, 10, 0);
        cam.SetRotation(90, 0, 0);
        var p = w.CreatePlane();
        var v = View(w, p);
        AssertCorners([new(-10, 0, 7.5f), new(10, 0, 7.5f), new(10, 0, -7.5f), new(-10, 0, -7.5f)], v);
        Assert.True(SignedArea(v!) < 0);
        Assert.Equal(2, v!.Indices.Length / 3);
        foreach (var x in v.Vertices) Assert.Equal(new Vector3(0, 1, 0), x.Normal);
        foreach (var x in v.Vertices) Assert.Equal(Color.White, x.Color);
    }

    /// <summary>A level camera at height 1 with range 1..50: the bottom side of the view volume (y = -0.75 z in camera
    /// space) meets the ground (y = -1) at z = 4/3, the sides (|x| = z) bound it, and the far plane z = 50 ends it, so
    /// the polygon reaches from x within 4/3 at z = 4/3 to x within 50 at z = 50.</summary>
    [Fact]
    public void The_far_range_ends_the_polygon()
    {
        var (w, cam) = Scene();
        cam.SetPosition(0, 1, 0);
        (cam.Near, cam.Far) = (1, 50);
        var p = w.CreatePlane();
        const float n = 4f / 3;
        AssertCorners([new(-n, 0, n), new(n, 0, n), new(50, 0, 50), new(-50, 0, 50)], View(w, p));
    }

    /// <summary>The polygon is in the plane's own space and drawn through its render transform: moved by (0.5,0,0.25)
    /// the corners of the straight-down view are shifted back by that much; scaled (2,1,3) they are divided by it.</summary>
    [Fact]
    public void The_polygon_is_in_the_plane_s_own_space()
    {
        var (w, cam) = Scene();
        cam.SetPosition(0, 10, 0);
        cam.SetRotation(90, 0, 0);
        var p = w.CreatePlane();
        p.SetPosition(0.5f, 0, 0.25f);
        AssertCorners([new(-10.5f, 0, 7.25f), new(9.5f, 0, 7.25f), new(9.5f, 0, -7.75f), new(-10.5f, 0, -7.75f)], View(w, p));
        Assert.Equal(p.WorldMatrix, Items(w).Single(i => i.Entity == p).Transform);

        p.SetPosition(0, 0, 0);
        p.SetScale(2, 1, 3);
        AssertCorners([new(-5, 0, 2.5f), new(5, 0, 2.5f), new(5, 0, -2.5f), new(-5, 0, -2.5f)], View(w, p));
    }

    // ---------------------------------------------------------------- one-sided

    [Fact]
    public void Nothing_is_drawn_with_the_eye_on_or_below_the_plane()
    {
        // planemodel.cpp: if( eye.y<=0 ) return; (the eye in the plane's own space)
        var (w, cam) = Scene();
        cam.SetRotation(-30, 0, 0);
        var p = w.CreatePlane();
        cam.SetPosition(0, -1, 0);
        Assert.Null(View(w, p));
        cam.SetPosition(0, 0, 0);
        Assert.Null(View(w, p));
        cam.SetPosition(0, 0.001f, 0);
        cam.SetRotation(30, 0, 0);
        Assert.NotNull(View(w, p));
        p.SetPosition(0, 0.5f, 0);   // the plane moved above the eye
        Assert.Null(View(w, p));
    }

    /// <summary>Rolled 180 the plane faces down: the eye below it is above it in its own space, so it is drawn from
    /// below (xfighter's cloud layer) and not from above. Its local x is the world's -x (roll 180: I = (-1,0,0)).</summary>
    [Fact]
    public void A_plane_rolled_over_is_seen_from_below()
    {
        var (w, cam) = Scene();
        cam.SetPosition(0, 0, 0);
        cam.SetRotation(-90, 0, 0);   // looking straight up
        var p = w.CreatePlane();
        p.SetPosition(0, 10, 0);
        p.SetRotation(0, 0, 180);
        var v = View(w, p);
        // camera up is -z when looking up (pitch -90: J = (0,0,-1)... the cross-section is 20 x 15 either way
        AssertCorners([new(-10, 0, 7.5f), new(10, 0, 7.5f), new(10, 0, -7.5f), new(-10, 0, -7.5f)], v);
        cam.SetPosition(0, 20, 0);
        cam.SetRotation(90, 0, 0);
        Assert.Null(View(w, p));
    }

    /// <summary>The winding follows planemodel.cpp's corners (top left, top right, bottom right, bottom left of the
    /// view in the plane's space): front-facing on screen whatever the plane's handedness. A plane mirrored by a
    /// negative scale gets the other order in its own space (which its transform turns back).</summary>
    [Fact]
    public void A_mirrored_plane_gets_the_other_order_in_its_own_space()
    {
        var (w, cam) = Scene();
        cam.SetPosition(0, 10, 0);
        cam.SetRotation(90, 0, 0);
        var p = w.CreatePlane();
        p.SetScale(-1, 1, 1);
        Assert.True(SignedArea(View(w, p)!) > 0);
    }

    /// <summary>In a reflected (mirror) pass the eye is the reflected camera's (RenderCollector.Eye): a camera above a
    /// mirror at y = 0 sees the plane's underside there, so nothing; a camera below sees it from above, with its
    /// polygon in the same on-screen order as in a camera's own pass.</summary>
    [Fact]
    public void The_eye_side_rule_is_evaluated_in_a_reflected_pass()
    {
        var (w, cam) = Scene();
        var p = w.CreatePlane();
        PlaneView? Reflected(float camY, float pitch)
        {
            cam.SetPosition(0, camY, -5);
            cam.SetRotation(pitch, 0, 0);
            // world.cpp: t * scale(1,-1,1) * -t * camera, the mirror at the origin unturned (t = identity)
            var reflected = new BTransform(BMatrix.Scale(1, -1, 1)) * cam.WorldTform;
            var items = new List<DrawItem>();
            var c = new RenderCollector(1);
            c.BeginCamera(cam, reflected, reflected: true, items);
            Assert.True(p.PrepareRender(1));
            c.Collect(p, DepthMode.TestAndWrite, DepthMode.Test);
            return items.Select(i => (PlaneView)i.Part!).SingleOrDefault();
        }
        Assert.Null(Reflected(2, 20));
        var v = Reflected(-2, -20);
        Assert.NotNull(v);
        // Clockwise on screen as in a camera's own pass (a positive area here, the reflected camera turning the
        // handedness around), as planemodel.cpp builds it from the view's corners. The mirror pass flips culling, so
        // this is back-facing there: confirmed on Blitz3D 1.98, a plane is only seen in a mirror when two-sided
        // (MirrorSmokeTests.A_plane_below_the_mirror_is_back_facing_in_the_reflection).
        Assert.True(SignedArea(v) > 0);
    }

    [Fact]
    public void A_faded_out_plane_draws_nothing()
    {
        var (w, cam) = Scene();
        cam.SetPosition(0, 5, 0);
        cam.SetRotation(90, 0, 0);
        var p = w.CreatePlane();
        p.AutoFade(1, 2);
        Assert.Null(View(w, p));
        p.AutoFade(1, 20);
        Assert.Equal(1 - (5f - 1) / 19, Items(w).Single(i => i.Entity == p).Alpha, 1e-6f);
    }

    // ---------------------------------------------------------------- texture coordinates

    [Fact]
    public void Texture_coordinates_are_the_local_x_and_z()
    {
        var (w, cam) = Scene();
        cam.SetPosition(0.3f, 10, 0.2f);
        cam.SetRotation(90, 0, 0);
        var p = w.CreatePlane();
        p.SetScale(2, 1, 2);
        foreach (var x in View(w, p)!.Vertices)
        {
            Assert.Equal(new Vector2(x.Position.X, x.Position.Z), x.TexCoord0);
            Assert.Equal(x.TexCoord0, x.TexCoord1);
        }
    }

    /// <summary>Far from the origin the texture coordinates are taken relative to the eye's cell (the integer part of
    /// the eye's local x and z, or of x / scale for a scaled texture) so they stay small near the viewer: the texture
    /// repeats, so the picture is the same. Not done where it would change the picture: a rotated texture, layers of
    /// different scales, a clamped axis.</summary>
    [Fact]
    public void Far_from_the_origin_texture_coordinates_are_kept_small_where_the_texture_repeats()
    {
        var (w, cam) = Scene();
        cam.SetPosition(1000.3f, 10, 2000.2f);
        cam.SetRotation(90, 0, 0);
        var p = w.CreatePlane();
        Vector2 Shift()
        {
            var x = View(w, p)!.Vertices[0];
            return new Vector2(x.Position.X, x.Position.Z) - x.TexCoord0;
        }
        Assert.Equal(new Vector2(1000, 2000), Shift());

        var t = WorldTexture.Create(4, 4);
        p.SetTexture(t);
        Assert.Equal(new Vector2(1000, 2000), Shift());
        t.Scale = new Vector2(3, 0.5f);
        Assert.Equal(new Vector2(999, 2000), Shift());   // floor(1000.3 / 3) * 3, floor(2000.2 / 0.5) * 0.5
        t.RotationDegrees = 30;
        Assert.Equal(Vector2.Zero, Shift());
        t.RotationDegrees = 0;
        var t2 = WorldTexture.Create(4, 4);
        p.SetTexture(t2, layer: 1);
        Assert.Equal(Vector2.Zero, Shift());   // layer 1 at scale 1: 3 and 1 differ on u, 0.5 and 1 on v
        t2.Scale = new Vector2(3, 0.5f);
        Assert.Equal(new Vector2(999, 2000), Shift());
        var clamped = WorldTexture.Create(4, 4, TextureFlags.Color | TextureFlags.ClampU);
        clamped.Scale = new Vector2(3, 0.5f);
        p.SetTexture(clamped, layer: 2);
        Assert.Equal(new Vector2(0, 2000), Shift());
    }

    // ---------------------------------------------------------------- copy, view, hit test

    [Fact]
    public void A_copy_is_a_plane_with_the_same_divisions_and_brush()
    {
        var (w, cam) = Scene();
        cam.SetPosition(0, 10, 0);
        cam.SetRotation(90, 0, 0);
        var p = w.CreatePlane(7);
        p.Color = new Color(10, 20, 30);
        p.Hidden = true;
        var copy = p.Copy();
        Assert.IsType<Plane>(copy);
        Assert.Equal(7, copy.Divisions);
        Assert.False(copy.Hidden);
        Assert.Equal(new Color(10, 20, 30), copy.Color);
        Assert.NotNull(View(w, copy));
        Assert.Null(View(w, p));
    }

    [Fact]
    public void IsInView_tests_a_plane_by_its_position()
    {
        // Blitz3D 1.98: a plane at (0,0,10) 1, (0,0,-10) 0, (20,0,10) 0, (10.5,0,10) 0, (0,-8,10) 0
        var (w, cam) = Scene();
        var p = w.CreatePlane();
        var bad = new List<string>();
        foreach (var (x, y, z, expected) in new[] { (0f, 0f, 10f, true), (0f, 0f, -10f, false), (20f, 0f, 10f, false),
                     (10.5f, 0f, 10f, false), (0f, -8f, 10f, false) })
        {
            p.SetPosition(x, y, z);
            if (cam.IsInView(p) != expected) bad.Add($"({x},{y},{z})");
        }
        Assert.True(bad.Count == 0, "wrong: " + string.Join(", ", bad));
    }

    /// <summary>
    /// LinePick x,y,z,dx,dy,dz,radius against a plane with EntityPickMode 2 (picking calls planemodel.cpp
    /// <c>collide</c> with the world transform; PickedX/Y/Z = line * time - normal * radius). Blitz3D 1.98 printed
    /// (hit, PickedTime, PickedX/Y/Z, PickedNX/NY/NZ):
    /// <code>
    /// 0 plane at rest, (0,5,0) (0,-10,0) r 0           1 0.5 0 0 0 0 1 0
    /// 1 (1,5,2) (3,-10,1) r 1                          1 0.4 2.2 0 2.4 0 1 0
    /// 2 plane at (0,2,0) pitch 30, (0,5,0) (0,-10,0) r 0.5   1 0.242265 0 2.14434 -0.25 0 0.866025 0.5
    /// 3 plane scaled (1,2,1), (0,5,0) (0,-10,0) r 1    1 0.3 0 1 0 0 1 0  (the radius is taken in the plane's space)
    /// 4 rolled 180, (0,-5,0) (0,10,0) r 0.5            1 0.45 -4.37114e-8 0 0 8.74228e-8 -1 0
    /// 5 unturned, from below (0,-5,0) (0,10,0) r 0     0 (no hit: moving out of the plane's back)
    /// 6 scaled (3,1,0.5) turned (20,40,10) at (1,-1,2), (2,6,1) (-1,-12,2) r 0.25
    ///                                                   1 0.547851 1.53953 -0.805571 2.0591 -0.349529 0.925417 0.146403
    /// 7 (0,0.5,0) (4,-1,0) r 1, starting inside        0 (Collision::update: behind by more than COLLISION_EPSILON)
    /// </code>
    /// </summary>
    public static TheoryData<int, bool, float, float, float, float, float, float, float> Hits => new()
    {
        { 0, true, 0.5f, 0, 0, 0, 0, 1, 0 },
        { 1, true, 0.4f, 2.2f, 0, 2.4f, 0, 1, 0 },
        { 2, true, 0.242265f, 0, 2.14434f, -0.25f, 0, 0.866025f, 0.5f },
        { 3, true, 0.3f, 0, 1, 0, 0, 1, 0 },
        { 4, true, 0.45f, -4.37114e-8f, 0, 0, 8.74228e-8f, -1, 0 },
        { 5, false, 1, 0, 0, 0, 0, 0, 0 },
        { 6, true, 0.547851f, 1.53953f, -0.805571f, 2.0591f, -0.349529f, 0.925417f, 0.146403f },
        { 7, false, 1, 0, 0, 0, 0, 0, 0 },
    };

    [Theory]
    [MemberData(nameof(Hits))]
    public void The_hit_test_is_planemodel_cpp_s(int n, bool hit, float time, float x, float y, float z, float nx, float ny, float nz)
    {
        var (w, _) = Scene();
        var p = w.CreatePlane();
        BVector o, d;
        float r;
        switch (n)
        {
            case 0: (o, d, r) = (new(0, 5, 0), new(0, -10, 0), 0); break;
            case 1: (o, d, r) = (new(1, 5, 2), new(3, -10, 1), 1); break;
            case 2: p.SetPosition(0, 2, 0); p.SetRotation(30, 0, 0); (o, d, r) = (new(0, 5, 0), new(0, -10, 0), 0.5f); break;
            case 3: p.SetScale(1, 2, 1); (o, d, r) = (new(0, 5, 0), new(0, -10, 0), 1); break;
            case 4: p.SetRotation(0, 0, 180); (o, d, r) = (new(0, -5, 0), new(0, 10, 0), 0.5f); break;
            case 5: (o, d, r) = (new(0, -5, 0), new(0, 10, 0), 0); break;
            case 6:
                p.SetScale(3, 1, 0.5f); p.SetRotation(20, 40, 10); p.SetPosition(1, -1, 2);
                (o, d, r) = (new(2, 6, 1), new(-1, -12, 2), 0.25f);
                break;
            default: (o, d, r) = (new(0, 0.5f, 0), new(4, -1, 0), 1); break;
        }
        var line = new BLine(o, d);
        var result = HitResult.None;
        Assert.Equal(hit, p.TestHit(new HitQuery(line, r, p.WorldTform), ref result));
        if (!hit)
        {
            Assert.Equal(1, result.Time);
            return;
        }
        var at = line * result.Time - result.Normal * r;   // world.cpp traceRay's picked coordinates
        // the printed numbers have six digits; last-digit float differences from the x87 are not chased
        Assert.Equal(time, result.Time, 1e-5f);
        Assert.Equal(new Vector3(x, y, z), at.ToNumerics(), new Vec3Tolerance(2e-5f));
        Assert.Equal(new Vector3(nx, ny, nz), result.Normal.ToNumerics(), new Vec3Tolerance(2e-6f));
    }

    [Fact]
    public void A_hit_further_than_the_one_so_far_is_ignored()
    {
        var (w, _) = Scene();
        var p = w.CreatePlane();
        var result = HitResult.None;
        result.Time = 0.4f;
        Assert.False(p.TestHit(new HitQuery(new BLine(new BVector(0, 5, 0), new BVector(0, -10, 0)), 0, p.WorldTform), ref result));
        Assert.Equal(0.4f, result.Time);
    }

    /// <summary>
    /// A sphere dropped onto a plane stops on it. The Blitz program and what real Blitz3D 1.98 printed:
    /// <code>
    /// p=CreatePlane() : EntityType p,2
    /// s=CreatePivot() : EntityType s,1 : EntityRadius s,1 : PositionEntity s,0.3,5,0.2
    /// Collisions 1,2,2,1
    /// For i=1 To 30 : TranslateEntity s,0.05,-0.3,0 : UpdateWorld : Next
    /// Print EntityX(s)+" "+EntityY(s)+" "+EntityZ(s)+" "+CountCollisions(s)
    /// Print CollisionNX(s,1)+" "+CollisionNY(s,1)+" "+CollisionNZ(s,1)+" "+CollisionX(s,1)+" "+CollisionY(s,1)+" "+CollisionZ(s,1)+" "+CollisionTime(s,1)
    /// </code>
    /// printed <c>0.9665 1.001 0.2 1</c> and <c>0.0 1.0 0.0 0.966667 0.0 0.2 0.00333349</c>: the sphere rests at the
    /// radius plus world.cpp's COLLISION_EPSILON (0.001) above the plane, the stop response holding x too.
    /// </summary>
    [Fact]
    public void A_sphere_dropped_onto_the_plane_stops_on_it()
    {
        using var w = new World();
        var p = w.CreatePlane();
        p.CollisionType = 2;
        var s = w.CreatePivot();
        s.CollisionType = 1;
        s.SetRadius(1);
        s.SetPosition(0.3f, 5, 0.2f);
        w.Collisions(1, 2, 2, 1);
        for (var i = 1; i <= 30; i++)
        {
            s.Translate(0.05f, -0.3f, 0);
            w.Update();
        }
        var at = s.GetPosition(true);
        Assert.Equal(0.9665f, at.X, 1e-5f);
        Assert.Equal(1.001f, at.Y, 1e-5f);
        Assert.Equal(0.2f, at.Z, 1e-6f);
        var c = Assert.Single(s.Collisions);
        Assert.Equal(new Vector3(0, 1, 0), c.Normal);
        Assert.Same(p, c.Entity);
        Assert.Equal(new Vector3(0.966667f, 0, 0.2f), c.Position, new Vec3Tolerance(2e-6f));
        Assert.Equal(0.00333349f, c.Time, 1e-6f);   // printed six digits; x87 last-digit differences not chased
    }

    /// <summary>
    /// A sphere touching the plane (exactly its radius away in the plane's space, where planemodel.cpp's
    /// <c>t_intersect</c> is 0/0 = NaN for a move along the plane) or moving along it is not stopped. Blitz 1.98:
    /// <code>
    /// p=CreatePlane() : EntityType p,2 : Collisions 1,2,2,2
    /// Try(label,x,y,z,r,dx,dy,dz): a pivot of type 1 and radius r at (x,y,z), TranslateEntity dx,dy,dz, UpdateWorld
    /// flat-x (0,1,0) r1 +(1,0,0)     -> 0 collisions, at 1 1 0
    /// flat-z (0,1,0) r1 +(0,0,1)     -> 0, at 0 1 1
    /// flat-in (0,0.5,0) r1 +(1,0,0)  -> 0, at 1 0.5 0
    /// RotateEntity p,0,0,30
    /// rot-z TFormPoint(0,1,0,p,0) r1 +(0,0,1)          -> 0, at -0.5 0.866025 1
    /// rot-x (-0.5,0.866025,0) r1 +TFormVector(1,0,0,p,0) -> 0, at 0.366025 1.36602 0
    /// rot-z2 TFormPoint(0,2,0,p,0) r2 +(0,0,1)         -> 0, at -1 1.73205 1
    /// </code>
    /// </summary>
    [Fact]
    public void A_sphere_moving_along_the_plane_at_its_radius_is_not_stopped()
    {
        using var w = new World();
        var p = w.CreatePlane();
        p.CollisionType = 2;
        w.Collisions(1, 2, 2, 2);
        var wrong = new List<string>();
        void Try(string label, Vector3 at, float r, Vector3 move, Vector3 expected)
        {
            var s = w.CreatePivot();
            s.CollisionType = 1;
            s.SetRadius(r);
            s.SetPosition(at.X, at.Y, at.Z);
            s.Translate(move.X, move.Y, move.Z);
            w.Update();
            var end = s.GetPosition(true);
            if (s.Collisions.Count != 0 || Vector3.Distance(end, expected) > 1e-5f)
                wrong.Add($"{label}: {s.Collisions.Count} collisions, at {end}");
            s.Free();
        }
        Try("flat-x", new(0, 1, 0), 1, new(1, 0, 0), new(1, 1, 0));
        Try("flat-z", new(0, 1, 0), 1, new(0, 0, 1), new(0, 1, 1));
        Try("flat-in", new(0, 0.5f, 0), 1, new(1, 0, 0), new(1, 0.5f, 0));
        p.SetRotation(0, 0, 30);
        var tf = p.WorldTform;
        var on1 = (tf * new BVector(0, 1, 0)).ToNumerics();
        Try("rot-z", on1, 1, new(0, 0, 1), new(-0.5f, 0.866025f, 1));
        Try("rot-x", new(-0.5f, 0.866025f, 0), 1, (tf.M * new BVector(1, 0, 0)).ToNumerics(), new(0.366025f, 1.36602f, 0));
        Try("rot-z2", (tf * new BVector(0, 2, 0)).ToNumerics(), 2, new(0, 0, 1), new(-1, 1.73205f, 1));
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }

    sealed class Vec3Tolerance(float tolerance) : IEqualityComparer<Vector3>
    {
        public bool Equals(Vector3 a, Vector3 b) => Vector3.Distance(a, b) < tolerance;

        public int GetHashCode(Vector3 v) => 0;
    }
}
