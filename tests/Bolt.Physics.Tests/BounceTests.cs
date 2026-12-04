using System.Numerics;
using Bolt.Scene;
using Xunit.Abstractions;
using static Bolt.Physics.Tests.TestScene;

namespace Bolt.Physics.Tests;

/// <summary>Bounce, done by the wrapper from Bepu's contact data. The expected values are the physics trial's
/// (spikes/physics-trial/RESULTS.md, third trial). The trial ran without damping; here every velocity loses
/// <see cref="StepState.Damping"/> per second, so bodies start close to what they hit and are read as soon as the
/// bounce has been given, and the row of balls compares with the damped ideal.</summary>
public class BounceTests(ITestOutputHelper output)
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
    static EntityBody Ground(World world, PhysicsWorld physics) =>
        physics.SetBody(Cube(world, new Vector3(40, 1, 40), new Vector3(0, -0.5f, 0)), 0);

    /// <summary>Two spheres of diameter 1 on the x axis, 0.1 apart, moving at <paramref name="u1"/> and
    /// <paramref name="u2"/>.</summary>
    static (World World, PhysicsWorld Physics, EntityBody A, EntityBody B) HeadOn(float m1, float u1, float m2, float u2,
        float e1, float e2)
    {
        var (world, physics) = Scene();
        var a = physics.SetBody(Sphere(world, 1, new Vector3(-0.55f, 0, 0)), m1);
        var b = physics.SetBody(Sphere(world, 1, new Vector3(0.55f, 0, 0)), m2);
        (a.Bounce, b.Bounce) = (e1, e2);
        a.Velocity = new Vector3(u1, 0, 0);
        b.Velocity = new Vector3(u2, 0, 0);
        return (world, physics, a, b);
    }

    /// <summary>Updates until an update has given a bounce (at most half a second).</summary>
    static void RunUntilBounce(World world, PhysicsWorld physics)
    {
        for (var i = 0; i < 30; i++)
        {
            world.Update();
            if (physics.BounceImpulses.Count > 0) return;
        }
        Assert.Fail("no bounce was given within half a second");
    }

    static float Energy(EntityBody body)
    {
        // spheres only: the inertia is the same about every axis
        var spin = body.Spin.Length() * (MathF.PI / 180);
        var inertia = 1 / body.Inertia.InverseInertiaTensor.XX;
        return 0.5f * body.Mass * body.Velocity.LengthSquared() + 0.5f * inertia * spin * spin;
    }

    [Theory] // no gravity, spheres of diameter 1 meeting along x: m1, u1, m2, u2, bounce -> v1, v2 (each within 0.02)
    [InlineData(1f, 5f, 1f, -5f, 0.5f, -2.5f, 2.5f)]
    [InlineData(1f, 5f, 1f, -5f, 1f, -5f, 5f)]
    [InlineData(1f, 5f, 10f, 0f, 0.5f, -1.82f, 0.68f)]
    [InlineData(10f, 5f, 1f, 0f, 0.5f, 4.32f, 6.82f)]
    [InlineData(1f, 8f, 1f, 3f, 0.5f, 4.25f, 6.75f)]
    public void Head_on_bounce_matches_the_textbook(float m1, float u1, float m2, float u2, float e, float v1, float v2)
    {
        var (world, physics, a, b) = HeadOn(m1, u1, m2, u2, e, e);

        RunUntilBounce(world, physics);

        output.WriteLine($"speeds after: {a.Velocity.X:0.0000}, {b.Velocity.X:0.0000}");
        Assert.Equal(v1, a.Velocity.X, 0.02f);
        Assert.Equal(v2, b.Velocity.X, 0.02f);
    }

    [Theory]
    [InlineData(0.8f, 0f)]
    [InlineData(0f, 0.8f)]
    public void The_larger_bounce_of_a_pair_is_used(float e1, float e2)
    {
        var (world, physics, a, b) = HeadOn(1, 5, 1, -5, e1, e2);

        RunUntilBounce(world, physics);

        Assert.Equal(-4f, a.Velocity.X, 0.02f);
        Assert.Equal(4f, b.Velocity.X, 0.02f);
    }

    [Fact]
    public void Slow_arrivals_do_not_bounce()
    {
        var (world, physics, a, b) = HeadOn(1, 0.4f, 1, -0.4f, 1, 1);   // closing at 0.8, below the threshold of 1

        Run(world, 1);

        Assert.True(MathF.Abs(b.Velocity.X - a.Velocity.X) < 0.1f, $"they part at {b.Velocity.X - a.Velocity.X}");
        Assert.Empty(physics.BounceImpulses);
    }

    [Fact]
    public void A_drop_under_gravity_bounces_close_to_what_was_asked()
    {
        var (world, physics) = Scene(G);
        Ground(world, physics);
        var ball = Sphere(world, 1, new Vector3(0, 2.5f, 0));
        var body = physics.SetBody(ball, 1);
        body.Bounce = 0.5f;

        float? apex = null;
        var previous = 0f;
        for (var i = 0; i < 180 && apex is null; i++)
        {
            world.Update();
            var gap = ball.GetY(true) - 0.5f;
            var vy = body.Velocity.Y;
            if (previous > 0 && vy <= 0 && gap > 0.002f) apex = gap;
            previous = vy;
        }

        Assert.NotNull(apex);
        var ratio = apex.Value / 2;
        output.WriteLine($"first rebound height / drop = {ratio:0.0000} (speed kept {MathF.Sqrt(ratio):0.0000})");
        Assert.InRange(ratio, 0.19f, 0.25f);
    }

    [Fact]
    public void A_throw_at_45_degrees_keeps_its_speed_along_the_ground()
    {
        var (world, physics) = Scene();
        Ground(world, physics).Friction = 0;
        var body = physics.SetBody(Sphere(world, 1, new Vector3(0, 0.6f, 0)), 1);
        body.Friction = 0;
        body.Bounce = 0.5f;
        body.Velocity = new Vector3(5, -5, 0);

        RunUntilBounce(world, physics);

        output.WriteLine($"velocity after {body.Velocity}, spin {body.Spin.Length():0.0000} degrees per second");
        Assert.Equal(5f, body.Velocity.X, 0.02f);
        Assert.Equal(2.5f, body.Velocity.Y, 0.05f);
        Assert.True(body.Spin.Length() < 1, $"the spin is {body.Spin}");
    }

    [Fact]
    public void A_bouncy_stack_still_stands_and_sleeps()
    {
        var (physics, boxes) = StackTests.Stack(1, G, bounce: 0.9f);

        StackTests.AssertStands(1, physics, boxes);
    }

    /// <summary>The share of a speed that damping leaves after <paramref name="seconds"/>.</summary>
    static float Kept(float seconds) => MathF.Pow(1 - StepState.Damping, seconds);

    /// <summary>Five spheres of mass 1 in a row along x, touching, friction 0, no gravity, every ball given
    /// <paramref name="bounce"/>; a sixth arrives at 5. Runs 3 s and returns, per update, the momentum along x and
    /// the kinetic energy.</summary>
    (float Momentum, float Energy)[] Row(float bounce)
    {
        var (world, physics) = Scene();
        var balls = new EntityBody[6];
        for (var i = 0; i < 6; i++)
        {
            var x = i < 5 ? i : -2f;
            balls[i] = physics.SetBody(Sphere(world, 1, new Vector3(x, 0, 0)), 1);
            balls[i].Bounce = bounce;
            balls[i].Friction = 0;
        }
        balls[5].Velocity = new Vector3(5, 0, 0);

        var run = new (float, float)[180];
        for (var update = 1; update <= 180; update++)
        {
            world.Update();
            var t = update / 60f;
            var (momentum, energy) = (balls.Sum(b => b.Velocity.X), balls.Sum(Energy));
            run[update - 1] = (momentum, energy);
            foreach (var given in physics.BounceImpulses)
                output.WriteLine($"   bounce between balls {given.A.BodyHandle.Value} and {given.B.BodyHandle.Value}, impulse {given.Size:0.000}");
            if (update % 6 == 0 || update <= 30)
                output.WriteLine($"t {t:0.000}  energy / damped start {energy / (12.5f * Kept(t) * Kept(t)):0.0000}  " +
                    $"momentum x {momentum:0.0000}  speeds {string.Join(" ", balls.Select(b => b.Velocity.X.ToString("0.000")))}");
        }
        return run;
    }

    [Fact]
    public void A_row_of_touching_balls_struck_at_one_end_gains_no_energy_and_keeps_momentum()
    {
        var run = Row(1);

        // every velocity loses the damping each second: momentum and energy are compared with the damped ideal
        for (var i = 0; i < run.Length; i++)
        {
            var t = (i + 1) / 60f;
            var ideal = 12.5f * Kept(t) * Kept(t);
            Assert.True(run[i].Energy <= 1.01f * ideal, $"at {t:0.000} s the energy is {run[i].Energy / ideal:0.0000} x the damped ideal");
        }
        Assert.Equal(5 * Kept(3), run[^1].Momentum, 0.01f * 5 * Kept(3));
    }

    [Fact]
    public void A_row_of_half_bouncy_balls_keeps_momentum_and_never_gains_energy()
    {
        var run = Row(0.5f);

        foreach (var (_, energy) in run) Assert.True(energy <= 12.5f, $"the energy rose to {energy}");
        Assert.Equal(5 * Kept(3), run[^1].Momentum, 0.01f * 5 * Kept(3));
    }

    [Fact]
    public void A_row_ending_against_a_wall_moved_once_and_left_still_gains_no_energy()
    {
        // the wall is a static the program moved once, so a kinematic body inside, now at rest: guarded as a static
        var (world, physics) = Scene();
        var wall = Cube(world, new Vector3(1, 3, 3), new Vector3(5.5f, 0, 0));
        physics.SetBody(wall, 0);
        world.Update();
        wall.SetPosition(5, 0, 0, true);   // its face now at x = 4.5, where the last ball's side will be
        Run(world, 1);

        var balls = new EntityBody[6];
        for (var i = 0; i < 6; i++)
        {
            balls[i] = physics.SetBody(Sphere(world, 1, new Vector3(i < 5 ? i : -2f, 0, 0)), 1);
            balls[i].Bounce = 1;
            balls[i].Friction = 0;
        }
        balls[5].Velocity = new Vector3(5, 0, 0);

        var worst = 0f;
        for (var update = 1; update <= 180; update++)
        {
            world.Update();
            var t = update / 60f;
            var share = balls.Sum(Energy) / (12.5f * Kept(t) * Kept(t));
            worst = MathF.Max(worst, share);
            if (update % 6 == 0 || update <= 30) output.WriteLine($"t {t:0.000}  energy / damped start {share:0.0000}");
            Assert.True(share <= 1.01f, $"at {t:0.000} s the energy is {share:0.0000} x the damped ideal");
        }
        output.WriteLine($"highest energy / damped start: {worst:0.0000}");
    }

    [Fact]
    public void Losses_far_away_do_not_pay_for_a_later_bounce()
    {
        // No gravity. While a bouncy ball is kept closing on a static block (a tiny push against it every update),
        // two heavy boxes far away collide head-on without bounce and stop, losing 2500 units of kinetic energy. Then
        // a row of balls (bounce 1) is struck: the boxes' lost energy must not let the row gain energy. (Under
        // gravity a row lying on the ground loses energy to the ground and cannot show this.)
        var (world, physics) = Scene();
        physics.SetBody(Cube(world, Vector3.One, new Vector3(11, 0, -10)), 0);
        // a light ball, so that the push keeping it closing adds almost nothing (0.00125 a step) to the energy sums
        var pressed = physics.SetBody(Sphere(world, 1, new Vector3(10, 0, -10)), 0.01f);
        pressed.Bounce = 0.5f;
        var left = physics.SetBody(Cube(world, Vector3.One, new Vector3(-13, 0, -10)), 100);
        var right = physics.SetBody(Cube(world, Vector3.One, new Vector3(-9, 0, -10)), 100);
        left.Velocity = new Vector3(5, 0, 0);
        right.Velocity = new Vector3(-5, 0, 0);
        for (var update = 0; update < 120; update++)
        {
            pressed.Push(new Vector3(0.005f, 0, 0));
            world.Update();
        }
        Assert.True(MathF.Abs(left.Velocity.X + right.Velocity.X) < 0.01f && MathF.Abs(left.Velocity.X) < 0.5f,
            $"the boxes move at {left.Velocity.X} and {right.Velocity.X}");

        // the row is made now, as in the row test: a row left lying long enough falls asleep and is struck differently
        var balls = new EntityBody[6];
        for (var i = 0; i < 6; i++)
        {
            balls[i] = physics.SetBody(Sphere(world, 1, new Vector3(i < 5 ? i : -2f, 0, 10)), 1);
            balls[i].Bounce = 1;
            balls[i].Friction = 0;
        }
        balls[5].Velocity = new Vector3(5, 0, 0);
        var worst = 0f;
        for (var update = 1; update <= 120; update++)
        {
            pressed.Push(new Vector3(0.005f, 0, 0));
            world.Update();
            var t = update / 60f;
            var share = balls.Sum(Energy) / (12.5f * Kept(t) * Kept(t));
            worst = MathF.Max(worst, share);
            if (update % 6 == 0 || update <= 30) output.WriteLine($"t {t:0.000}  row energy / damped start {share:0.0000}");
            Assert.True(share <= 1.01f, $"at {t:0.000} s the row's energy is {share:0.0000} x its damped ideal");
        }
        output.WriteLine($"highest row energy / damped start: {worst:0.0000}");
    }

    [Fact]
    public void Bounces_of_bodies_at_rest_with_no_budget_are_not_given()
    {
        // every changed body at rest before the bounces: a = 0; with no budget the bounces must not be given
        var (s, budget) = BounceWorld.Fit(0, 1, 0);

        Assert.Equal(0, s);
        Assert.Equal(0, budget);
    }

    [Fact]
    public void Bounces_that_fit_the_budget_are_given_in_full()
    {
        var (s, budget) = BounceWorld.Fit(1, 1, 5);

        Assert.Equal(1, s);
        Assert.Equal(3, budget, 1e-12);
    }

    [Fact]
    public void A_heap_of_bouncy_balls_never_gains_energy()
    {
        // 30 spheres of bounce 1 dropped between four static walls onto static ground, gravity 9.81, 10 s
        var (world, physics) = Scene(G);
        Ground(world, physics);
        foreach (var (size, at) in new[]
                 {
                     (new Vector3(8, 60, 1), new Vector3(0, 30, 3.5f)), (new Vector3(8, 60, 1), new Vector3(0, 30, -3.5f)),
                     (new Vector3(1, 60, 8), new Vector3(3.5f, 30, 0)), (new Vector3(1, 60, 8), new Vector3(-3.5f, 30, 0)),
                 })
            physics.SetBody(Cube(world, size, at), 0);
        var random = new Random(7);
        var balls = new List<(Entity Entity, EntityBody Body)>();
        for (var i = 0; i < 30; i++)
        {
            var p = new Vector3((i % 3 - 1) * 1.5f + (random.NextSingle() - 0.5f) * 0.2f, 1 + i / 9 * 1.5f, (i / 3 % 3 - 1) * 1.5f);
            var ball = Sphere(world, 0.8f, p);
            var body = physics.SetBody(ball, 1);
            body.Bounce = 1;
            balls.Add((ball, body));
        }
        float Total() => balls.Sum(b => Energy(b.Body) + b.Body.Mass * G * b.Entity.GetY(true));

        var start = Total();
        var worst = start;
        for (var update = 1; update <= 600; update++)
        {
            world.Update();
            var total = Total();
            worst = MathF.Max(worst, total);
            Assert.True(total <= 1.01f * start, $"at {update / 60f:0.00} s the energy is {total / start:0.0000} x the start");
        }
        output.WriteLine($"highest energy / start: {worst / start:0.0000}, at the end {Total() / start:0.0000}");
    }

    [Fact]
    public void Bodies_without_bounce_cost_nothing()
    {
        var (world, physics) = Scene(G);
        Ground(world, physics);
        var dropped = physics.SetBody(Sphere(world, 1, new Vector3(0, 2.5f, 0)), 1);
        var striker = physics.SetBody(Sphere(world, 1, new Vector3(5, 0.5f, 0)), 1);
        physics.SetBody(Sphere(world, 1, new Vector3(7, 0.5f, 0)), 1);
        striker.Velocity = new Vector3(5, 0, 0);

        Run(world, 2);
        Assert.Equal(0, physics.BouncePairsNoted);

        // the counter does count: the same scene with a bounce notes pairs
        dropped.Bounce = 0.5f;
        dropped.Velocity = new Vector3(0, -5, 0);
        Run(world, 0.5f);
        Assert.True(physics.BouncePairsNoted > 0);
    }

    [Fact]
    public void Bounce_is_validated_and_defaults_to_0()
    {
        var (world, physics) = Scene();
        var body = physics.SetBody(Sphere(world, 1, Vector3.Zero), 1);

        Assert.Equal(0f, body.Bounce);
        Assert.Throws<ArgumentOutOfRangeException>(() => body.Bounce = -0.1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => body.Bounce = 1.1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => body.Bounce = float.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => body.Bounce = float.PositiveInfinity);
        body.Bounce = 1;
        Assert.Equal(1f, body.Bounce);
        var ground = physics.SetBody(Cube(world, Vector3.One, new Vector3(0, -5, 0)), 0);
        ground.Bounce = 0.5f;
        Assert.Equal(0.5f, ground.Bounce);
    }

    [Fact]
    public void A_bounce_is_recorded_for_its_step_only()
    {
        var (world, physics, _, _) = HeadOn(1, 5, 1, -5, 0.5f, 0.5f);

        RunUntilBounce(world, physics);

        var bounce = Assert.Single(physics.BounceImpulses);
        // bounce x closing speed / (1/m1 + 1/m2), plus what stops the closing speed the solver left (at most 5% of 10)
        Assert.InRange(bounce.Size, 2.5f, 2.75f);
        world.Update();
        Assert.Empty(physics.BounceImpulses);
    }

    [Fact]
    public void Bounce_set_while_out_of_the_simulation_applies_when_it_returns()
    {
        var (world, physics) = Scene();
        var ball = Sphere(world, 1, new Vector3(-0.55f, 0, 0));
        var a = physics.SetBody(ball, 1);
        var b = physics.SetBody(Sphere(world, 1, new Vector3(0.55f, 0, 0)), 1);
        ball.Hidden = true;
        world.Update();

        a.Bounce = 1;
        Assert.Equal(1f, a.Bounce);
        world.Update();
        Assert.Equal(0, physics.BouncePairsNoted);   // out of the simulation: no bounce in the scene

        ball.Hidden = false;
        world.Update();
        a.Velocity = new Vector3(5, 0, 0);
        RunUntilBounce(world, physics);
        Assert.Equal(0f, a.Velocity.X, 0.02f);
        Assert.Equal(5f, b.Velocity.X, 0.02f);
    }

    [Fact]
    public void A_moving_static_body_bounces_what_it_hits_at_its_own_speed()
    {
        // a static wall the program moves at 5 strikes a resting ball of bounce 1: the ball leaves at 5 + 1 x 5
        var (world, physics) = Scene();
        var wall = Cube(world, new Vector3(1, 3, 3), new Vector3(-1, 0, 0));
        physics.SetBody(wall, 0);
        var ball = physics.SetBody(Sphere(world, 1, new Vector3(0.1f, 0, 0)), 1);
        ball.Bounce = 1;

        var bounced = false;
        for (var i = 0; i < 20 && !bounced; i++)
        {
            wall.Move(5f / 60, 0, 0);
            world.Update();
            bounced = physics.BounceImpulses.Count > 0;
        }

        Assert.True(bounced, "no bounce was given");
        Assert.Equal(10f, ball.Velocity.X, 0.05f);
    }
}
