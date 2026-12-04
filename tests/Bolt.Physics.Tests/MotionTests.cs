using System.Numerics;
using Bolt.Scene;
using static Bolt.Physics.Tests.TestScene;

namespace Bolt.Physics.Tests;

/// <summary>Velocity, spin, pushes, forces, friction and sleep on <see cref="EntityBody"/>.</summary>
public class MotionTests
{
    const float G = 9.81f;

    static (World World, PhysicsWorld Physics) Scene(float gravity = 0)
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        physics.Gravity = new Vector3(0, -gravity, 0);
        return (world, physics);
    }

    /// <summary>A static ground 40 x 1 x 40 whose top is at y = 0.</summary>
    static EntityBody Ground(World world, PhysicsWorld physics)
    {
        var ground = Cube(world, new Vector3(40, 1, 40), new Vector3(0, -0.5f, 0));
        return physics.SetBody(ground, 0);
    }

    /// <summary>A 1 x 1 x 1 cube lying on a static 20 degree slope; both bodies are returned with the cube's entity.</summary>
    static (EntityBody Slope, EntityBody Box, Entity BoxEntity) BoxOnSlope(World world, PhysicsWorld physics)
    {
        var ground = Cube(world, new Vector3(40, 1, 40), new Vector3(0, -0.5f, 0));
        ground.SetRotation(0, 0, 20);
        var up = new Vector3(ground.WorldMatrix.M21, ground.WorldMatrix.M22, ground.WorldMatrix.M23);
        up /= up.Length();
        var box = Cube(world, new Vector3(1, 1, 1), new Vector3(0, -0.5f, 0) + up * 1.005f);
        box.SetRotation(0, 0, 20);
        return (physics.SetBody(ground, 0), physics.SetBody(box, 1), box);
    }

    static float SlideDistance(float slopeFriction, float boxFriction)
    {
        var (world, physics) = Scene(G);
        var (slope, box, entity) = BoxOnSlope(world, physics);
        slope.Friction = slopeFriction;
        box.Friction = boxFriction;
        var start = entity.GetPosition(true);
        Run(world, 2);
        return Vector3.Distance(start, entity.GetPosition(true));
    }

    [Fact]
    public void Velocity_moves_the_body()
    {
        var (world, physics) = Scene();
        var ball = Sphere(world, 1, Vector3.Zero);
        var body = physics.SetBody(ball, 1);

        body.Velocity = new Vector3(3, 0, 0);
        Run(world, 1);

        Assert.Equal(3f, ball.GetX(true), 0.1f);   // 3 less 3% damping
        Assert.Equal(0f, ball.GetY(true), 1e-4f);
    }

    [Fact]
    public void Push_changes_velocity_by_impulse_over_mass()
    {
        var (world, physics) = Scene();
        var body = physics.SetBody(Sphere(world, 1, Vector3.Zero), 4);

        body.Push(new Vector3(8, 0, 0));

        Assert.Equal(2f, body.Velocity.X, 1e-4f);
        Assert.Equal(0f, body.Velocity.Y, 1e-4f);
        Assert.Equal(0f, body.Spin.Length(), 1e-3f);
    }

    [Fact]
    public void Push_off_centre_also_spins()
    {
        var (world, physics) = Scene();
        var body = physics.SetBody(Cube(world, new Vector3(1, 1, 1), Vector3.Zero), 1);

        body.Push(new Vector3(5, 0, 0), new Vector3(0, 0.5f, 0));

        Assert.Equal(5f, body.Velocity.X, 1e-4f);
        Assert.True(body.Spin.Length() > 1, $"the spin is {body.Spin}");
    }

    [Fact]
    public void Push_is_measured_from_the_centre_of_mass_not_the_entity_origin()
    {
        var (world, physics) = Scene();
        var pivot = world.CreatePivot();
        pivot.SetBox(1, -0.5f, -0.5f, 1, 1, 1);   // a box whose centre is at x = 1.5, off the origin
        var body = physics.SetBody(pivot, 1, BodyShape.Box);

        body.Push(new Vector3(0, 5, 0), new Vector3(1.5f, 0, 0));   // through the centre of mass: no spin
        Assert.Equal(0f, body.Spin.Length(), 1e-3f);

        body.Push(new Vector3(0, 5, 0), new Vector3(0, 0, 0));      // through the origin: a lever arm of 1.5
        Assert.True(body.Spin.Length() > 1, $"the spin is {body.Spin}");
    }

    [Fact]
    public void Force_lasts_one_update()
    {
        var (world, physics) = Scene();
        var body = physics.SetBody(Sphere(world, 1, Vector3.Zero), 2);

        body.Force(new Vector3(120, 0, 0));
        world.Update();
        var after = body.Velocity.X;
        world.Update();

        Assert.Equal(1f, after, 0.01f);
        Assert.True(body.Velocity.X <= after + 1e-4f, $"the velocity grew from {after} to {body.Velocity.X}");
    }

    [Fact]
    public void Force_accumulates_before_an_update_and_is_cleared_without_a_step()
    {
        var (world, physics) = Scene();
        var body = physics.SetBody(Sphere(world, 1, Vector3.Zero), 2);

        body.Force(new Vector3(60, 0, 0));
        body.Force(new Vector3(60, 0, 0));
        world.Update();
        Assert.Equal(1f, body.Velocity.X, 0.01f);

        body.Force(new Vector3(1000, 0, 0));
        world.Update(0);   // no time passes: nothing is applied, and the force is gone
        world.Update();
        Assert.Equal(1f, body.Velocity.X, 0.05f);
    }

    [Fact]
    public void Force_every_update_accelerates_steadily()
    {
        var (world, physics) = Scene();
        var body = physics.SetBody(Sphere(world, 1, Vector3.Zero), 2);

        for (var i = 0; i < 60; i++)
        {
            body.Force(new Vector3(120, 0, 0));   // 60 N per kg-less unit: a = 60
            world.Update();
        }

        Assert.Equal(60f, body.Velocity.X, 60 * 0.03f);
    }

    /// <summary>A force acts for the time actually simulated: past the 10-step cap an update simulates less than its
    /// elapsed time, and the force must shrink with it as gravity does.</summary>
    [Theory]
    [InlineData(1f)]
    [InlineData(10f)]
    [InlineData(20f)]
    [InlineData(100f)]
    public void A_force_that_cancels_gravity_cancels_it_in_any_update(float elapsed)
    {
        var (world, physics) = Scene(10);
        var body = physics.SetBody(Sphere(world, 1, Vector3.Zero), 2);

        body.Force(new Vector3(0, 20, 0));
        world.Update(elapsed);

        Assert.Equal(0f, body.Velocity.Y, 0.01f);
    }

    [Theory]
    [InlineData(0, 90, 0)]
    [InlineData(90, 0, 0)]
    [InlineData(0, 0, 90)]
    public void Spin_turns_as_TurnEntity_would(float p, float y, float r)
    {
        var (world, physics) = Scene();
        var ball = Sphere(world, 1, Vector3.Zero);
        var body = physics.SetBody(ball, 1);
        var expected = world.CreatePivot();

        body.Spin = new Vector3(p, y, r);
        Run(world, 0.25f);
        expected.Turn(p / 4, y / 4, r / 4);

        Assert.Equal(expected.Pitch(true), ball.Pitch(true), 1.5f);
        Assert.Equal(expected.Yaw(true), ball.Yaw(true), 1.5f);
        Assert.Equal(expected.Roll(true), ball.Roll(true), 1.5f);
        Assert.Equal(p / 4, ball.Pitch(true), 1.5f);
        Assert.Equal(y / 4, ball.Yaw(true), 1.5f);
        Assert.Equal(r / 4, ball.Roll(true), 1.5f);
    }

    [Fact]
    public void Spin_reads_back_as_set()
    {
        var (world, physics) = Scene();
        var body = physics.SetBody(Sphere(world, 1, Vector3.Zero), 1);

        body.Spin = new Vector3(10, -20, 30);

        Assert.Equal(10f, body.Spin.X, 1e-3f);
        Assert.Equal(-20f, body.Spin.Y, 1e-3f);
        Assert.Equal(30f, body.Spin.Z, 1e-3f);
    }

    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(0, 1, 0)]
    [InlineData(0, 0, 1)]
    public void Twist_on_a_sphere_spins_it_about_that_axis(float x, float y, float z)
    {
        var (world, physics) = Scene();
        var body = physics.SetBody(Sphere(world, 1, Vector3.Zero), 1);

        body.Twist(new Vector3(x, y, z) * 0.5f);

        // a solid sphere of mass 1 and radius 0.5 has inertia 0.1: 0.5 / 0.1 = 5 rad/s, turning the way Spin does
        var expected = new Vector3(x, y, z) * (5 * 180 / MathF.PI);
        Assert.True(Vector3.Distance(expected, body.Spin) < 0.5f, $"expected {expected}, got {body.Spin}");
        Assert.Equal(0f, body.Velocity.Length(), 1e-4f);
    }

    [Fact]
    public void A_static_body_cannot_be_pushed_or_given_velocity()
    {
        var (world, physics) = Scene(G);
        var wall = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 5, 0));
        var body = physics.SetBody(wall, 0);

        Assert.Throws<InvalidOperationException>(() => body.Velocity = Vector3.One);
        Assert.Throws<InvalidOperationException>(() => body.Spin = Vector3.One);
        Assert.Equal("a static body cannot be pushed",
            Assert.Throws<InvalidOperationException>(() => body.Push(Vector3.One)).Message);
        Assert.Throws<InvalidOperationException>(() => body.Force(Vector3.One));
        Assert.Throws<InvalidOperationException>(() => body.Twist(Vector3.One));
        Assert.Equal(Vector3.Zero, body.Velocity);
        Assert.False(body.Asleep);

        wall.SetPosition(3, 5, 0, true);   // moved by the program: a kinematic body inside, still static outside
        world.Update();
        Assert.Throws<InvalidOperationException>(() => body.Velocity = Vector3.One);
        Assert.Throws<InvalidOperationException>(() => body.Push(Vector3.One));
        Assert.Equal(Vector3.Zero, body.Velocity);
        Assert.Equal(Vector3.Zero, body.Spin);
        Assert.False(body.Asleep);
    }

    [Fact]
    public void Non_finite_values_are_refused()
    {
        var (world, physics) = Scene();
        var body = physics.SetBody(Sphere(world, 1, Vector3.Zero), 1);
        var bad = new Vector3(0, float.NaN, 0);

        Assert.Throws<ArgumentOutOfRangeException>(() => body.Push(bad));
        Assert.Throws<ArgumentOutOfRangeException>(() => body.Push(Vector3.One, bad));
        Assert.Throws<ArgumentOutOfRangeException>(() => body.Force(bad));
        Assert.Throws<ArgumentOutOfRangeException>(() => body.Force(Vector3.One, new Vector3(float.PositiveInfinity, 0, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => body.Twist(bad));
        Assert.Throws<ArgumentOutOfRangeException>(() => body.Velocity = bad);
        Assert.Throws<ArgumentOutOfRangeException>(() => body.Spin = bad);
        Assert.Equal(Vector3.Zero, body.Velocity);
    }

    [Fact]
    public void Friction_is_validated_and_defaults_to_half()
    {
        var (world, physics) = Scene();
        var body = physics.SetBody(Sphere(world, 1, Vector3.Zero), 1);

        Assert.Equal(0.5f, body.Friction);
        Assert.Throws<ArgumentOutOfRangeException>(() => body.Friction = -0.1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => body.Friction = float.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => body.Friction = float.PositiveInfinity);
        body.Friction = 2;
        Assert.Equal(2f, body.Friction);
    }

    [Fact]
    public void Friction_0_slides_and_friction_1_stops()
    {
        var slides = SlideDistance(0, 0);
        var stops = SlideDistance(1, 1);

        Assert.True(slides > 5, $"with no friction the box moved {slides}");
        Assert.True(stops < 0.1f, $"with friction 1 the box moved {stops}");
    }

    [Fact]
    public void Pair_friction_is_the_geometric_mean()
    {
        var slides = SlideDistance(1, 0);   // sqrt(1 x 0) = 0
        var alsoSlides = SlideDistance(0, 1);

        Assert.True(slides > 5, $"the box moved {slides}");
        Assert.True(alsoSlides > 5, $"the box moved {alsoSlides}");
    }

    [Fact]
    public void A_resting_body_falls_asleep_and_Wake_wakes_it()
    {
        var (world, physics) = Scene(G);
        Ground(world, physics);
        var cube = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 0.51f, 0));
        var body = physics.SetBody(cube, 1);
        Assert.False(body.Asleep);

        Run(world, 3);
        Assert.True(body.Asleep, "the cube did not fall asleep within 3 s");

        body.Wake();
        Assert.False(body.Asleep);
        Run(world, 0.5f);
        Assert.Equal(0.5f, cube.GetY(true), 0.05f);
        Assert.Equal(0f, cube.GetX(true), 0.05f);
    }

    [Fact]
    public void A_push_wakes_a_sleeping_body()
    {
        var (world, physics) = Scene(G);
        Ground(world, physics);
        var body = physics.SetBody(Cube(world, new Vector3(1, 1, 1), new Vector3(0, 0.51f, 0)), 1);
        Run(world, 3);
        Assert.True(body.Asleep);

        body.Push(new Vector3(0, 0, 1));

        Assert.False(body.Asleep);
        Assert.True(body.Velocity.Z > 0.9f);
    }

    [Fact]
    public void Velocity_wakes_a_sleeping_body_and_Force_and_Twist_too()
    {
        var (world, physics) = Scene(G);
        Ground(world, physics);
        var body = physics.SetBody(Cube(world, new Vector3(1, 1, 1), new Vector3(0, 0.51f, 0)), 1);
        foreach (var act in new Action[]
                 {
                     () => body.Velocity = new Vector3(0, 0, 1),
                     () => body.Spin = new Vector3(0, 10, 0),
                     () => body.Force(new Vector3(0, 0, 1)),
                     () => body.Twist(new Vector3(0, 1, 0)),
                 })
        {
            Run(world, 3);
            Assert.True(body.Asleep);
            act();
            Assert.False(body.Asleep);
        }
    }

    [Fact]
    public void A_body_out_of_the_simulation_accepts_the_calls_and_does_nothing()
    {
        var (world, physics) = Scene();
        var ball = Sphere(world, 1, Vector3.Zero);
        var body = physics.SetBody(ball, 1);
        ball.Hidden = true;
        world.Update();

        body.Velocity = new Vector3(5, 0, 0);
        body.Spin = new Vector3(0, 90, 0);
        body.Push(new Vector3(5, 0, 0));
        body.Force(new Vector3(5, 0, 0));
        body.Twist(new Vector3(0, 1, 0));
        body.Wake();

        Assert.Equal(Vector3.Zero, body.Velocity);
        Assert.Equal(Vector3.Zero, body.Spin);
        Assert.False(body.Asleep);

        ball.Hidden = false;
        Run(world, 1);
        Assert.Equal(0f, ball.GetX(true), 1e-3f);
        Assert.Equal(0f, body.Velocity.Length(), 1e-3f);
    }
}
