using System.Numerics;
using Bolt.Scene;

namespace Bolt.Tests.Scene;

/// <summary>
/// <see cref="Entity.Move(float, float, float, Entity)"/>: the entity's world position becomes the origin's world
/// position plus the origin's world rotation (scale ignored) applied to the offset; the entity's rotation and scale stay.
/// Expected points are worked out by hand for simple cases and, for an origin under a turned, scaled parent, through an
/// unscaled copy of its hierarchy (whose world matrix is the pure rotation). Covers the origin being the entity itself,
/// its child and its parent, a NaN or zero-scaled transform, a mirrored origin, and the arguments.
/// </summary>
public sealed class MoveWithOriginTests
{
    static void Near(Vector3 expected, Vector3 actual, string what = "world position", float tolerance = 1e-5f) =>
        Assert.True(Vector3.Distance(expected, actual) <= tolerance * MathF.Max(1, expected.Length()),
            $"{what}: expected {expected}, got {actual}");

    static (float, float, float) Angles(Entity e, bool global = false) => (e.Pitch(global), e.Yaw(global), e.Roll(global));

    [Fact]
    public void An_unturned_origin_adds_the_offset_to_its_world_position()
    {
        var w = new World();
        var origin = w.CreatePivot();
        origin.SetPosition(1, 2, 3);
        var e = w.CreatePivot();
        e.SetPosition(-7, 8, 9);
        e.Move(4, 5, 6, origin);
        Near(new Vector3(5, 7, 9), e.GetPosition(global: true));
    }

    /// <summary>Yaw 90 turns the X axis to +Z and the Z axis to -X (yaw is positive towards -X).</summary>
    [Fact]
    public void An_origin_turned_90_degrees_about_Y_measures_along_its_own_axes()
    {
        var w = new World();
        var origin = w.CreatePivot();
        origin.SetPosition(1, 0, 0);
        origin.SetRotation(0, 90, 0);
        var e = w.CreatePivot();
        e.Move(1, 0, 2, origin);
        Near(new Vector3(-1, 0, 1), e.GetPosition(global: true));
        e.Move(0, 3, 0, origin);
        Near(new Vector3(1, 3, 0), e.GetPosition(global: true));   // from the origin again, not from where e was
    }

    [Fact]
    public void A_scaled_origin_does_not_scale_the_offset()
    {
        var w = new World();
        var origin = w.CreatePivot();
        origin.SetPosition(1, 0, 0);
        origin.SetRotation(0, 90, 0);
        origin.SetScale(2, 3, 4);
        var e = w.CreatePivot();
        e.Move(1, 0, 2, origin);
        Near(new Vector3(-1, 0, 1), e.GetPosition(global: true));
    }

    /// <summary>The origin's world rotation is the product of the rotations up its hierarchy (entity.cpp
    /// <c>getWorldRotation</c>), scales ignored: the same as the world matrix of the same hierarchy unscaled.</summary>
    [Fact]
    public void An_origin_under_a_turned_scaled_parent_uses_its_world_rotation_without_the_scales()
    {
        var w = new World();
        var parent = w.CreatePivot();
        parent.SetPosition(3, -2, 5);
        parent.SetRotation(30, 45, 60);
        parent.SetScale(2, 0.5f, 1.5f);
        var origin = w.CreatePivot(parent);
        origin.SetPosition(1, 2, 3);
        origin.SetRotation(10, 20, 30);
        origin.SetScale(2, 3, 4);

        var unscaledParent = w.CreatePivot();
        unscaledParent.SetPosition(3, -2, 5);
        unscaledParent.SetRotation(30, 45, 60);
        var unscaledOrigin = w.CreatePivot(unscaledParent);
        unscaledOrigin.SetRotation(10, 20, 30);

        var offset = new Vector3(1, -2, 3);
        var e = w.CreatePivot();
        e.Move(offset.X, offset.Y, offset.Z, origin);
        var expected = origin.GetPosition(global: true) + Entity.TFormVector(offset, unscaledOrigin, null);
        Near(expected, e.GetPosition(global: true));
    }

    [Fact]
    public void A_parented_entity_lands_at_the_world_point_and_keeps_its_rotation_and_scale()
    {
        var w = new World();
        var parent = w.CreatePivot();
        parent.SetPosition(-4, 1, 2);
        parent.SetRotation(-20, 100, 5);
        parent.SetScale(1, 3, 0.25f);
        var e = w.CreatePivot(parent);
        e.SetPosition(1, 2, 3);
        e.SetRotation(10, 20, 30);
        e.SetScale(2, 3, 4);
        var origin = w.CreatePivot();
        origin.SetPosition(1, 0, 0);
        origin.SetRotation(0, 90, 0);
        var local = Angles(e);
        var global = Angles(e, global: true);
        var scale = e.GetScale();

        e.Move(1, 0, 2, origin);

        Near(new Vector3(-1, 0, 1), e.GetPosition(global: true));
        Assert.Equal(local, Angles(e));
        Assert.Equal(global, Angles(e, global: true));
        Assert.Equal(scale, e.GetScale());
        Assert.Same(parent, e.Parent);
    }

    /// <summary>The design's "origin 0, or none, is the entity itself": the four-argument move, bit for bit, also under a
    /// scaled parent (where measuring along the entity's world axes without scale would land elsewhere).</summary>
    [Fact]
    public void The_entity_itself_as_origin_is_the_ordinary_move()
    {
        var w = new World();
        var parent = w.CreatePivot();
        parent.SetRotation(30, 45, 60);
        parent.SetScale(2, 0.5f, 1.5f);
        var a = w.CreatePivot(parent);
        var b = w.CreatePivot(parent);
        foreach (var e in new[] { a, b })
        {
            e.SetPosition(1, 2, 3);
            e.SetRotation(10, 20, 30);
        }
        a.Move(1, 2, 3);
        b.Move(1, 2, 3, b);
        Assert.Equal(a.GetPosition(), b.GetPosition());
        Assert.Equal(a.GetPosition(global: true), b.GetPosition(global: true));
    }

    /// <summary>The point is measured from the origin as it is before the move; a child origin then moves with the
    /// entity, so the entity is not at the child's new position plus the offset.</summary>
    [Fact]
    public void A_child_as_origin_is_measured_where_it_was_before_the_move()
    {
        var w = new World();
        var e = w.CreatePivot();
        e.SetRotation(0, 90, 0);
        var child = w.CreatePivot(e);
        child.SetPosition(0, 0, 5);   // world (-5, 0, 0)
        Near(new Vector3(-5, 0, 0), child.GetPosition(global: true), "child before");

        e.Move(1, 0, 0, child);   // child's X axis is +Z

        Near(new Vector3(-5, 0, 1), e.GetPosition(global: true));
        Near(new Vector3(-10, 0, 1), child.GetPosition(global: true), "child after");
    }

    [Fact]
    public void The_parent_as_origin_measures_from_the_parent_without_its_scale()
    {
        var w = new World();
        var parent = w.CreatePivot();
        parent.SetPosition(2, 0, 0);
        parent.SetRotation(0, 90, 0);
        parent.SetScale(4, 4, 4);
        var e = w.CreatePivot(parent);
        e.SetPosition(7, 7, 7);
        e.Move(0, 0, 2, parent);
        Near(new Vector3(0, 0, 0), e.GetPosition(global: true));
        Near(new Vector3(0, 0, 0.5f), e.GetPosition(), "local position");   // 2 along the parent's Z, in its scale of 4
    }

    /// <summary>The origin's scale is ignored, so an origin scaled to 0 still measures; the moved entity's own parent
    /// scaled to 0 gives NaN (its local position is found through the parent's inverse), as PositionEntity's global form
    /// does, and so does an origin whose position is NaN.</summary>
    [Fact]
    public void Zero_scale_and_NaN()
    {
        var w = new World();
        var flat = w.CreatePivot();
        flat.SetPosition(1, 0, 0);
        flat.SetRotation(0, 90, 0);
        flat.SetScale(0, 0, 0);
        var e = w.CreatePivot();
        e.Move(1, 0, 2, flat);
        Near(new Vector3(-1, 0, 1), e.GetPosition(global: true));
        Assert.False(e.TransformHasNaN);

        var squashed = w.CreatePivot();
        squashed.SetScale(0, 1, 1);
        var under = w.CreatePivot(squashed);
        under.Move(1, 2, 3, flat);
        Assert.True(under.TransformHasNaN);

        var lost = w.CreatePivot();
        lost.SetPosition(float.NaN, 0, 0);
        var f = w.CreatePivot();
        f.Move(1, 2, 3, lost);
        Assert.True(f.TransformHasNaN);
    }

    /// <summary>A mirrored origin (<see cref="Entity.MirrorOf"/>) keeps its reflection in a negative Y scale and a
    /// rotation that is a rotation; scale is ignored, so the offset goes along the mirror image's X and Z axes but against
    /// its Y axis: for an unscaled source, (x, y, z) from the mirrored origin is the point (x, -y, z) of its space.</summary>
    [Fact]
    public void A_mirrored_origin_measures_along_its_stored_rotation()
    {
        var w = new World();
        var source = w.CreatePivot();
        source.SetPosition(1, 2, -4);
        source.SetRotation(30, 20, 10);
        var plane = w.CreatePivot();
        plane.SetPosition(0, -1, 0);
        var origin = w.CreatePivot();
        origin.MirrorOf(source, plane);
        Assert.True(origin.IsMirrored);

        var e = w.CreatePivot();
        e.Move(1, 2, 3, origin);
        Near(Entity.TFormPoint(new Vector3(1, -2, 3), origin, null), e.GetPosition(global: true));
    }

    [Fact]
    public void Arguments()
    {
        var w = new World();
        var e = w.CreatePivot();
        Assert.Throws<ArgumentNullException>(() => e.Move(1, 2, 3, null!));

        var gone = w.CreatePivot();
        gone.Free();
        Assert.Throws<ArgumentException>(() => e.Move(1, 2, 3, gone));

        using var other = new World();
        Assert.Throws<ArgumentException>(() => e.Move(1, 2, 3, other.CreatePivot()));

        var origin = w.CreatePivot();
        e.Free();
        Assert.Throws<ObjectDisposedException>(() => e.Move(1, 2, 3, origin));
    }
}
