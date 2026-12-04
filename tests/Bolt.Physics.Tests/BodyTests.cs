using System.Numerics;
using Bolt.Scene;
using static Bolt.Physics.Tests.TestScene;

namespace Bolt.Physics.Tests;

public class BodyTests
{
    static void AssertNear(Vector3 expected, Vector3 actual, float tolerance)
    {
        Assert.True(Vector3.Distance(expected, actual) <= tolerance, $"expected {expected}, got {actual}");
    }

    [Fact]
    public void Auto_shape_is_a_box_for_a_cube_and_a_sphere_for_a_sphere()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        var cube = world.CreateCube();
        cube.SetScale(2, 0.5f, 3);
        var sphere = world.CreateSphere();
        sphere.SetScale(3, 3, 3);

        var box = physics.SetBody(cube, 1);
        var ball = physics.SetBody(sphere, 1);

        Assert.Equal(BodyShape.Box, box.Shape);
        AssertNear(new Vector3(4, 1, 6), box.Size, 1e-5f);
        Assert.Equal(BodyShape.Sphere, ball.Shape);
        AssertNear(new Vector3(6, 6, 6), ball.Size, 1e-5f);
        Assert.Same(cube, box.Entity);
        Assert.Equal(1f, box.Mass);
        Assert.False(box.IsStatic);
    }

    [Fact]
    public void A_pivot_uses_EntityRadius_and_EntityBox()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        var pivot = world.CreatePivot();
        pivot.SetRadius(2, 5);

        var sphere = physics.SetBody(pivot, 1, BodyShape.Sphere);
        Assert.Equal(BodyShape.Sphere, sphere.Shape);
        AssertNear(new Vector3(4, 4, 4), sphere.Size, 1e-5f);

        var capsule = physics.SetBody(pivot, 1, BodyShape.Capsule);
        Assert.Equal(BodyShape.Capsule, capsule.Shape);
        AssertNear(new Vector3(4, 10, 4), capsule.Size, 1e-5f);

        pivot.SetBox(-1, -2, -3, 2, 4, 6);
        var box = physics.SetBody(pivot, 1, BodyShape.Box);
        Assert.Equal(BodyShape.Box, box.Shape);
        AssertNear(new Vector3(2, 4, 6), box.Size, 1e-5f);
        Assert.Equal(BodyShape.Box, physics.SetBody(pivot, 1).Shape);
    }

    [Fact]
    public void A_capsule_no_taller_than_wide_is_a_sphere()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        var flat = Cube(world, new Vector3(4, 2, 3), Vector3.Zero);
        var tall = Cube(world, new Vector3(2, 6, 1), new Vector3(10, 0, 0));

        var squat = physics.SetBody(flat, 1, BodyShape.Capsule);
        var capsule = physics.SetBody(tall, 1, BodyShape.Capsule);

        Assert.Equal(BodyShape.Sphere, squat.Shape);
        AssertNear(new Vector3(4, 4, 4), squat.Size, 1e-5f);
        Assert.Equal(BodyShape.Capsule, capsule.Shape);
        AssertNear(new Vector3(2, 6, 2), capsule.Size, 1e-5f);
    }

    [Fact]
    public void A_mesh_with_no_size_is_refused()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        var cube = world.CreateCube();
        cube.SetScale(0, 1, 1);

        var e = Assert.Throws<InvalidOperationException>(() => physics.SetBody(cube, 1));

        Assert.Equal("the entity has no size", e.Message);
        Assert.Equal(0, physics.BodyCount);
    }

    [Theory]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Mass_must_be_0_or_more(float mass)
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);

        Assert.Throws<ArgumentOutOfRangeException>(() => physics.SetBody(world.CreateCube(), mass));
        Assert.Equal(0, physics.BodyCount);
    }

    [Fact]
    public void Polygons_and_hull_are_not_supported_yet()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        var cube = world.CreateCube();

        Assert.Throws<NotSupportedException>(() => physics.SetBody(cube, 1, BodyShape.Polygons));
        Assert.Throws<NotSupportedException>(() => physics.SetBody(cube, 1, BodyShape.Hull));
        Assert.Equal(0, physics.BodyCount);
    }

    [Fact]
    public void Without_gravity_a_body_stays_where_it_is()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        var cube = Cube(world, new Vector3(1, 2, 3), new Vector3(1, 2, 3));
        cube.SetRotation(30, 40, 50);
        var rotation = cube.WorldMatrix;
        physics.SetBody(cube, 1);

        Run(world, 2);

        AssertNear(new Vector3(1, 2, 3), cube.GetPosition(true), 1e-4f);
        var now = cube.WorldMatrix;
        AssertNear(new Vector3(rotation.M11, rotation.M12, rotation.M13), new Vector3(now.M11, now.M12, now.M13), 1e-4f);
        AssertNear(new Vector3(rotation.M21, rotation.M22, rotation.M23), new Vector3(now.M21, now.M22, now.M23), 1e-4f);
        AssertNear(new Vector3(rotation.M31, rotation.M32, rotation.M33), new Vector3(now.M31, now.M32, now.M33), 1e-4f);
        Assert.True(cube.PhysicsDriven);
    }

    [Fact]
    public void With_gravity_a_body_falls_as_physics_says()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        physics.Gravity = new Vector3(0, -9.81f, 0);
        var ball = Sphere(world, 1, new Vector3(0, 10, 0));
        physics.SetBody(ball, 1);

        Run(world, 1);

        Assert.Equal(4.9f, 10 - ball.GetY(true), 0.15f);
        Assert.Equal(0f, ball.GetX(true), 1e-4f);
        Assert.Equal(0f, ball.GetZ(true), 1e-4f);
    }

    [Fact]
    public void A_static_body_does_not_move()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        physics.Gravity = new Vector3(0, -9.81f, 0);
        var ground = Cube(world, new Vector3(4, 1, 4), new Vector3(1, 2, 3));
        var body = physics.SetBody(ground, 0);

        Run(world, 1);

        Assert.True(body.IsStatic);
        Assert.Equal(new Vector3(1, 2, 3), ground.GetPosition(true));
        Assert.False(ground.PhysicsDriven);
    }

    [Fact]
    public void SetBody_again_replaces_the_body()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        var cube = world.CreateCube();

        var first = physics.SetBody(cube, 1);
        var second = physics.SetBody(cube, 5);

        Assert.Equal(1, physics.BodyCount);
        Assert.Equal(5f, second.Mass);
        Assert.Same(second, physics.BodyOf(cube));
        Assert.NotSame(first, second);

        physics.SetBody(cube, 0);
        Assert.Equal(1, physics.BodyCount);
        Assert.True(physics.BodyOf(cube)!.IsStatic);
        Assert.False(cube.PhysicsDriven);
    }

    [Fact]
    public void A_replacement_keeps_friction_and_bounce_and_a_dynamic_body_keeps_its_motion()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        var cube = world.CreateCube();
        var first = physics.SetBody(cube, 1);
        (first.Friction, first.Bounce) = (0.9f, 0.6f);
        first.Velocity = new Vector3(1, 2, 3);
        first.Spin = new Vector3(10, 20, 30);

        var heavier = physics.SetBody(cube, 5);
        Assert.Equal((0.9f, 0.6f), (heavier.Friction, heavier.Bounce));
        AssertNear(new Vector3(1, 2, 3), heavier.Velocity, 1e-4f);
        AssertNear(new Vector3(10, 20, 30), heavier.Spin, 1e-3f);

        var still = physics.SetBody(cube, 0);
        Assert.Equal((0.9f, 0.6f), (still.Friction, still.Bounce));

        var moving = physics.SetBody(cube, 2);   // from a static body: the surface, but no motion to keep
        Assert.Equal((0.9f, 0.6f), (moving.Friction, moving.Bounce));
        Assert.Equal(Vector3.Zero, moving.Velocity);
        Assert.Equal(Vector3.Zero, moving.Spin);
    }

    [Fact]
    public void RemoveBody_leaves_the_entity_and_clears_PhysicsDriven()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        physics.Gravity = new Vector3(0, -9.81f, 0);
        var cube = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 10, 0));
        physics.SetBody(cube, 1);
        Run(world, 0.5f);
        Assert.True(cube.PhysicsDriven);

        Assert.True(physics.RemoveBody(cube));

        Assert.False(cube.IsFreed);
        Assert.False(cube.PhysicsDriven);
        Assert.Null(physics.BodyOf(cube));
        Assert.Equal(0, physics.BodyCount);
        var y = cube.GetY(true);
        Run(world, 0.5f);
        Assert.Equal(y, cube.GetY(true));
        Assert.False(physics.RemoveBody(cube));
    }

    [Fact]
    public void Freeing_an_entity_removes_its_body()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        var cube = world.CreateCube();
        var child = world.CreateCube(cube);
        child.SetPosition(5, 0, 0);
        physics.SetBody(cube, 0);
        physics.SetBody(child, 0);

        cube.Free();

        Assert.Equal(0, physics.BodyCount);
    }

    [Fact]
    public void A_child_of_a_dynamic_body_cannot_have_a_body()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        var parent = world.CreateCube();
        var middle = world.CreatePivot(parent);
        var child = world.CreateCube(middle);
        physics.SetBody(parent, 1);

        var e = Assert.Throws<InvalidOperationException>(() => physics.SetBody(child, 1));

        Assert.Equal("a parent of this entity already has a body", e.Message);
        Assert.Equal(1, physics.BodyCount);
    }

    /// <summary>Falls for 1 s, checking after every update that each entity is where its own body is.</summary>
    static void AssertEachFollowsItsBody(World world, PhysicsWorld physics, Model parent, Model child)
    {
        var (parentStart, childStart) = (parent.GetY(true), child.GetY(true));
        for (var i = 0; i < 60; i++)
        {
            world.Update();
            AssertNear(physics.BodyPosition(physics.BodyOf(parent)!), parent.GetPosition(true), 1e-3f);
            AssertNear(physics.BodyPosition(physics.BodyOf(child)!), child.GetPosition(true), 1e-3f);
        }
        var parentDrop = parentStart - parent.GetY(true);
        Assert.Equal(4.9f, parentDrop, 0.15f);
        Assert.Equal(parentDrop, childStart - child.GetY(true), 0.01f);
    }

    [Fact]
    public void A_child_given_a_body_before_its_parent_stays_on_its_body()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        physics.Gravity = new Vector3(0, -9.81f, 0);
        var parent = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 10, 0));
        var child = world.CreateCube(parent);
        child.SetScale(0.5f, 0.5f, 0.5f);
        child.SetPosition(3, 0, 0);
        physics.SetBody(child, 1);
        physics.SetBody(parent, 1);

        AssertEachFollowsItsBody(world, physics, parent, child);
    }

    [Fact]
    public void A_body_parented_under_another_body_stays_on_its_body()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        physics.Gravity = new Vector3(0, -9.81f, 0);
        var child = Cube(world, new Vector3(1, 1, 1), new Vector3(3, 10, 0));
        var parent = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 10, 0));
        physics.SetBody(child, 1);
        physics.SetBody(parent, 1);
        child.SetParent(parent, keepGlobal: true);

        AssertEachFollowsItsBody(world, physics, parent, child);
    }

    /// <summary>No gravity: a dynamic cube of side 2 and mass 5 moving at (1, 0, 0), with a child cube of side 1 at 0.9
    /// from its centre (inside it) that has a static body. A body is refused under a parent that already has a dynamic
    /// one, so the scene is made in one of the two ways that reach it: the child's body made before the parent's, or
    /// both bodies made first and the child parented afterwards.</summary>
    static (World World, PhysicsWorld Physics, Model Parent, Model Child) MovingParentWithStaticChild(bool reparented)
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        var parent = world.CreateCube();
        var child = world.CreateCube(reparented ? null : parent);
        child.SetScale(0.5f, 0.5f, 0.5f);
        child.SetPosition(0.9f, 0, 0);
        physics.SetBody(child, 0);
        var body = physics.SetBody(parent, 5);
        if (reparented) child.SetParent(parent, keepGlobal: true);
        body.Velocity = new Vector3(1, 0, 0);
        return (world, physics, parent, child);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_static_body_child_moves_with_its_dynamic_parent_and_does_not_push_it(bool reparented)
    {
        var (world, physics, parent, child) = MovingParentWithStaticChild(reparented);

        Run(world, 2);

        var velocity = physics.BodyOf(parent)!.Velocity;
        Assert.InRange(velocity.X, 0.94f, 1.0001f);   // 3% damping a second (0.97² = 0.9409), nothing more
        Assert.Equal(0f, velocity.Y, 1e-3f);
        Assert.Equal(0f, velocity.Z, 1e-3f);
        Assert.InRange(parent.GetX(true), 1.9f, 2.0001f);
        Assert.Equal(0.9f, Vector3.Distance(parent.GetPosition(true), child.GetPosition(true)), 0.01f);
    }

    [Fact]
    public void A_static_body_child_of_a_dynamic_body_still_stops_an_unrelated_body()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        var parent = world.CreateCube();
        var child = world.CreateCube(parent);
        child.SetScale(0.5f, 0.5f, 0.5f);
        child.SetPosition(0, 3, 0);
        physics.SetBody(child, 0);
        physics.SetBody(parent, 5).Velocity = new Vector3(0.1f, 0, 0);
        var ball = Sphere(world, 1, new Vector3(0, 3, 5));
        physics.SetBody(ball, 1).Velocity = new Vector3(0, 0, -5);

        Run(world, 2);

        Assert.True(ball.GetZ(true) > child.GetZ(true) + 0.95f, $"the ball went through the child to z = {ball.GetZ(true)}");
    }

    [Fact]
    public void A_dynamic_child_rests_on_its_static_parent()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        physics.Gravity = new Vector3(0, -9.81f, 0);
        var ground = Cube(world, new Vector3(40, 1, 40), new Vector3(0, -0.5f, 0));
        physics.SetBody(ground, 0);
        var crate = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 0.51f, 0));
        crate.SetParent(ground, keepGlobal: true);
        physics.SetBody(crate, 1);

        Run(world, 2);

        Assert.Equal(0.5f, crate.GetY(true), 0.05f);
    }

    [Fact]
    public void A_dynamic_child_is_carried_by_its_moving_static_parent()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        physics.Gravity = new Vector3(0, -9.81f, 0);
        var platform = Cube(world, new Vector3(6, 1, 6), new Vector3(0, -0.5f, 0));
        physics.SetBody(platform, 0);
        var crate = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 0.51f, 0));
        crate.SetParent(platform, keepGlobal: true);
        physics.SetBody(crate, 1);
        Run(world, 0.5f);

        for (var i = 0; i < 90; i++)
        {
            platform.SetPosition(platform.GetX(true) + 0.02f, -0.5f, 0, true);
            world.Update();
        }

        // carried: it stays on top and goes at least as far as the platform (being its child it is also moved with it
        // as a teleport, so it goes further; that is not what this test is about)
        Assert.Equal(0.5f, crate.GetY(true), 0.05f);
        Assert.True(crate.GetX(true) >= platform.GetX(true) - 0.1f, $"crate at {crate.GetX(true)}, platform at {platform.GetX(true)}");
    }

    [Fact]
    public void A_static_child_cannot_get_a_body_after_its_dynamic_parent()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        var parent = world.CreateCube();
        var child = world.CreateCube(parent);
        child.SetPosition(5, 0, 0);
        physics.SetBody(parent, 1);

        var e = Assert.Throws<InvalidOperationException>(() => physics.SetBody(child, 0));

        Assert.Equal("a parent of this entity already has a body", e.Message);
        Assert.Equal(1, physics.BodyCount);
    }

    [Fact]
    public void An_off_centre_mesh_rests_where_it_is_drawn()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        physics.Gravity = new Vector3(0, -9.81f, 0);
        // ground only under where the cube is drawn (x 4 to 6): a body centred on the entity's origin would miss it
        physics.SetBody(Cube(world, new Vector3(6, 1, 6), new Vector3(5, -0.5f, 0)), 0);
        var cube = world.CreateCube();
        MeshOps.Position(cube, 5, 0, 0);
        cube.SetPosition(0, 3, 0);
        physics.SetBody(cube, 1);

        Run(world, 3);

        Assert.Equal(0f, cube.GetX(true), 0.01f);
        Assert.Equal(1f, cube.GetY(true), 0.05f);
        Assert.Equal(0f, cube.GetZ(true), 0.01f);
    }

    [Theory]
    [InlineData(1000f, 10)]
    [InlineData(0f, 0)]
    [InlineData(-1f, 0)]
    [InlineData(float.NaN, 0)]
    [InlineData(1f, 1)]
    [InlineData(2f, 2)]
    [InlineData(0.5f, 1)]
    public void Steps_per_update(float elapsed, int steps)
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        physics.SetBody(world.CreateCube(), 1);

        world.Update(elapsed);

        Assert.Equal(steps, physics.StepsTaken);
    }
}
