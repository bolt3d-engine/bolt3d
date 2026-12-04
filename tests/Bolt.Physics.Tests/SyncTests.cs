using System.Numerics;
using Bolt.Scene;
using static Bolt.Physics.Tests.TestScene;

namespace Bolt.Physics.Tests;

/// <summary>What the program does to an entity with a body between updates (teleports, moved statics, rescale, hide
/// and show, free, copy) and how physics takes it.</summary>
public class SyncTests
{
    const float G = 9.81f;

    static (World World, PhysicsWorld Physics) Scene()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        physics.Gravity = new Vector3(0, -G, 0);
        return (world, physics);
    }

    /// <summary>A static ground 40 x 1 x 40 whose top is at y = 0.</summary>
    static Model Ground(World world, PhysicsWorld physics)
    {
        var ground = Cube(world, new Vector3(40, 1, 40), new Vector3(0, -0.5f, 0));
        physics.SetBody(ground, 0);
        return ground;
    }

    [Fact]
    public void PositionEntity_teleports_and_keeps_velocity()
    {
        var (world, physics) = Scene();
        var ball = Sphere(world, 1, new Vector3(0, 10, 0));
        var body = physics.SetBody(ball, 1);
        Run(world, 0.5f);
        var v = physics.BodyVelocity(body).Y;
        Assert.True(v < -4, $"the ball falls at {v}");

        ball.SetPosition(0, 50, 0, true);
        world.Update();

        Assert.Equal(50f, ball.GetY(true), 0.5f);
        Assert.Equal(v, physics.BodyVelocity(body).Y, 0.3f);
        Assert.Equal(0f, ball.GetX(true), 1e-4f);
        Assert.Equal(0f, ball.GetZ(true), 1e-4f);
    }

    [Fact]
    public void A_teleport_wakes_a_sleeping_body()
    {
        var (world, physics) = Scene();
        Ground(world, physics);
        var cube = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 0.51f, 0));
        var body = physics.SetBody(cube, 1);
        Run(world, 3);
        Assert.True(physics.IsAsleep(body), "the cube did not fall asleep: an untouched body must not look moved");

        cube.SetPosition(3, 5, 0, true);
        world.Update();

        Assert.False(physics.IsAsleep(body));
        Assert.Equal(3f, cube.GetX(true), 1e-3f);
        Run(world, 3);
        Assert.Equal(0.5f, cube.GetY(true), 0.05f);
        Assert.Equal(3f, cube.GetX(true), 0.05f);
    }

    [Fact]
    public void RotateEntity_on_a_resting_body_is_kept()
    {
        var (world, physics) = Scene();
        Ground(world, physics);
        var cube = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 0.51f, 0));
        physics.SetBody(cube, 1);
        Run(world, 2);

        cube.SetRotation(0, 45, 0, true);
        world.Update();

        Assert.Equal(45f, cube.Yaw(true), 0.5f);
        Run(world, 1);
        Assert.Equal(45f, cube.Yaw(true), 0.5f);
        Assert.Equal(0.5f, cube.GetY(true), 0.05f);
    }

    [Fact]
    public void A_static_moved_every_frame_carries_what_stands_on_it()
    {
        var (world, physics) = Scene();
        var platform = Cube(world, new Vector3(6, 1, 6), new Vector3(0, -0.5f, 0));
        physics.SetBody(platform, 0);
        var box = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 0.51f, 0));
        physics.SetBody(box, 1);
        Run(world, 2);
        var start = box.GetX(true);

        for (var i = 0; i < 120; i++)
        {
            platform.SetPosition(platform.GetX(true) + 0.05f, -0.5f, 0, true);
            world.Update();
        }

        Assert.Equal(6f, platform.GetX(true), 1e-3f);
        Assert.True(box.GetX(true) - start >= 5, $"the box moved {box.GetX(true) - start} in x");
        Assert.Equal(0.5f, box.GetY(true), 0.05f);
        Assert.True(MathF.Abs(box.GetX(true) - platform.GetX(true)) < 3, "the box is off the platform");
    }

    [Fact]
    public void A_static_moved_into_a_body_pushes_it()
    {
        var (world, physics) = Scene();
        Ground(world, physics);
        var box = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 0.51f, 0));
        physics.SetBody(box, 1);
        var wall = Cube(world, new Vector3(0.5f, 2, 4), new Vector3(-2, 1.01f, 0));
        physics.SetBody(wall, 0);
        Run(world, 1);

        var deepest = 0f;
        for (var i = 0; i < 120; i++)
        {
            wall.SetPosition(wall.GetX(true) + 0.05f, 1.01f, 0, true);
            world.Update();
            var inside = (wall.GetX(true) + 0.25f) - (box.GetX(true) - 0.5f);
            deepest = MathF.Max(deepest, inside);
        }

        Assert.True(deepest <= 0.02f, $"the wall went {deepest} into the box");
        Assert.True(box.GetX(true) > wall.GetX(true) + 0.7f, $"box at {box.GetX(true)}, wall at {wall.GetX(true)}");
        Assert.True(box.GetX(true) > 3, $"the box was pushed only to {box.GetX(true)}");
    }

    [Fact]
    public void ScaleEntity_resizes_the_body()
    {
        var (world, physics) = Scene();
        Ground(world, physics);
        var cube = Cube(world, new Vector3(2, 2, 2), new Vector3(0, 1.01f, 0));
        var before = physics.SetBody(cube, 3);
        Run(world, 1);

        cube.SetScale(2, 2, 2);
        Run(world, 2);

        Assert.Equal(2f, cube.GetY(true), 0.05f);
        var body = physics.BodyOf(cube)!;
        Assert.Same(before, body);
        Assert.Equal(new Vector3(4, 4, 4), body.Size);
        Assert.Equal(3f, body.Mass);
    }

    [Fact]
    public void A_hidden_body_stops_colliding_and_falling()
    {
        var (world, physics) = Scene();
        var first = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 10, 0));
        physics.SetBody(first, 1);
        Run(world, 0.5f);
        first.Hidden = true;
        var y = first.GetY(true);
        var second = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 12, 0));
        physics.SetBody(second, 1);

        Run(world, 1);
        Assert.Equal(y, first.GetY(true));

        Run(world, 1);
        Assert.Equal(y, first.GetY(true));
        Assert.True(second.GetY(true) < y - 2, $"the second box stopped at {second.GetY(true)}, the hidden one is at {y}");
        Assert.Equal(0f, second.GetX(true), 1e-4f);
        Assert.Equal(2, physics.BodyCount);
    }

    [Fact]
    public void Showing_it_again_brings_it_back()
    {
        var (world, physics) = Scene();
        var parent = world.CreatePivot();
        var cube = world.CreateCube(parent);
        cube.SetScale(0.5f, 0.5f, 0.5f);
        cube.SetPosition(0, 10, 0);
        var body = physics.SetBody(cube, 1);
        Run(world, 0.5f);
        parent.Hidden = true;   // an ancestor hidden hides the body too
        Run(world, 1);
        var y = cube.GetY(true);

        parent.Hidden = false;
        Run(world, 0.5f);

        Assert.False(physics.IsAsleep(body));
        Assert.Equal(0.5f * G * 0.25f, y - cube.GetY(true), 0.15f);   // from rest: the velocity it had is gone
    }

    [Fact]
    public void Freeing_an_entity_under_a_resting_body_lets_it_fall()
    {
        var (world, physics) = Scene();
        Ground(world, physics);
        var lower = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 0.51f, 0));
        var upper = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 1.52f, 0));
        physics.SetBody(lower, 1);
        var top = physics.SetBody(upper, 1);
        Run(world, 3);
        Assert.Equal(1.5f, upper.GetY(true), 0.05f);
        Assert.True(physics.IsAsleep(top), "the stack did not fall asleep");

        lower.Free();
        Run(world, 2);

        Assert.Equal(0.5f, upper.GetY(true), 0.05f);
        Assert.Equal(2, physics.BodyCount);
    }

    /// <summary>A platform moved for 1 s and then left still, with a box asleep on it.</summary>
    static (World World, PhysicsWorld Physics, Model Platform, Model Box) StoppedPlatform()
    {
        var (world, physics) = Scene();
        var platform = Cube(world, new Vector3(6, 1, 6), new Vector3(0, -0.5f, 0));
        physics.SetBody(platform, 0);
        var box = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 0.51f, 0));
        physics.SetBody(box, 1);
        for (var i = 0; i < 60; i++)
        {
            platform.SetPosition(platform.GetX(true) + 0.01f, -0.5f, 0, true);
            world.Update();
        }
        Run(world, 0.5f);
        var x = box.GetX(true);
        Run(world, 2.5f);
        Assert.Equal(x, box.GetX(true), 0.01f);   // a platform that stopped does not keep pushing
        Assert.True(physics.IsAsleep(physics.BodyOf(box)!), "the box on the stopped platform did not fall asleep");
        return (world, physics, platform, box);
    }

    [Fact]
    public void A_platform_that_moves_again_carries_what_fell_asleep_on_it()
    {
        var (world, _, platform, box) = StoppedPlatform();
        var start = box.GetX(true);

        for (var i = 0; i < 120; i++)
        {
            platform.SetPosition(platform.GetX(true) + 0.05f, -0.5f, 0, true);
            world.Update();
        }

        Assert.True(box.GetX(true) - start >= 5, $"the box moved {box.GetX(true) - start} in x");
        Assert.Equal(0.5f, box.GetY(true), 0.05f);
    }

    [Fact]
    public void Freeing_a_moved_platform_under_a_resting_body_lets_it_fall()
    {
        var (world, physics, platform, box) = StoppedPlatform();

        platform.Free();
        Run(world, 1);

        Assert.True(box.GetY(true) < -3, $"the box stayed at {box.GetY(true)}");
        Assert.Equal(1, physics.BodyCount);
    }

    [Fact]
    public void Hiding_a_moved_platform_under_a_resting_body_lets_it_fall()
    {
        var (world, _, platform, box) = StoppedPlatform();

        platform.Hidden = true;
        Run(world, 1);

        Assert.True(box.GetY(true) < -3, $"the box stayed at {box.GetY(true)}");
    }

    [Fact]
    public void Scaled_to_no_size_and_back_a_body_keeps_its_rotation()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        var cube = Cube(world, new Vector3(1, 1, 1), new Vector3(1, 2, 3));
        cube.SetRotation(0, 30, 0);
        physics.SetBody(cube, 1);
        world.Update();

        cube.SetScale(0, 0, 0);
        world.Update();
        Assert.Equal(30f, cube.Yaw(true), 0.01f);
        AssertNear(new Vector3(1, 2, 3), cube.GetPosition(true), 1e-4f);

        cube.SetScale(1, 1, 1);
        world.Update();
        Assert.Equal(30f, cube.Yaw(true), 0.01f);
        AssertNear(new Vector3(1, 2, 3), cube.GetPosition(true), 1e-4f);
        Assert.Equal(new Vector3(2, 2, 2), physics.BodyOf(cube)!.Size);
    }

    [Fact]
    public void A_body_scaled_to_no_size_leaves_the_simulation_until_it_has_one()
    {
        var (world, physics) = Scene();
        Ground(world, physics);
        var box = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 0.51f, 0));
        physics.SetBody(box, 1);
        Run(world, 2);

        box.SetScale(0, 0, 0);
        var dropped = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 3, 0));
        physics.SetBody(dropped, 1);
        Run(world, 1.5f);
        Assert.Equal(0.5f, dropped.GetY(true), 0.05f);   // through the space the box had, onto the ground
        Assert.Equal(0.5f, box.GetY(true), 0.05f);       // the box itself did not move or fall
        dropped.Free();

        box.SetScale(0.5f, 0.5f, 0.5f);
        var third = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 3, 0));
        physics.SetBody(third, 1);
        Run(world, 2);
        Assert.Equal(1.5f, third.GetY(true), 0.05f);
        Assert.Equal(0.5f, box.GetY(true), 0.05f);
    }

    [Fact]
    public void A_static_scaled_to_no_size_lets_what_rests_on_it_fall()
    {
        var (world, physics) = Scene();
        var platform = Cube(world, new Vector3(6, 1, 6), new Vector3(0, -0.5f, 0));
        platform.SetRotation(0, 20, 0);
        physics.SetBody(platform, 0);
        var box = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 0.51f, 0));
        box.SetRotation(0, 20, 0);
        physics.SetBody(box, 1);
        Run(world, 2);

        platform.SetScale(0, 0, 0);
        Run(world, 1);

        Assert.True(box.GetY(true) < -3, $"the box stayed at {box.GetY(true)}");
        Assert.Equal(20f, box.Yaw(true), 0.01f);
        Assert.Equal(0f, box.Pitch(true), 0.01f);
        Assert.Equal(0f, box.Roll(true), 0.01f);
        Assert.Equal(20f, platform.Yaw(true), 0.01f);
    }

    /// <summary>A ground with thirty boxes resting on it side by side, almost touching, for the program bugs that put an
    /// entity nowhere.</summary>
    static (World World, PhysicsWorld Physics, Model Ground, Model[] Boxes) GroundWithBoxes()
    {
        var (world, physics) = Scene();
        var ground = Ground(world, physics);
        var boxes = new Model[30];
        for (var i = 0; i < boxes.Length; i++)
        {
            boxes[i] = Cube(world, new Vector3(1, 1, 1), new Vector3(i % 6 * 1.05f - 1.05f, 0.51f, i / 6 * 1.05f - 1.05f));
            physics.SetBody(boxes[i], 1);
        }
        Run(world, 1);
        return (world, physics, ground, boxes);
    }

    [Fact]
    public void A_dynamic_body_turned_to_not_a_number_does_not_break_the_simulation()
    {
        var (world, _, _, boxes) = GroundWithBoxes();

        boxes[4].SetRotation(float.NaN, 0, 0, true);
        Run(world, 5);

        Assert.Equal(0.5f, boxes[0].GetY(true), 0.05f);
        Assert.Equal(0.5f, boxes[8].GetY(true), 0.05f);
    }

    [Fact]
    public void A_dynamic_body_placed_at_not_a_number_does_not_break_the_simulation()
    {
        var (world, _, _, boxes) = GroundWithBoxes();

        boxes[4].SetPosition(float.NaN, float.NaN, float.NaN, true);
        Run(world, 5);

        Assert.Equal(0.5f, boxes[0].GetY(true), 0.05f);
        Assert.Equal(0.5f, boxes[8].GetY(true), 0.05f);
    }

    [Theory]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NaN)]
    [InlineData(1e30f)]
    [InlineData(1e37f)]
    public void A_static_ground_put_nowhere_and_back_still_holds_what_falls_on_it(float far)
    {
        var (world, physics, ground, _) = GroundWithBoxes();

        ground.SetPosition(far, far, far, true);
        Run(world, 5);
        ground.SetPosition(0, -0.5f, 0, true);
        world.Update();
        var dropped = Cube(world, new Vector3(1, 1, 1), new Vector3(10, 3, 10));
        physics.SetBody(dropped, 1);
        Run(world, 3);

        Assert.Equal(0.5f, dropped.GetY(true), 0.05f);
        Assert.Equal(10f, dropped.GetX(true), 0.05f);
    }

    [Fact]
    public void A_dynamic_body_turned_to_not_a_number_and_back_falls_again()
    {
        var (world, physics) = Scene();
        var cube = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 10, 0));
        physics.SetBody(cube, 1);
        Run(world, 0.5f);

        cube.SetRotation(float.NaN, 0, 0, true);
        Run(world, 5);
        cube.SetRotation(0, 30, 0, true);
        var y = cube.GetY(true);
        Run(world, 0.5f);

        Assert.Equal(0.5f * G * 0.25f, y - cube.GetY(true), 0.15f);   // from rest, as a body shown again
        Assert.Equal(30f, cube.Yaw(true), 0.01f);
    }

    static void AssertNear(Vector3 expected, Vector3 actual, float tolerance) =>
        Assert.True(Vector3.Distance(expected, actual) <= tolerance, $"expected {expected}, got {actual}");

    [Fact]
    public void A_static_that_is_moved_or_removed_leaves_no_owner_entry_behind()
    {
        var (world, physics) = Scene();
        var moved = Ground(world, physics);
        var body = physics.BodyOf(moved)!;
        var removed = Cube(world, new Vector3(1, 1, 1), new Vector3(10, 5, 0));
        var other = physics.SetBody(removed, 0);
        world.Update();
        var (handle, otherHandle) = (body.Static.Value, other.Static.Value);
        Assert.Same(body, physics.State.StaticOwner[handle]);
        Assert.Same(other, physics.State.StaticOwner[otherHandle]);

        moved.SetPosition(1, -0.5f, 0, true);   // now a kinematic body inside
        world.Update();
        Assert.True(body.Kinematic);
        Assert.Null(physics.State.StaticOwner[handle]);
        Assert.Same(body, physics.State.BodyOwner[body.Body.Value]);

        physics.RemoveBody(removed);
        physics.RemoveBody(moved);
        Assert.Null(physics.State.StaticOwner[otherHandle]);
        Assert.Null(physics.State.BodyOwner[body.Body.Value]);
    }

    [Fact]
    public void CopyEntity_does_not_copy_the_body()
    {
        var (world, physics) = Scene();
        var cube = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 10, 0));
        physics.SetBody(cube, 1);
        Run(world, 0.25f);

        var copy = cube.Copy();
        var y = copy.GetY(true);
        Run(world, 1);

        Assert.Null(physics.BodyOf(copy));
        Assert.Equal(1, physics.BodyCount);
        Assert.False(copy.PhysicsDriven);
        Assert.Equal(y, copy.GetY(true));
        Assert.True(cube.GetY(true) < y - 4, "the original stopped falling");
    }

    [Fact]
    public void A_dynamic_body_is_not_a_Blitz_collision_source()
    {
        var (world, physics) = Scene();
        var ground = Ground(world, physics);
        ground.SetCollisionType(2);
        world.Collisions(1, 2, 2, 2);   // sphere to polygon, slide
        var ball = Sphere(world, 1, new Vector3(0, 3, 0));
        ball.SetRadius(0.5f);
        ball.SetCollisionType(1);
        physics.SetBody(ball, 1);
        // the same rule does give a collision to an entity the program moves the same way
        var moved = Sphere(world, 1, new Vector3(10, 3, 0));
        moved.SetRadius(0.5f);
        moved.SetCollisionType(1);

        var blitzRecords = 0;
        var controlRecords = 0;
        for (var i = 0; i < 120; i++)
        {
            moved.SetPosition(10, MathF.Max(-1, 3 - i * 0.05f), 0, true);
            world.Update();
            blitzRecords += ball.Collisions.Count(c => c.Surface is not null);   // polygon records name the surface hit
            controlRecords += moved.Collisions.Count(c => c.Surface is not null);
        }

        Assert.Equal(0, blitzRecords);
        Assert.True(controlRecords > 0, "the rule gave no collision at all");
        Assert.Equal(0.5f, ball.GetY(true), 0.05f);   // physics stopped it
    }
}
