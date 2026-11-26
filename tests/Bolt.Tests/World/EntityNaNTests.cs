using Bolt.World;

namespace Bolt.Tests.World;

/// <summary><see cref="Entity.TransformHasNaN"/>: whether the stored local position, scale or rotation holds NaN, checked on
/// the stored fields (no conversion to angles); and the segment limits the primitives clamp to.</summary>
public class EntityNaNTests
{
    [Fact]
    public void A_finite_transform_has_no_NaN()
    {
        var w = new Bolt.World.World();
        var p = w.CreatePivot();
        p.SetPosition(1, 2, 3);
        p.SetScale(0, 2, -1);
        p.Turn(90, 45, 10);
        Assert.False(p.TransformHasNaN);
    }

    [Fact]
    public void A_global_setter_under_a_parent_scaled_to_0_gives_NaN()
    {
        var w = new Bolt.World.World();
        var parent = w.CreatePivot();
        parent.SetScale(0, 1, 1);
        var position = w.CreatePivot(parent);
        position.SetPosition(1, 2, 3, global: true);
        Assert.True(position.TransformHasNaN);
        var rotation = w.CreatePivot(parent);
        rotation.SetRotation(10, 20, 30, global: true);
        Assert.Equal(float.IsNaN(rotation.Pitch()) || float.IsNaN(rotation.Yaw()) || float.IsNaN(rotation.Roll()) ||
                     HasNaN(rotation.GetPosition()) || HasNaN(rotation.GetScale()), rotation.TransformHasNaN);
    }

    [Fact]
    public void NaN_in_any_part_counts()
    {
        var w = new Bolt.World.World();
        var a = w.CreatePivot();
        a.SetScale(float.NaN, 1, 1);
        Assert.True(a.TransformHasNaN);
        var b = w.CreatePivot();
        b.SetPosition(0, float.NaN, 0);
        Assert.True(b.TransformHasNaN);
        var c = w.CreatePivot();
        c.SetRotation(0, 0, float.NaN);
        Assert.True(c.TransformHasNaN);
    }

    [Fact]
    public void TransformHasNaN_on_a_freed_entity_throws()
    {
        var w = new Bolt.World.World();
        var p = w.CreatePivot();
        p.Free();
        Assert.Throws<ObjectDisposedException>(() => p.TransformHasNaN);
    }

    [Fact]
    public void The_primitives_clamp_to_the_published_segment_limits()
    {
        Assert.Equal(2, Bolt.World.World.MinSphereSegments);
        Assert.Equal(3, Bolt.World.World.MinCylinderSegments);
        Assert.Equal(3, Bolt.World.World.MinConeSegments);
        var w = new Bolt.World.World();
        Assert.Equal(w.CreateSphere(Bolt.World.World.MinSphereSegments).Surfaces[0].VertexCount,
            w.CreateSphere(Bolt.World.World.MinSphereSegments - 1).Surfaces[0].VertexCount);
        Assert.Equal(w.CreateCylinder(Bolt.World.World.MinCylinderSegments).Surfaces[0].VertexCount,
            w.CreateCylinder(Bolt.World.World.MinCylinderSegments - 1).Surfaces[0].VertexCount);
        Assert.Equal(w.CreateCone(Bolt.World.World.MinConeSegments).Surfaces[0].VertexCount,
            w.CreateCone(Bolt.World.World.MinConeSegments - 1).Surfaces[0].VertexCount);
    }

    static bool HasNaN(System.Numerics.Vector3 v) => float.IsNaN(v.X) || float.IsNaN(v.Y) || float.IsNaN(v.Z);
}
