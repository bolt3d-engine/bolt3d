using System.Numerics;
using static Bolt.Physics.Tests.World2D.Scene2D;

namespace Bolt.Physics.Tests.World2D;

/// <summary>Spin, pushes, forces, friction, bounce, bullets and sleep of 2D bodies. No gravity unless a test sets
/// it.</summary>
public class Motion2DTests
{
    /// <summary>Gravity of 9.81 units per second squared at the default 32 pixels per unit.</summary>
    const float G = 313.9f;

    // ------------------------------------------------------------ pushes and forces

    [Theory]
    [InlineData(16f)]
    [InlineData(32f)]
    [InlineData(64f)]
    public void Push_changes_velocity_by_impulse_over_mass(float ppu)
    {
        var world = new PhysicsWorld2D { PixelsPerUnit = ppu };
        var box = Box(world, 32, 32, 4, new Vector2(100, 100));

        box.Push(new Vector2(8, 0));

        // at once, before any update; forgetting to divide the impulse by PixelsPerUnit would give 2 * ppu
        Assert.Equal(2, box.Velocity.X, 1e-3f);
        Assert.Equal(0, box.Velocity.Y, 1e-3f);
        Assert.Equal(0, box.Spin, 1e-3f);
    }

    [Fact]
    public void An_off_centre_push_spins_the_same_at_any_scale()
    {
        float SpinAt(float ppu)
        {
            var world = new PhysicsWorld2D { PixelsPerUnit = ppu };
            var box = Box(world, 32, 32, 1, new Vector2(100, 100));
            box.Push(new Vector2(0, 100), box.Position + new Vector2(16, 0));
            return box.Spin;
        }

        var coarse = SpinAt(16);
        var fine = SpinAt(64);

        Assert.True(coarse > 0, $"a push down on the right edge spun {coarse} degrees per second, not clockwise");
        Assert.True(MathF.Abs(coarse - fine) <= 0.001f * MathF.Abs(coarse), $"spin {coarse} at 16, {fine} at 64");
    }

    [Fact]
    public void Force_lasts_one_update()
    {
        var world = new PhysicsWorld2D();
        var box = Box(world, 32, 32, 2, Vector2.Zero);

        box.Force(new Vector2(120, 0));
        world.Update(1);
        var once = box.Velocity.X;
        world.Update(1);

        Assert.Equal(1, once, 0.01f);
        Assert.True(box.Velocity.X <= once, $"the speed grew from {once} to {box.Velocity.X} without a force");
    }

    [Fact]
    public void A_force_acts_for_the_time_simulated()
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, 600) };
        var box = Box(world, 32, 32, 2, Vector2.Zero);

        foreach (var elapsed in new[] { 1f, 10f, 20f, 100f })
        {
            box.Force(new Vector2(0, -1200));   // exactly holds up mass 2 under 600
            world.Update(elapsed);
            Assert.True(MathF.Abs(box.Velocity.Y) <= 0.5f, $"after Update({elapsed}) vy is {box.Velocity.Y}");
        }
    }

    [Fact]
    public void Force_every_update_accelerates_steadily()
    {
        var world = new PhysicsWorld2D();
        var box = Box(world, 32, 32, 2, Vector2.Zero);

        for (var i = 0; i < 60; i++)
        {
            box.Force(new Vector2(120, 0));
            world.Update(1);
        }

        Assert.Equal(60, box.Velocity.X, 0.03f * 60);
    }

    // ---------------------------------------------------------------------- spin

    [Fact]
    public void Spin_turns_clockwise_as_Angle_grows()
    {
        var world = new PhysicsWorld2D();
        var box = Box(world, 32, 32, 1, Vector2.Zero);

        box.Spin = 90;
        Assert.Equal(90, box.Spin, 1e-3f);
        Run(world, 60);

        Assert.InRange(box.Angle, 86, 90);
    }

    [Fact]
    public void Spin_has_a_top_speed()
    {
        var world = new PhysicsWorld2D();
        var box = Box(world, 32, 32, 1, Vector2.Zero);

        box.Spin = 10000;
        world.Update(1);

        Assert.Equal(5400, box.Spin, 1f);
    }

    [Fact]
    public void A_static_body_cannot_be_pushed_spun_or_given_velocity()
    {
        var world = new PhysicsWorld2D();
        var wall = Box(world, 32, 32, 0, Vector2.Zero);
        var line = Ground(world, 100);

        foreach (var body in new[] { wall, line })
        {
            foreach (var act in new Action[]
                     {
                         () => body.Push(new Vector2(1, 0)),
                         () => body.Push(new Vector2(1, 0), Vector2.Zero),
                         () => body.Force(new Vector2(1, 0)),
                         () => body.Force(new Vector2(1, 0), Vector2.Zero),
                         () => body.Spin = 10,
                         () => body.Velocity = new Vector2(1, 0),
                     })
            {
                var error = Assert.Throws<InvalidOperationException>(act);
                Assert.Equal("a static body cannot be moved this way", error.Message);
            }
            Assert.Equal(Vector2.Zero, body.Velocity);
            Assert.Equal(0, body.Spin);
        }

        // also while it is swept (an Aether kinematic body during the update)
        wall.Position = new Vector2(10, 0);
        wall.Angle = 30;
        world.Update(1);
        Assert.Equal(0, wall.Spin);
        Assert.Throws<InvalidOperationException>(() => wall.Spin = 10);
        Assert.Throws<InvalidOperationException>(() => wall.Push(new Vector2(1, 0)));
    }

    [Fact]
    public void Non_finite_values_are_refused()
    {
        var world = new PhysicsWorld2D();
        var box = Box(world, 32, 32, 1, Vector2.Zero);
        var nan = new Vector2(float.NaN, 0);
        var infinite = new Vector2(0, float.PositiveInfinity);

        foreach (var bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => box.Spin = bad);
            Assert.Throws<ArgumentOutOfRangeException>(() => box.Friction = bad);
            Assert.Throws<ArgumentOutOfRangeException>(() => box.Bounce = bad);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Velocity = nan);
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Push(nan));
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Push(infinite));
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Push(Vector2.One, nan));
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Force(nan));
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Force(infinite));
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Force(Vector2.One, infinite));

        // finite, but too large for a light body: the velocity or spin it would give is not finite
        var light = Box(world, 32, 32, 0.001f, new Vector2(500, 0));
        var huge = new Vector2(float.MaxValue, 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => light.Push(huge));
        Assert.Throws<ArgumentOutOfRangeException>(() => light.Push(new Vector2(0, 1e30f), new Vector2(1e30f, 0)));
        light.Force(new Vector2(1e12f, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => light.Force(new Vector2(1e36f, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => light.Force(huge));

        world.Update(1);
        Assert.True(float.IsFinite(light.Position.X) && float.IsFinite(light.Position.Y), $"position {light.Position}");
        Assert.True(float.IsFinite(light.Velocity.X) && float.IsFinite(light.Velocity.Y), $"velocity {light.Velocity}");
        Assert.True(float.IsFinite(light.Spin), $"spin {light.Spin}");

        Assert.Throws<ArgumentOutOfRangeException>(() => box.Friction = -0.1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Bounce = -0.1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Bounce = 1.1f);
        Assert.Equal(0.5f, box.Friction);
        Assert.Equal(0, box.Bounce);

        // finite in pixels, infinite in units
        var tiny = new PhysicsWorld2D { PixelsPerUnit = 0.01f };
        var ball = tiny.CreateCircle(1, 1, Vector2.Zero);
        Assert.Throws<ArgumentOutOfRangeException>(() => ball.Push(huge));
        Assert.Throws<ArgumentOutOfRangeException>(() => ball.Force(huge));
        Assert.Throws<ArgumentOutOfRangeException>(() => ball.Push(Vector2.One, huge));
    }

    /// <summary>Asserts that every component of the body's position and velocity, and its spin, is finite.</summary>
    static void AssertFinite(Body2D body)
    {
        Assert.True(float.IsFinite(body.Position.X) && float.IsFinite(body.Position.Y), $"position {body.Position}");
        Assert.True(float.IsFinite(body.Velocity.X) && float.IsFinite(body.Velocity.Y), $"velocity {body.Velocity}");
        Assert.True(float.IsFinite(body.Spin), $"spin {body.Spin}");
    }

    [Fact]
    public void A_force_too_large_for_a_light_body_is_refused_and_leaves_no_NaN()
    {
        var world = new PhysicsWorld2D();
        var box = Box(world, 10, 10, 0.01f, Vector2.Zero);

        // F / mass is infinite in units although F / 60 / mass was not checked to be
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Force(new Vector2(1.5e38f, 0)));
        world.Update(1);

        AssertFinite(box);
    }

    [Fact]
    public void A_velocity_beyond_the_bound_is_refused_and_does_not_stop_the_body()
    {
        var world = new PhysicsWorld2D();
        var box = Box(world, 32, 32, 1, Vector2.Zero);
        box.Velocity = new Vector2(100, 0);

        Assert.Throws<ArgumentOutOfRangeException>(() => box.Velocity = new Vector2(1e30f, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Spin = 1e30f);
        world.Update(1);

        AssertFinite(box);
        Assert.True(box.Velocity.X > 90, $"the box moves at {box.Velocity.X} px/s");
    }

    [Fact]
    public void A_huge_force_then_a_huge_push_is_refused_and_does_not_stop_the_body()
    {
        var world = new PhysicsWorld2D();
        var box = Box(world, 32, 32, 1, Vector2.Zero);
        box.Velocity = new Vector2(100, 0);

        Assert.Throws<ArgumentOutOfRangeException>(() => box.Force(new Vector2(3e38f, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Push(new Vector2(3e38f, 0)));
        world.Update(1);

        AssertFinite(box);
        Assert.True(box.Velocity.X > 90, $"the box moves at {box.Velocity.X} px/s");
    }

    [Fact]
    public void Velocity_push_and_force_within_the_bound_go_at_the_top_speed()
    {
        var world = new PhysicsWorld2D();
        var fast = Box(world, 32, 32, 1, new Vector2(0, 0));
        var pushed = Box(world, 32, 32, 1, new Vector2(0, 100));
        var forced = Box(world, 32, 32, 1, new Vector2(0, 200));

        fast.Velocity = new Vector2(1e6f, 0);
        pushed.Push(new Vector2(1e6f, 0));
        forced.Force(new Vector2(1e9f, 0));
        world.Update(1);

        foreach (var body in new[] { fast, pushed, forced })
        {
            AssertFinite(body);
            Assert.Equal(world.TopSpeed, body.Velocity.X, 1f);
            Assert.Equal(64, body.Position.X, 0.5f);
        }
    }

    [Fact]
    public void A_spin_within_the_bound_turns_at_the_top_spin()
    {
        var world = new PhysicsWorld2D();
        var box = Box(world, 32, 32, 1, Vector2.Zero);

        box.Spin = 1e9f;
        world.Update(1);

        Assert.Equal(5400, box.Spin, 1f);
    }

    [Fact]
    public void A_removed_body_refuses_changes()
    {
        var world = new PhysicsWorld2D();
        var box = Box(world, 32, 32, 1, Vector2.Zero);
        world.RemoveBody(box);

        foreach (var act in new Action[]
                 {
                     () => box.Spin = 1,
                     () => box.Friction = 1,
                     () => box.Bounce = 1,
                     () => box.Bullet = true,
                     () => box.Wake(),
                     () => box.Push(Vector2.One),
                     () => box.Force(Vector2.One),
                 })
        {
            var error = Assert.Throws<InvalidOperationException>(act);
            Assert.Equal("the body was removed", error.Message);
        }
    }

    // ------------------------------------------------------------------ friction

    /// <summary>A static box 800 x 20 at angle 20 (its top falls to the right) and a box of 32 resting on it, also at
    /// angle 20, under gravity <see cref="G"/>.</summary>
    static (PhysicsWorld2D World, Body2D Slope, Body2D Box) BoxOnSlope()
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, G) };
        var centre = new Vector2(400, 400);
        var slope = Box(world, 800, 20, 0, centre);
        slope.Angle = 20;
        var up = new Vector2(MathF.Sin(20 * MathF.PI / 180), -MathF.Cos(20 * MathF.PI / 180));   // the slope's top normal
        var box = Box(world, 32, 32, 1, centre + up * (10 + 16));
        box.Angle = 20;
        return (world, slope, box);
    }

    /// <summary>How far the box on the slope moves in 2 s with the given frictions.</summary>
    static float SlideDistance(float slopeFriction, float boxFriction)
    {
        var (world, slope, box) = BoxOnSlope();
        slope.Friction = slopeFriction;
        box.Friction = boxFriction;
        var start = box.Position;
        Run(world, 120);
        return Vector2.Distance(start, box.Position);
    }

    [Fact]
    public void Friction_0_slides_and_friction_1_holds()
    {
        var slides = SlideDistance(0, 0);
        var holds = SlideDistance(1, 1);
        var (_, slope, box) = BoxOnSlope();
        Assert.Equal(0.5f, slope.Friction);
        Assert.Equal(0.5f, box.Friction);
        var byDefault = SlideDistance(0.5f, 0.5f);

        Assert.True(slides > 150, $"friction 0 moved {slides} px");
        Assert.True(holds < 3, $"friction 1 moved {holds} px");
        Assert.True(byDefault < 3, $"friction 0.5 moved {byDefault} px");
    }

    [Fact]
    public void Pair_friction_is_the_geometric_mean()
    {
        var slides = SlideDistance(1, 0);

        Assert.True(slides > 150, $"frictions 1 and 0 moved {slides} px");
    }

    [Fact]
    public void Friction_changed_while_resting_applies_at_once()
    {
        var (world, slope, box) = BoxOnSlope();
        slope.Friction = 1;
        box.Friction = 1;
        Run(world, 120);
        var start = box.Position;

        slope.Friction = 0;
        box.Friction = 0;
        Run(world, 120);

        var moved = Vector2.Distance(start, box.Position);
        Assert.True(moved > 100, $"the box moved {moved} px once the friction was 0");
    }

    // -------------------------------------------------------------------- bounce

    /// <summary>The speeds of the first arrival at the ground and of the rebound from it, in pixels per second, of a
    /// ball of radius 16 dropped from 80 px above a ground line under gravity <see cref="G"/>.</summary>
    static (float Arrival, float Rebound) Drop(float ballBounce, float groundBounce)
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, G) };
        var ground = Ground(world, 400);
        ground.Bounce = groundBounce;
        var ball = world.CreateCircle(16, 1, Vector2.Zero);
        ball.Position = new Vector2(100, 320);
        ball.Bounce = ballBounce;

        var (arrival, rebound) = (0f, 0f);
        for (var i = 0; i < 120; i++)
        {
            world.Update(1);
            var vy = ball.Velocity.Y;
            if (rebound == 0 && vy > arrival) arrival = vy;
            if (vy < 0) rebound = MathF.Max(rebound, -vy);
            if (rebound > 0 && vy >= 0) break;
        }
        return (arrival, rebound);
    }

    [Fact]
    public void Bounce_gives_back_about_that_much_speed()
    {
        var (arrival, rebound) = Drop(0.5f, 0);
        var (_, dead) = Drop(0, 0);

        Assert.True(arrival > 190, $"the ball arrived at {arrival} px/s");   // sqrt(2 * 313.9 * 64) = 200
        Assert.InRange(rebound / arrival, 0.45f, 0.56f);
        Assert.True(dead < 1, $"with bounce 0 the ball rebounded at {dead} px/s");
    }

    [Fact]
    public void The_larger_bounce_of_a_pair_is_used()
    {
        var (arrival, rebound) = Drop(0, 0.5f);

        Assert.InRange(rebound / arrival, 0.45f, 0.56f);
    }

    [Theory]
    [InlineData(32f, 25.6f, false)]
    [InlineData(32f, 48f, true)]
    [InlineData(64f, 48f, false)]
    public void Arrivals_slower_than_PixelsPerUnit_do_not_bounce(float ppu, float speed, bool bounces)
    {
        var world = new PhysicsWorld2D { PixelsPerUnit = ppu };
        var ground = Ground(world, 400);
        ground.Bounce = 1;
        var ball = world.CreateCircle(16, 1, Vector2.Zero);
        ball.Position = new Vector2(100, 360);
        ball.Bounce = 1;
        ball.Velocity = new Vector2(0, speed);

        Run(world, 120);   // 24 px to go: there by 1 s even at the slowest

        if (bounces) Assert.True(ball.Velocity.Y < -0.9f * speed, $"at {speed} px/s the ball came back at {ball.Velocity.Y}");
        else Assert.True(MathF.Abs(ball.Velocity.Y) < 1, $"at {speed} px/s the ball moves at {ball.Velocity.Y}");
    }

    // ------------------------------------------------------------------- bullets

    /// <summary>A ball of radius 3.2 shot at 3200 px/s (53.3 px a step) at a wall 3.2 x 320. The wall's centre is
    /// 160 px plus half a step from the ball's, so no step ends with the ball overlapping the wall: at exactly 160 the
    /// third step ends on the wall and even a plain ball is stopped.</summary>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Only_a_bullet_stops_at_a_thin_moving_wall(bool bullet, bool through)
    {
        bool PassesThrough(float wallMass)
        {
            var world = new PhysicsWorld2D();
            var wall = Box(world, 3.2f, 320, wallMass, new Vector2(160 + 3200f / 60 / 2, 0));
            var ball = world.CreateCircle(3.2f, 1, Vector2.Zero);
            ball.Bullet = bullet;
            Assert.Equal(bullet, ball.Bullet);
            ball.Velocity = new Vector2(3200, 0);
            Run(world, 20);
            return ball.Position.X > wall.Position.X;
        }

        Assert.Equal(through, PassesThrough(1));
        Assert.False(PassesThrough(0), "the ball passed a static wall");
    }

    [Fact]
    public void A_static_body_may_be_a_bullet()
    {
        var world = new PhysicsWorld2D();
        var wall = Box(world, 32, 32, 0, Vector2.Zero);

        Assert.False(wall.Bullet);
        wall.Bullet = true;
        Assert.True(wall.Bullet);
    }

    // --------------------------------------------------------------------- sleep

    [Fact]
    public void A_resting_body_falls_asleep_and_Wake_wakes_it()
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, G) };
        var ground = Ground(world, 400);
        var box = Box(world, 32, 32, 1, new Vector2(100, 384));

        var asleepAt = -1;
        for (var i = 1; i <= 180 && asleepAt < 0; i++)
        {
            world.Update(1);
            if (box.Asleep) asleepAt = i;
        }
        Assert.True(asleepAt > 0, "the box did not fall asleep within 3 s");

        box.Wake();
        Assert.False(box.Asleep);

        ground.Wake();
        Assert.False(ground.Asleep);
        Run(world, 180);
        Assert.False(ground.Asleep);
    }

    [Fact]
    public void A_push_wakes_a_sleeping_body()
    {
        var world = new PhysicsWorld2D();
        var box = Box(world, 32, 32, 1, Vector2.Zero);
        Run(world, 120);
        Assert.True(box.Asleep, "the box left alone did not fall asleep");

        box.Push(new Vector2(10, 0));

        Assert.False(box.Asleep);
        Run(world, 10);
        Assert.True(box.Position.X > 1, $"the pushed box moved {box.Position.X} px");
    }
}
