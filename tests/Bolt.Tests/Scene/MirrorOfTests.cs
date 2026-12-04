using System.Numerics;
using Bolt.Scene;
using Bolt.Scene.Geom;

namespace Bolt.Tests.Scene;

/// <summary>
/// <see cref="Entity.MirrorOf"/>: the entity's world transform becomes the source's reflected in the plane entity's
/// local XZ plane, checked by reflecting points by hand (<c>p - 2 (p - o).n n</c>) for a plane at y = 0, tilted,
/// moved, scaled, and for an entity under a turned, scaled parent; mirroring twice gives the source back; the mark
/// (<see cref="Entity.IsMirrored"/>), what clears it, the angles read back, the arguments, and what the mark changes in
/// the render list (sprites and planes of a marked camera's pass are drawn the other way round). Pictures are in
/// Bolt.SmokeTests' MirrorOfSmokeTests. Degenerate inputs (a plane, source or parent scaled to 0, a position that is
/// not finite) leave the entity as it was.
/// </summary>
[Collection("GraphicsDevice")]
public sealed class MirrorOfTests
{
    static readonly Vector3[] Points = [Vector3.Zero, new(1, 2, 3), new(-2, 0.5f, 1), new(0, -1, 4)];

    static (World World, CameraEntity Camera) Scene()
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, 320, 240);
        var cam = w.CreateCamera();
        cam.SetPosition(1, 2, -4);
        cam.SetRotation(30, 20, 10);
        return (w, cam);
    }

    static Vector3 ReflectPoint(Vector3 p, Vector3 o, Vector3 n) => p - 2 * Vector3.Dot(p - o, n) * n;

    static void Near(Vector3 expected, Vector3 actual, string what, float tolerance = 1e-4f) =>
        Assert.True(Vector3.Distance(expected, actual) <= tolerance * MathF.Max(1, expected.Length()),
            $"{what}: expected {expected}, got {actual}");

    /// <summary>Each point of <paramref name="mirrored"/>'s own space lands where the same point of
    /// <paramref name="source"/>'s space, reflected by hand in <paramref name="plane"/>'s XZ plane, is; and the world
    /// matrix is the one <see cref="Mirror.Reflect"/> gives.</summary>
    static void AssertMirrorImage(Entity mirrored, Entity source, Entity plane)
    {
        var m = plane.WorldTform;
        var n = Vector3.Normalize(m.M.J.ToNumerics());
        var o = m.V.ToNumerics();
        foreach (var p in Points)
            Near(ReflectPoint(Entity.TFormPoint(p, source, null), o, n), Entity.TFormPoint(p, mirrored, null), $"point {p}");
        var expected = Mirror.Reflect(m, source.WorldTform).ToNumerics();
        var actual = mirrored.WorldMatrix;
        for (var r = 0; r < 4; r++)
            for (var c = 0; c < 3; c++)
                Assert.True(MathF.Abs(expected[r, c] - actual[r, c]) <= 1e-4f * MathF.Max(1, MathF.Abs(expected[r, c])),
                    $"world matrix [{r},{c}]: expected {expected[r, c]}, got {actual[r, c]}");
        Assert.True(mirrored.WorldTform.M.Determinant() < 0, "a mirror image turns the handedness around");
    }

    // ---------------------------------------------------------------- the transform

    [Fact]
    public void A_plane_at_y_zero_negates_y()
    {
        var (w, cam) = Scene();
        var water = w.CreatePivot();
        var e = w.CreatePivot();
        Assert.True(e.MirrorOf(cam, water));
        AssertMirrorImage(e, cam, water);
        Near(new Vector3(1, -2, -4), e.GetPosition(global: true), "position");
        Assert.True(e.IsMirrored);
    }

    [Fact]
    public void A_tilted_moved_and_scaled_plane_reflects_through_its_own_plane()
    {
        var (w, cam) = Scene();
        var plane = w.CreatePivot();
        plane.SetPosition(2, 1, 3);
        plane.SetRotation(0, 0, 30);
        var e = w.CreatePivot();
        e.MirrorOf(cam, plane);
        AssertMirrorImage(e, cam, plane);

        plane.SetRotation(30, -50, 20);
        plane.SetScale(2, 0.5f, 3);   // the scale of its own axes leaves the plane where it is
        e.MirrorOf(cam, plane);
        AssertMirrorImage(e, cam, plane);
    }

    [Fact]
    public void Under_a_turned_scaled_parent_the_world_transform_is_the_reflection()
    {
        var (w, cam) = Scene();
        var plane = w.CreatePivot();
        plane.SetPosition(0, -1, 2);
        plane.SetRotation(20, 0, 30);
        var parent = w.CreatePivot();
        parent.SetPosition(3, 4, 5);
        parent.SetRotation(10, 40, -20);
        parent.SetScale(2, 2, 2);
        var e = w.CreatePivot(parent);
        e.MirrorOf(cam, plane);
        AssertMirrorImage(e, cam, plane);

        // kept through the parent: the entity moves with it afterwards
        var before = e.WorldMatrix;
        parent.Translate(1, 0, 0);
        Assert.Equal(before.M41 + 1, e.WorldMatrix.M41, 4);
        Assert.True(e.IsMirrored);
    }

    [Fact]
    public void The_source_may_have_a_parent_and_scale_of_its_own()
    {
        var (w, cam) = Scene();
        var rig = w.CreatePivot();
        rig.SetPosition(-1, 3, 0);
        rig.SetRotation(0, 70, 0);
        cam.SetParent(rig, keepGlobal: false);
        cam.SetScale(1, 2, 0.5f);
        var plane = w.CreatePivot();
        plane.SetRotation(0, 0, -30);
        var e = w.CreatePivot();
        e.MirrorOf(cam, plane);
        AssertMirrorImage(e, cam, plane);
    }

    [Fact]
    public void Mirroring_twice_gives_the_source_s_transform_back()
    {
        var (w, cam) = Scene();
        var plane = w.CreatePivot();
        plane.SetPosition(1, 1, 1);
        plane.SetRotation(10, 20, 30);
        var once = w.CreatePivot();
        var twice = w.CreatePivot();
        once.MirrorOf(cam, plane);
        twice.MirrorOf(once, plane);
        AssertSameWorld(cam, twice);
        Assert.True(once.IsMirrored);
        Assert.False(twice.IsMirrored);   // the mirror image of a mirror image is not mirrored

        // an entity may be its own source: in place, twice
        var e = w.CreatePivot();
        e.SetPosition(-3, 2, 5);
        e.SetRotation(-15, 100, 5);
        var start = e.WorldMatrix;
        e.MirrorOf(e, plane);
        Assert.True(e.IsMirrored);
        e.MirrorOf(e, plane);
        Assert.False(e.IsMirrored);
        AssertMatrixNear(start, e.WorldMatrix);
    }

    static void AssertSameWorld(Entity expected, Entity actual) => AssertMatrixNear(expected.WorldMatrix, actual.WorldMatrix);

    static void AssertMatrixNear(Matrix4x4 expected, Matrix4x4 actual)
    {
        for (var r = 0; r < 4; r++)
            for (var c = 0; c < 4; c++)
                Assert.True(MathF.Abs(expected[r, c] - actual[r, c]) <= 1e-4f * MathF.Max(1, MathF.Abs(expected[r, c])),
                    $"[{r},{c}]: expected {expected[r, c]}, got {actual[r, c]}");
    }

    [Fact]
    public void Angles_read_back_from_the_mirrored_matrix()
    {
        var w = new World();
        var cam = w.CreateCamera();
        cam.SetRotation(30, 20, 0);
        var e = w.CreatePivot();
        e.MirrorOf(cam, w.CreatePivot());
        // looking down at the water, the image looks up the same way round
        Assert.Equal(-30, e.Pitch(), 3);
        Assert.Equal(20, e.Yaw(), 3);
        Assert.Equal(0, e.Roll(), 3);
        Assert.Equal(-30, e.Pitch(global: true), 3);
        Assert.Equal(new Vector3(1, -1, 1), e.GetScale());

        // a source that is a reflection itself: two reflections make a turn, the scale stays positive
        var flipped = w.CreatePivot();
        flipped.SetScale(-1, 1, 1);
        e.MirrorOf(flipped, w.CreatePivot());
        Assert.Equal(new Vector3(1, 1, 1), e.GetScale());
        Assert.Equal(180, MathF.Abs(e.Roll()), 3);
        Assert.Equal(0, e.Pitch(), 3);
    }

    [Fact]
    public void Under_a_turned_unevenly_scaled_parent_the_position_is_exact_and_the_axes_approximate()
    {
        var (w, cam) = Scene();
        var plane = w.CreatePivot();
        plane.SetRotation(0, 0, 20);
        var parent = w.CreatePivot();
        parent.SetPosition(3, 4, 5);
        parent.SetRotation(10, 40, -20);
        parent.SetScale(1, 1.25f, 0.8f);
        var e = w.CreatePivot(parent);
        e.MirrorOf(cam, plane);

        var expected = Mirror.Reflect(plane.WorldTform, cam.WorldTform);
        var actual = e.WorldTform;
        // the position is kept exactly: the local position is the reflected point seen from the parent
        Near(expected.V.ToNumerics(), actual.V.ToNumerics(), "position");
        // the axes are not: the parent's uneven scale seen through the result's turn is a shear, which a position,
        // rotation and scale cannot hold, so each world axis is only near the reflected one: with this parent (scaled
        // 1.25 and 0.8, the source's axes of length 1) the worst axis is 0.27 away; the test allows 0.35
        var lost = 0f;
        for (var a = 0; a < 3; a++)
        {
            var d = Vector3.Distance(expected.M[a].ToNumerics(), actual.M[a].ToNumerics());
            Assert.True(d <= 0.35f * expected.M[a].Length(), $"axis {a}: expected {expected.M[a]}, got {actual.M[a]}");
            lost = MathF.Max(lost, d);
        }
        Assert.True(lost > 1e-3f, "this parent does shear the result: if the axes came out exact, the case is no longer lossy");
        Assert.True(e.IsMirrored);
        Assert.True(actual.M.Determinant() < 0, "still a mirror image");
    }

    // ---------------------------------------------------------------- degenerate inputs leave the entity alone

    static void AssertUnchanged(Entity e, Vector3 pos, Vector3 rot, Vector3 scale, bool mirrored)
    {
        Assert.False(e.TransformHasNaN);
        Assert.Equal(pos, e.GetPosition());
        Assert.Equal(rot, new Vector3(e.Pitch(), e.Yaw(), e.Roll()));
        Assert.Equal(scale, e.GetScale());
        Assert.Equal(mirrored, e.IsMirrored);
    }

    public static TheoryData<string> DegenerateCases => ["plane scaled 0", "source scaled 0", "source at NaN", "source at infinity"];

    [Theory]
    [MemberData(nameof(DegenerateCases))]
    public void A_degenerate_plane_or_source_leaves_the_entity_as_it_was(string what)
    {
        var (w, cam) = Scene();
        var plane = w.CreatePivot();
        var source = w.CreatePivot();
        source.SetPosition(1, 2, 3);
        switch (what)
        {
            case "plane scaled 0": plane.SetScale(1, 0, 1); break;
            case "source scaled 0": source.SetScale(0, 1, 1); break;
            case "source at NaN": source.SetPosition(float.NaN, 0, 0); break;
            case "source at infinity": source.SetPosition(0, float.PositiveInfinity, 0); break;
        }

        foreach (var marked in new[] { false, true })
        {
            var e = w.CreateCamera();
            if (marked) e.MirrorOf(cam, w.CreatePivot());
            e.SetPosition(-1, 5, 2);
            e.SetRotation(10, 20, 30);
            var pos = e.GetPosition();
            var rot = new Vector3(e.Pitch(), e.Yaw(), e.Roll());
            var scale = e.GetScale();
            Assert.False(e.MirrorOf(source, plane));
            AssertUnchanged(e, pos, rot, scale, marked);
            e.Free();
        }
    }

    [Fact]
    public void A_parent_scaled_0_leaves_the_entity_as_it_was()
    {
        var (w, cam) = Scene();
        var parent = w.CreatePivot();
        var e = w.CreatePivot(parent);
        e.SetPosition(1, 1, 1);
        parent.SetScale(1, 1, 0);
        Assert.False(e.MirrorOf(cam, w.CreatePivot()));
        AssertUnchanged(e, new Vector3(1, 1, 1), Vector3.Zero, Vector3.One, false);
    }

    [Fact]
    public void Rendering_after_a_degenerate_MirrorOf_does_not_throw()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        var plane = w.CreatePivot();
        plane.SetScale(0, 0, 0);
        w.CreateCube().SetPosition(0, 0, 5);
        var image = w.CreateCamera();
        image.MirrorOf(cam, plane);
        var source = w.CreatePivot();
        source.SetPosition(float.NaN, 0, 0);
        cam.MirrorOf(source, w.CreatePivot());
        Assert.False(image.TransformHasNaN);
        Assert.False(cam.TransformHasNaN);
        w.Render(tf.Frame);
    }

    // ---------------------------------------------------------------- the mark

    [Fact]
    public void Set_scale_clears_the_mark_and_turning_or_moving_keeps_it()
    {
        var (w, cam) = Scene();
        var water = w.CreatePivot();
        var e = w.CreatePivot();
        Assert.False(e.IsMirrored);
        e.MirrorOf(cam, water);
        e.Turn(0, 10, 0);
        e.Move(0, 0, 1);
        e.SetPosition(1, 1, 1);
        e.SetRotation(5, 5, 5);
        Assert.True(e.IsMirrored);
        Assert.True(e.WorldTform.M.Determinant() < 0);
        e.SetScale(1, 1, 1);
        Assert.False(e.IsMirrored);

        e.MirrorOf(cam, water);
        e.SetScale(2, 2, 2, global: true);
        Assert.False(e.IsMirrored);
    }

    [Fact]
    public void Reparenting_that_keeps_the_world_transform_loses_the_reflection_and_the_mark()
    {
        var (w, cam) = Scene();
        var e = w.CreatePivot();
        e.MirrorOf(cam, w.CreatePivot());
        e.SetParent(w.CreatePivot(), keepGlobal: true);
        Assert.False(e.IsMirrored);
        Assert.True(e.WorldTform.M.Determinant() > 0);
    }

    [Fact]
    public void Copies_start_unmarked()
    {
        var (w, cam) = Scene();
        var e = w.CreatePivot();
        e.MirrorOf(cam, w.CreatePivot());
        var copy = e.Copy();
        Assert.False(copy.IsMirrored);
        var camCopy = w.CreateCamera();
        camCopy.MirrorOf(cam, w.CreatePivot());
        Assert.False(camCopy.Copy().IsMirrored);
    }

    // ---------------------------------------------------------------- arguments

    [Fact]
    public void Bad_arguments_throw()
    {
        var (w, cam) = Scene();
        var plane = w.CreatePivot();
        var e = w.CreatePivot();
        Assert.Throws<ArgumentNullException>(() => e.MirrorOf(null!, plane));
        Assert.Throws<ArgumentNullException>(() => e.MirrorOf(cam, null!));
        Assert.Throws<ArgumentException>(() => e.MirrorOf(cam, e));   // in itself

        var gone = w.CreatePivot();
        gone.Free();
        Assert.Throws<ArgumentException>(() => e.MirrorOf(gone, plane));
        Assert.Throws<ArgumentException>(() => e.MirrorOf(cam, gone));

        using var other = new World();
        Assert.Throws<ArgumentException>(() => e.MirrorOf(other.CreatePivot(), plane));
        Assert.Throws<ArgumentException>(() => e.MirrorOf(cam, other.CreatePivot()));

        Assert.False(e.IsMirrored);
        e.Free();
        Assert.Throws<ObjectDisposedException>(() => e.MirrorOf(cam, plane));
        Assert.Throws<ObjectDisposedException>(() => e.IsMirrored);
    }

    // ---------------------------------------------------------------- what the mark changes in the render list

    [Fact]
    public void A_marked_camera_s_pass_draws_sprites_the_other_way_round()
    {
        var (w, source) = Scene();
        source.Hidden = true;
        var cam = w.CreateCamera();
        cam.MirrorOf(source, w.CreatePivot());
        // on the water in front of the image (so also in front of the image's image, the source)
        var onWater = Entity.TFormPoint(new Vector3(0, 0, 4), cam, null);
        Assert.Equal(0, onWater.Y, 4);
        var sprite = w.CreateSprite();
        sprite.SetPosition(onWater.X, onWater.Y, onWater.Z);

        var own = Assert.Single(w.BuildRenderList(1, 320, 240).Cameras);
        Assert.Same(SpriteDrawSource.Reflected, own.Items.Single(i => i.Entity == sprite).Source);
        var rendered = Assert.Single(w.BuildRenderCameraList(cam).Cameras);
        Assert.Same(SpriteDrawSource.Reflected, rendered.Items.Single(i => i.Entity == sprite).Source);

        // a mirror's pass of a marked camera is a mirror image of a mirror image: the plain winding
        w.CreateMirror();
        var pre = Assert.Single(w.BuildRenderList(1, 320, 240).PrePasses);
        Assert.Same(SpriteDrawSource.Front, pre.Pass.Items.Single(i => i.Entity == sprite).Source);

        cam.SetScale(1, 1, 1);   // unmarked: as any camera
        Assert.Same(SpriteDrawSource.Front, w.BuildRenderList(1, 320, 240).Cameras[0].Items.Single(i => i.Entity == sprite).Source);
    }

    [Fact]
    public void A_camera_scaled_negatively_without_the_mark_draws_sprites_as_before()
    {
        var (w, cam) = Scene();
        var sprite = w.CreateSprite();
        var ahead = Entity.TFormPoint(new Vector3(0, 0, 4), cam, null);
        sprite.SetPosition(ahead.X, ahead.Y, ahead.Z);
        cam.SetScale(1, -1, 1);
        Assert.False(cam.IsMirrored);
        Assert.Same(SpriteDrawSource.Front, Assert.Single(w.BuildRenderList(1, 320, 240).Cameras).Items.Single(i => i.Entity == sprite).Source);
    }
}
