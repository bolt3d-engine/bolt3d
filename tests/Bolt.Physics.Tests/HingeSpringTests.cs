using System.Numerics;
using Bolt.Scene;
using static Bolt.Physics.Tests.TestScene;

namespace Bolt.Physics.Tests;

/// <summary>Hinge joints, their limits in degrees, and spring joints.</summary>
public class HingeSpringTests(Xunit.Abstractions.ITestOutputHelper output)
{
    static (World World, PhysicsWorld Physics) Scene(float gravity = 0)
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        physics.Gravity = new Vector3(0, -gravity, 0);
        return (world, physics);
    }

    /// <summary>A door: a cube scaled (1, 2, 0.1) (2 x 4 x 0.2) at (0, 0, 0), turned <paramref name="yaw"/> first, mass
    /// 1, hinged to the world at its left edge (cube point (-1, 0, 0)) on the axis (0, 1, 0).</summary>
    static (Model Door, Joint Hinge) Door(World world, PhysicsWorld physics, float yaw = 0)
    {
        var door = Cube(world, new Vector3(2, 4, 0.2f), Vector3.Zero);
        door.SetRotation(0, yaw, 0);
        physics.SetBody(door, 1);
        return (door, physics.CreateHingeJoint(door, null, Edge(door, -1), Vector3.UnitY));
    }

    /// <summary>The door's left (-1) or right (1) edge in the world now.</summary>
    static Vector3 Edge(Entity door, float side) => Vector3.Transform(new Vector3(side, 0, 0), door.WorldMatrix);

    /// <summary>Pushes the door with 2 at its free edge, square to it, the way that turns it right-handed about +Y
    /// (a positive <see cref="Joint.Angle"/>).</summary>
    static void PushOpen(PhysicsWorld physics, Entity door)
    {
        var (hinge, free) = (Edge(door, -1), Edge(door, 1));
        var way = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, free - hinge));
        physics.BodyOf(door)!.Push(2 * way, free);
    }

    /// <summary>Sets the world angular velocity of <paramref name="body"/> to <paramref name="axis"/> times
    /// <paramref name="degrees"/> per second.</summary>
    static void Turn(EntityBody body, Vector3 axis, float degrees) =>
        body.Spin = EntityBody.FromAngular(Vector3.Normalize(axis) * degrees * MathF.PI / 180);

    /// <summary>A box 1 x 2 x 3 at (0, 0, 0) turned (pitch -40, yaw 63, roll 17), mass 1, hinged to the world through
    /// its centre on <paramref name="axis"/>.</summary>
    static (Model Box, Joint Hinge) TurnedBox(World world, PhysicsWorld physics, Vector3 axis)
    {
        var box = Cube(world, new Vector3(1, 2, 3), Vector3.Zero);
        box.SetRotation(-40, 63, 17);
        physics.SetBody(box, 1);
        return (box, physics.CreateHingeJoint(box, null, Vector3.Zero, axis));
    }

    [Fact]
    public void A_hinged_door_turns_only_about_its_axis()
    {
        var (world, physics) = Scene();
        var (door, hinge) = Door(world, physics);
        var point = Edge(door, -1);
        Assert.Equal(JointKind.Hinge, hinge.Kind);
        Assert.True(hinge.Connected);
        Assert.Null(hinge.Limits);

        physics.BodyOf(door)!.Push(new Vector3(0, 0, 2), Edge(door, 1));
        var (gap, pitch, roll) = (0f, 0f, 0f);
        for (var i = 0; i < 60; i++)
        {
            world.Update();
            gap = MathF.Max(gap, (Edge(door, -1) - point).Length());
            pitch = MathF.Max(pitch, MathF.Abs(door.Pitch(true)));
            roll = MathF.Max(roll, MathF.Abs(door.Roll(true)));
        }

        output.WriteLine($"gap {gap}, pitch {pitch}, roll {roll}, yaw {door.Yaw(true)}, angle {hinge.Angle}");
        Assert.True(gap <= 0.01f, $"the hinge point moved {gap}");
        Assert.True(MathF.Abs(door.Yaw(true)) > 30, $"the door turned only to yaw {door.Yaw(true)}");
        Assert.True(pitch <= 0.5f, $"the door pitched {pitch} degrees");
        Assert.True(roll <= 0.5f, $"the door rolled {roll} degrees");
    }

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(1, 1, 0)]
    [InlineData(0, 0, -1)]
    [InlineData(0.3f, -0.5f, 0.8f)]
    public void The_angle_is_right_handed_about_the_axis_as_given(float ax, float ay, float az)
    {
        var axis = new Vector3(ax, ay, az);
        foreach (var sign in new[] { 1, -1 })
        {
            var (world, physics) = Scene();
            var (box, hinge) = TurnedBox(world, physics, axis);
            Assert.Equal(0, hinge.Angle, 0.01f);
            Turn(physics.BodyOf(box)!, sign * axis, 1440);

            world.Update();

            output.WriteLine($"axis {axis} x {sign}: angle {hinge.Angle}");
            Assert.Equal(sign * 24, hinge.Angle, 0.5f);
        }
    }

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(1, 1, 0)]
    [InlineData(0, 0, -1)]
    [InlineData(0.3f, -0.5f, 0.8f)]
    public void JointLimits_hold_within_2_degrees_at_1440_degrees_per_second(float ax, float ay, float az)
    {
        var axis = new Vector3(ax, ay, az);
        foreach (var sign in new[] { 1, -1 })
        {
            var (world, physics) = Scene();
            var (box, hinge) = TurnedBox(world, physics, axis);
            hinge.SetLimits(-30, 45);
            Assert.Equal((-30f, 45f), hinge.Limits!.Value);
            Turn(physics.BodyOf(box)!, sign * axis, 1440);

            var (low, high) = (0f, 0f);
            for (var i = 0; i < 180; i++)
            {
                world.Update();
                (low, high) = (MathF.Min(low, hinge.Angle), MathF.Max(high, hinge.Angle));
            }

            output.WriteLine($"axis {axis} x {sign}: angle {low:0.000} .. {high:0.000}");
            Assert.True(low >= -32 && high <= 47, $"the angle went from {low} to {high}");
            Assert.True(sign > 0 ? high > 44 : low < -29, $"the box never reached the limit ({low} to {high})");
        }
    }

    [Fact]
    public void Limits_count_from_where_the_joint_was_made()
    {
        var (world, physics) = Scene();
        var (door, hinge) = Door(world, physics, yaw: 60);
        hinge.SetLimits(0, 10);
        PushOpen(physics, door);

        var high = 0f;
        for (var i = 0; i < 120; i++)
        {
            world.Update();
            high = MathF.Max(high, hinge.Angle);
        }

        output.WriteLine($"highest angle {high}");
        Assert.True(high <= 12, $"the door opened to {high} degrees");
        Assert.True(high > 8, $"the door opened only to {high} degrees");
    }

    [Fact]
    public void JointLimits_again_replaces_them()
    {
        var (world, physics) = Scene();
        var (door, hinge) = Door(world, physics);
        hinge.SetLimits(0, 10);
        Run(world, 0.1f);

        hinge.SetLimits(-90, 90);
        PushOpen(physics, door);

        Assert.Equal((-90f, 90f), hinge.Limits!.Value);
        var high = 0f;
        for (var i = 0; i < 120; i++)
        {
            world.Update();
            high = MathF.Max(high, hinge.Angle);
        }
        Assert.True(high > 30, $"the door opened only to {high} degrees");
        Assert.True(high <= 92, $"the door opened to {high} degrees");
    }

    [Fact]
    public void Limits_set_while_the_door_is_hidden_apply_when_it_returns()
    {
        var (world, physics) = Scene();
        var (door, hinge) = Door(world, physics);
        door.Hidden = true;
        world.Update();
        Assert.False(hinge.Connected);

        hinge.SetLimits(0, 10);
        Assert.Equal((0f, 10f), hinge.Limits!.Value);
        door.Hidden = false;
        world.Update();
        Assert.True(hinge.Connected);
        PushOpen(physics, door);

        var high = 0f;
        for (var i = 0; i < 120; i++)
        {
            world.Update();
            high = MathF.Max(high, hinge.Angle);
        }
        Assert.True(high <= 12, $"the door opened to {high} degrees");
        Assert.True(high > 8, $"the door opened only to {high} degrees");
    }

    [Fact]
    public void SetLimits_is_checked()
    {
        var (world, physics) = Scene();
        var (_, hinge) = Door(world, physics);
        var weight = Cube(world, Vector3.One, new Vector3(5, 0, 0));
        physics.SetBody(weight, 1);
        var ball = physics.CreateBallJoint(weight, null, new Vector3(5, 1, 0));

        Assert.Equal("only a hinge joint has limits",
            Assert.Throws<InvalidOperationException>(() => ball.SetLimits(0, 10)).Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => hinge.SetLimits(10, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => hinge.SetLimits(-181, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => hinge.SetLimits(0, 181));
        Assert.Throws<ArgumentOutOfRangeException>(() => hinge.SetLimits(float.NaN, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => hinge.SetLimits(0, float.PositiveInfinity));
        Assert.Null(hinge.Limits);
        Assert.Null(ball.Limits);
        hinge.SetLimits(-180, 180);   // the ends are allowed
        Assert.Equal((-180f, 180f), hinge.Limits!.Value);

        physics.FreeJoint(hinge);
        Assert.Equal("the joint was removed with one of its bodies",
            Assert.Throws<InvalidOperationException>(() => hinge.SetLimits(0, 10)).Message);
        Assert.Equal("only a hinge joint has limits",
            Assert.Throws<InvalidOperationException>(() => { physics.FreeJoint(ball); ball.SetLimits(0, 10); }).Message);
        Assert.Equal(0, physics.JointCount);
    }

    /// <summary>Two cubes of <paramref name="mass"/>, centres 3 apart on X, joined by a spring of length 2 with
    /// <paramref name="frequency"/> and <paramref name="damping"/>; the distance of their centres after each update for
    /// <paramref name="seconds"/>.</summary>
    static float[] Swing(float mass, float frequency, float damping, float seconds)
    {
        var (world, physics) = Scene();
        var a = Cube(world, Vector3.One, Vector3.Zero);
        var b = Cube(world, Vector3.One, new Vector3(3, 0, 0));
        physics.SetBody(a, mass);
        physics.SetBody(b, mass);
        var spring = physics.CreateSpringJoint(a, b, 2, frequency, damping);
        Assert.Equal(JointKind.Spring, spring.Kind);
        Assert.True(spring.Connected);
        var distances = new float[(int)MathF.Round(seconds * 60)];
        for (var i = 0; i < distances.Length; i++)
        {
            world.Update();
            distances[i] = (b.GetPosition(true) - a.GetPosition(true)).Length();
        }
        return distances;
    }

    [Theory]
    [InlineData(1f, 1f, 1.0f)]
    [InlineData(10f, 1f, 1.0f)]
    [InlineData(1f, 2f, 0.5f)]
    public void A_spring_swings_at_its_frequency_whatever_the_mass(float mass, float frequency, float period)
    {
        var distances = Swing(mass, frequency, 0, 3);

        // the times (in updates, from the first, interpolated) at which the distance crosses 2
        var crossings = new List<float>();
        for (var i = 1; i < distances.Length; i++)
        {
            var (before, after) = (distances[i - 1] - 2, distances[i] - 2);
            if (before == 0 || MathF.Sign(before) == MathF.Sign(after)) continue;
            crossings.Add(i - 1 + before / (before - after));
        }

        Assert.True(crossings.Count >= 3, $"only {crossings.Count} crossings of the spring's length");
        var measured = (crossings[2] - crossings[0]) / 60;
        output.WriteLine($"period {measured}");
        Assert.Equal(period, measured, period * 0.03f);
    }

    [Fact]
    public void A_critically_damped_spring_does_not_overshoot()
    {
        var distances = Swing(1, 1, 1, 3);

        output.WriteLine($"least {distances.Min()}, last {distances[^1]}");
        Assert.True(distances.Min() >= 1.99f, $"the distance fell to {distances.Min()}");
        Assert.Equal(2, distances[^1], 0.02f);
    }

    [Fact]
    public void A_spring_to_the_world_pulls_towards_the_origin()
    {
        var (world, physics) = Scene();
        var body = Cube(world, Vector3.One, new Vector3(5, 0, 0));
        physics.SetBody(body, 1);
        var spring = physics.CreateSpringJoint(body, null, 2, 2, 1);
        Assert.Null(spring.Entity2);

        Run(world, 3);

        output.WriteLine($"distance {body.GetPosition(true).Length()}");
        Assert.Equal(2, body.GetPosition(true).Length(), 0.02f);
    }

    [Fact]
    public void A_spring_is_handed_to_the_solver_at_most_at_the_joint_stiffness()
    {
        var (world, physics) = Scene();
        var a = Cube(world, Vector3.One, Vector3.Zero);
        var b = Cube(world, Vector3.One, new Vector3(3, 0, 0));
        physics.SetBody(a, 1);
        physics.SetBody(b, 1);
        var stiff = physics.CreateSpringJoint(a, b, 2, 1000, 0.5f);
        var soft = physics.CreateSpringJoint(a, null, 0, 2, 0.5f);

        var solver = physics.Simulation!.Solver;
        solver.GetDescription(stiff.Handle, out BepuPhysics.Constraints.DistanceServo given);
        Assert.Equal(JointSet.Stiffness, given.SpringSettings.Frequency, 0.001f);
        Assert.Equal(0.5f, given.SpringSettings.DampingRatio, 0.001f);
        Assert.Equal(2, given.TargetDistance);
        solver.GetDescription(soft.Handle, out given);
        Assert.Equal(2, given.SpringSettings.Frequency, 0.001f);

        // half the substep rate: JointSet.Substeps substeps to each update of 1/60 s
        Run(world, 1);
        Assert.True(JointSet.Stiffness <= 0.5f * 60 * physics.Simulation.Solver.SubstepCount);
        Assert.True(float.IsFinite(a.GetX(true)) && float.IsFinite(b.GetX(true)));
    }

    [Fact]
    public void Spring_and_hinge_arguments_are_checked()
    {
        var (world, physics) = Scene();
        var a = Cube(world, Vector3.One, Vector3.Zero);
        var b = Cube(world, Vector3.One, new Vector3(3, 0, 0));
        var s = Cube(world, Vector3.One, new Vector3(0, 3, 0));
        physics.SetBody(a, 1);
        physics.SetBody(b, 1);
        physics.SetBody(s, 0);

        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateSpringJoint(a, b, -1, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateSpringJoint(a, b, 2, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateSpringJoint(a, b, 2, -1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateSpringJoint(a, b, 2, 1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateSpringJoint(a, b, float.NaN, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateSpringJoint(a, b, 2, float.NaN, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateSpringJoint(a, b, 2, float.PositiveInfinity, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateSpringJoint(a, null, 2, 1, float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateHingeJoint(a, b, Vector3.Zero, Vector3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateHingeJoint(a, b, Vector3.Zero, new Vector3(0, 1e-7f, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateHingeJoint(a, null, Vector3.Zero, new Vector3(float.NaN, 1, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateHingeJoint(a, null, new Vector3(0, float.NaN, 0), Vector3.UnitY));
        Assert.Equal("two static bodies cannot be joined",
            Assert.Throws<InvalidOperationException>(() => physics.CreateSpringJoint(s, null, 2, 1, 1)).Message);
        Assert.Equal("an entity cannot be joined to itself",
            Assert.Throws<InvalidOperationException>(() => physics.CreateHingeJoint(a, a, Vector3.Zero, Vector3.UnitY)).Message);

        Assert.Equal(0, physics.JointCount);
        foreach (var entity in new[] { a, b, s })
        {
            Assert.Empty(physics.BodyOf(entity)!.Joints);
            Assert.False(physics.BodyOf(entity)!.Kinematic);
        }
    }

    /// <summary>A scene under gravity: a static ground 40 x 1 x 40 (top at 0) with a unit cube resting on it, and two
    /// unit cubes a at (0, 5, 0) and b at (3, 5, 0), mass 1; every model in it.</summary>
    static (World World, PhysicsWorld Physics, Model A, Model B, Model[] All) Bystanders()
    {
        var (world, physics) = Scene(9.81f);
        var ground = Cube(world, new Vector3(40, 1, 40), new Vector3(0, -0.5f, 0));
        physics.SetBody(ground, 0);
        var resting = Cube(world, Vector3.One, new Vector3(-5, 0.5f, 0));
        var a = Cube(world, Vector3.One, new Vector3(0, 5, 0));
        var b = Cube(world, Vector3.One, new Vector3(3, 5, 0));
        foreach (var cube in new[] { resting, a, b }) physics.SetBody(cube, 1);
        return (world, physics, a, b, [ground, resting, a, b]);
    }

    static bool AllFinite(IEnumerable<Entity> entities) =>
        entities.All(e => e.GetPosition(true) is var p && float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z));

    /// <summary>A frequency of 1e-20 or less made the body NaN at the first step: below 0.001 it is given to the solver
    /// as 0.001.</summary>
    [Theory]
    [InlineData(1e-20f, 0f)]
    [InlineData(1e-38f, 1f)]
    public void A_spring_frequency_below_0_001_is_given_as_0_001(float frequency, float damping)
    {
        var (world, physics, a, b, all) = Bystanders();
        var between = physics.CreateSpringJoint(a, b, 2, frequency, damping);
        var toWorld = physics.CreateSpringJoint(b, null, 1, frequency, damping);

        var solver = physics.Simulation!.Solver;
        foreach (var spring in new[] { between, toWorld })
        {
            solver.GetDescription(spring.Handle, out BepuPhysics.Constraints.DistanceServo given);
            Assert.Equal(JointSet.MinSpringFrequency, given.SpringSettings.Frequency);
            Assert.Equal(0.001f, given.SpringSettings.Frequency);
        }
        var finite = true;
        for (var i = 0; i < 300; i++)
        {
            world.Update();
            finite &= AllFinite(all);
        }
        Assert.True(finite, "a position became infinite or NaN");
    }

    [Fact]
    public void A_joint_point_far_from_a_body_and_a_long_spring_are_refused()
    {
        var (_, physics, a, b, _) = Bystanders();
        var world = a.World;
        var far = Cube(world, Vector3.One, new Vector3(200000, 5, 0));
        var post = Cube(world, Vector3.One, new Vector3(0, 10, 0));
        physics.SetBody(far, 1);
        physics.SetBody(post, 0);

        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateBallJoint(a, null, new Vector3(100001, 5, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateBallJoint(a, post, new Vector3(0, 5, -100001)));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateBallJoint(post, a, new Vector3(0, 100011, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateBallJoint(a, far, new Vector3(0, 5, 0)));   // far from the second
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateHingeJoint(a, null, new Vector3(0, -1e30f, 0), Vector3.UnitY));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateHingeJoint(b, post, new Vector3(3, 5, 1e6f), Vector3.UnitX));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateSpringJoint(a, b, 100001, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateSpringJoint(a, null, 1e30f, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateSpringJoint(a, post, float.MaxValue, 1, 1));

        Assert.Equal(0, physics.JointCount);
        foreach (var entity in new[] { a, b, far, post })
            Assert.Empty(physics.BodyOf(entity)!.Joints);
        Assert.False(physics.BodyOf(post)!.Kinematic);
    }

    [Fact]
    public void A_joint_point_99999_from_its_body_is_accepted()
    {
        var (world, physics, a, _, all) = Bystanders();
        var ball = physics.CreateBallJoint(a, null, new Vector3(99999, 5, 0));
        Assert.Equal(1, physics.JointCount);
        Assert.True(ball.Connected);

        var finite = true;
        for (var i = 0; i < 300; i++)
        {
            world.Update();
            finite &= AllFinite(all);
        }
        Assert.True(finite, "a position became infinite or NaN");
    }

    /// <summary>An axis whose every component is finite but whose length overflows a float (1e20 squared) would
    /// normalise to 0,0,0: it is refused as a zero axis is, and no joint is made.</summary>
    [Theory]
    [InlineData(1e20f, 0, 0)]
    [InlineData(0, -3e19f, 0)]
    [InlineData(2e19f, 2e19f, 2e19f)]
    public void A_hinge_axis_too_long_to_measure_is_refused(float ax, float ay, float az)
    {
        var (world, physics) = Scene();
        var a = Cube(world, Vector3.One, Vector3.Zero);
        physics.SetBody(a, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateHingeJoint(a, null, Vector3.Zero, new Vector3(ax, ay, az)));
        Assert.Equal(0, physics.JointCount);
        Assert.Empty(physics.BodyOf(a)!.Joints);
        // a long axis whose length is still a float is a direction like any other
        var hinge = physics.CreateHingeJoint(a, null, Vector3.Zero, new Vector3(1e18f, 0, 0));
        Run(world, 0.5f);
        Assert.Equal(1, physics.JointCount);
        Assert.False(hinge.Removed);
        Assert.True(float.IsFinite(a.GetX(true)));
    }

    [Fact]
    public void Hinges_with_limits_and_springs_follow_their_bodies_out_and_back()
    {
        var (world, physics) = Scene();
        var (door, hinge) = Door(world, physics);
        hinge.SetLimits(0, 10);
        var weight = Cube(world, Vector3.One, new Vector3(5, 0, 0));
        physics.SetBody(weight, 1);
        var spring = physics.CreateSpringJoint(weight, null, 2, 2, 1);

        // the door's body replaced, the weight rescaled, then both hidden and shown again
        var heavier = physics.SetBody(door, 2);
        weight.SetScale(0.25f, 0.25f, 0.25f);
        world.Update();
        Assert.Same(heavier, hinge.Body1);
        Assert.True(hinge.Connected);
        Assert.True(spring.Connected);
        door.Hidden = weight.Hidden = true;
        world.Update();
        Assert.False(hinge.Connected);
        Assert.False(spring.Connected);
        Assert.Equal(2, physics.JointCount);
        door.Hidden = weight.Hidden = false;
        world.Update();
        Assert.True(hinge.Connected);
        Assert.True(spring.Connected);

        PushOpen(physics, door);
        var high = 0f;
        for (var i = 0; i < 180; i++)
        {
            world.Update();
            high = MathF.Max(high, hinge.Angle);
        }
        Assert.True(high <= 12, $"the door opened to {high} degrees");
        Assert.Equal(2, weight.GetPosition(true).Length(), 0.02f);
        Assert.Equal((0f, 10f), hinge.Limits!.Value);
    }

    [Fact]
    public void A_heavy_door_on_a_light_part_hung_from_the_world_holds()
    {
        // a light part (unit cube, mass 1) hung by a ball joint from the world at its top; a door of mass 100 hinged at
        // its right side on (0, 1, 0), pushed open; under gravity for 10 s
        var (world, physics) = Scene(9.81f);
        var part = Cube(world, Vector3.One, new Vector3(0, 10, 0));
        physics.SetBody(part, 1);
        physics.CreateBallJoint(part, null, new Vector3(0, 10.5f, 0));
        var door = Cube(world, new Vector3(2, 4, 0.2f), new Vector3(1.5f, 10, 0));
        physics.SetBody(door, 100);
        var point = new Vector3(0.5f, 10, 0);
        var hinge = physics.CreateHingeJoint(door, part, point, Vector3.UnitY);
        var (onDoor, onPart) = (Local(door, point), Local(part, point));
        physics.BodyOf(door)!.Push(new Vector3(0, 0, 200), Edge(door, 1));

        var (gap, finite, opened) = (0f, true, 0f);
        for (var i = 0; i < 600; i++)
        {
            world.Update();
            opened = MathF.Max(opened, MathF.Abs(hinge.Angle));
            var (pd, pp) = (door.GetPosition(true), part.GetPosition(true));
            finite &= float.IsFinite(pd.X + pd.Y + pd.Z) && float.IsFinite(pp.X + pp.Y + pp.Z);
            gap = MathF.Max(gap, (Vector3.Transform(onDoor, door.WorldMatrix) - Vector3.Transform(onPart, part.WorldMatrix)).Length());
        }

        output.WriteLine($"hinge gap {gap}, widest turn {opened}");
        Assert.True(finite, "a position became infinite or NaN");
        Assert.True(gap < 0.05f, $"the hinge point opened by {gap}");
        Assert.True(opened > 20, $"the door turned only {opened} degrees");
    }

    /// <summary><paramref name="world"/> (a world position) in <paramref name="entity"/>'s own space now.</summary>
    static Vector3 Local(Entity entity, Vector3 world)
    {
        Assert.True(Matrix4x4.Invert(entity.WorldMatrix, out var inverse));
        return Vector3.Transform(world, inverse);
    }
}
