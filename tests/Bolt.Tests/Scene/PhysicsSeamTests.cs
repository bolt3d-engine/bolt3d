using System.Numerics;
using Bolt.Scene;

namespace Bolt.Tests.Scene;

/// <summary>
/// The hooks the physics add-on relies on: <see cref="World.Updated"/>, <see cref="CollisionInfo.Force"/>,
/// <c>Entity.PhysicsDriven</c> and <c>Model.MadeAsSphere</c>.
/// </summary>
public class PhysicsSeamTests
{
    [Fact]
    public void Updated_is_raised_once_after_the_entities_with_the_elapsed_time()
    {
        var world = new World();
        var pivot = world.CreatePivot();
        var seen = new List<float>();
        world.Updated += e =>
        {
            seen.Add(e);
            pivot.SetPosition(1, 2, 3);
        };

        world.Update(0.5f);

        Assert.Equal([0.5f], seen);
        Assert.Equal(new Vector3(1, 2, 3), pivot.GetPosition(true));
    }

    [Fact]
    public void Update_called_from_Updated_still_throws()
    {
        var world = new World();
        world.Updated += _ => world.Update();

        Assert.Throws<InvalidOperationException>(() => world.Update());
    }

    [Fact]
    public void A_physics_driven_entity_is_not_a_collision_source_but_is_a_destination()
    {
        var world = new World();
        var a = world.CreatePivot();
        var b = world.CreatePivot();
        a.SetCollisionType(1);
        b.SetCollisionType(2);
        a.SetRadius(1);
        b.SetRadius(1);
        world.Collisions(1, 2, 1, 2);
        world.Collisions(2, 1, 1, 2);
        a.SetPosition(0, 0, 0);
        b.SetPosition(3, 0, 0);
        a.Reset();
        b.Reset();
        world.Update();

        a.PhysicsDriven = true;
        a.SetPosition(2, 0, 0);      // 2 towards b, 3 away: a would hit b as a source
        world.Update();
        Assert.Empty(a.Collisions);

        b.SetPosition(5, 0, 0);      // b is put clear of a, then, a normal source, moves back into it
        b.Reset();
        world.Update();
        b.SetPosition(3.5f, 0, 0);
        world.Update();
        Assert.Single(b.Collisions);
        Assert.Same(a, b.Collisions[0].Entity);
    }

    [Fact]
    public void The_same_move_collides_when_the_entity_is_not_physics_driven()
    {
        var world = new World();
        var a = world.CreatePivot();
        var b = world.CreatePivot();
        a.SetCollisionType(1);
        b.SetCollisionType(2);
        world.Collisions(1, 2, 1, 2);
        a.SetPosition(0, 0, 0);
        b.SetPosition(3, 0, 0);
        a.Reset();
        b.Reset();
        world.Update();

        a.SetPosition(2, 0, 0);
        world.Update();

        Assert.NotEmpty(a.Collisions);
    }

    [Fact]
    public void PhysicsDriven_is_not_copied()
    {
        var world = new World();
        var a = world.CreateCube();
        a.PhysicsDriven = true;

        var copy = a.Copy();

        Assert.False(copy.PhysicsDriven);
        Assert.True(a.PhysicsDriven);
    }

    [Fact]
    public void CollisionInfo_force_is_0_unless_given()
    {
        var world = new World();
        var pivot = world.CreatePivot();

        Assert.Equal(0f, new CollisionInfo(default, default, 0, pivot, null, 0).Force);
        Assert.Equal(2.5f, new CollisionInfo(default, default, 0, pivot, null, 0, 2.5f).Force);
    }

    [Fact]
    public void Only_CreateSphere_models_are_marked_and_a_copy_keeps_the_mark()
    {
        var world = new World();
        var sphere = world.CreateSphere();

        Assert.True(sphere.MadeAsSphere);
        Assert.False(world.CreateCube().MadeAsSphere);
        Assert.False(world.CreateCylinder().MadeAsSphere);
        Assert.False(world.CreateModel().MadeAsSphere);
        Assert.True(sphere.Copy().MadeAsSphere);
    }
}
