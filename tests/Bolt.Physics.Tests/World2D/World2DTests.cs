using System.Numerics;
using static Bolt.Physics.Tests.World2D.Scene2D;

namespace Bolt.Physics.Tests.World2D;

public class World2DTests
{
    // ------------------------------------------------------------------ settings

    [Fact]
    public void PixelsPerUnit_is_32_and_changes_only_without_bodies()
    {
        var world = new PhysicsWorld2D();
        Assert.Equal(32, world.PixelsPerUnit);

        world.PixelsPerUnit = 64;
        Assert.Equal(64, world.PixelsPerUnit);

        var box = world.CreateBox(10, 10, 1, Vector2.Zero);
        var error = Assert.Throws<InvalidOperationException>(() => world.PixelsPerUnit = 16);
        Assert.Equal("bodies exist", error.Message);
        Assert.Equal(64, world.PixelsPerUnit);

        world.RemoveBody(box);
        world.PixelsPerUnit = 16;
        Assert.Equal(16, world.PixelsPerUnit);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void PixelsPerUnit_must_be_positive_and_finite(float ppu)
    {
        var world = new PhysicsWorld2D();

        Assert.Throws<ArgumentOutOfRangeException>(() => world.PixelsPerUnit = ppu);
        Assert.Equal(32, world.PixelsPerUnit);
    }

    [Fact]
    public void Gravity_starts_at_zero_and_must_be_finite()
    {
        var world = new PhysicsWorld2D();
        Assert.Equal(Vector2.Zero, world.Gravity);

        world.Gravity = new Vector2(1, 600);
        Assert.Equal(new Vector2(1, 600), world.Gravity);
        Assert.Throws<ArgumentOutOfRangeException>(() => world.Gravity = new Vector2(float.NaN, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.Gravity = new Vector2(0, float.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.Gravity = new Vector2(float.NegativeInfinity, 0));
        Assert.Equal(new Vector2(1, 600), world.Gravity);
    }

    [Fact]
    public void Changing_gravity_wakes_sleeping_bodies()
    {
        var world = new PhysicsWorld2D();
        var floater = Box(world, 32, 32, 1, new Vector2(-500, 0));
        Run(world, 120);
        Assert.True(floater.Asleep, "the box left alone did not fall asleep");

        world.Gravity = new Vector2(0, 600);

        Assert.False(floater.Asleep);
        var y = floater.Position.Y;
        Run(world, 30);
        Assert.True(floater.Position.Y - y > 10, $"the box fell {floater.Position.Y - y} px");

        Ground(world, 400);
        var sleeper = Box(world, 32, 32, 1, new Vector2(300, 384));
        Run(world, 180);
        Assert.True(sleeper.Asleep, "the box on the ground did not fall asleep");
        world.Gravity = new Vector2(0, 600);
        Assert.True(sleeper.Asleep, "setting the same gravity woke the box");
    }

    // -------------------------------------------------------------------- bodies

    [Fact]
    public void Sizes_and_masses_are_checked()
    {
        var world = new PhysicsWorld2D();

        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreateBox(0, 10, 1, Vector2.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreateBox(10, float.NaN, 1, Vector2.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreateBox(10, 10, float.NaN, Vector2.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreateBox(10, 10, -1, Vector2.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreateCircle(-1, 1, Vector2.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreateCircle(10, float.PositiveInfinity, Vector2.Zero));
        var error = Assert.Throws<ArgumentException>(() => world.CreateLine(new Vector2(5, 5), new Vector2(5, 5)));
        Assert.StartsWith("the two ends must not be the same point", error.Message);
        // finite, but its square in units overflows
        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreateBox(1e30f, 10, 0, Vector2.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreateCircle(1e30f, 0, Vector2.Zero));
        Assert.Equal(0, world.BodyCount);
    }

    [Fact]
    public void Vectors_that_are_not_finite_are_refused()
    {
        var world = new PhysicsWorld2D();
        var box = world.CreateBox(10, 10, 1, Vector2.Zero);
        var nan = new Vector2(float.NaN, 0);
        var infinite = new Vector2(0, float.PositiveInfinity);

        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreateBox(10, 10, 1, nan));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreateCircle(10, 1, infinite));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreateLine(nan, Vector2.One));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreateLine(Vector2.Zero, infinite));
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Position = nan);
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Angle = float.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Angle = float.NegativeInfinity);
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Velocity = infinite);
        // finite in pixels, infinite in units
        world.RemoveBody(box);
        world.PixelsPerUnit = 0.01f;
        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreateCircle(1, 1, new Vector2(float.MaxValue, 0)));
        Assert.Equal(0, world.BodyCount);
    }

    [Fact]
    public void RemoveBody_refuses_a_body_of_another_world_or_a_removed_one()
    {
        var world = new PhysicsWorld2D();
        var other = new PhysicsWorld2D();
        var box = world.CreateBox(10, 10, 1, Vector2.Zero);

        Assert.Throws<ArgumentException>(() => other.RemoveBody(box));
        Assert.Empty(world.RemoveBody(box));
        Assert.True(box.IsRemoved);
        Assert.Equal(0, world.BodyCount);
        Assert.Throws<ArgumentException>(() => world.RemoveBody(box));
    }

    [Fact]
    public void A_box_rests_on_its_origin_offset()
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, 600) };
        Ground(world, 200);
        var box = world.CreateBox(40, 20, 2, new Vector2(10, 5));
        box.Position = new Vector2(100, 100);

        Run(world, 180);

        Assert.Equal(2, box.Mass);
        Assert.False(box.IsStatic);
        Assert.InRange(box.Position.Y, 184.5f, 185.5f);
    }

    [Fact]
    public void A_circle_rests_on_its_centre_offset()
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, 600) };
        Ground(world, 200);
        var ball = world.CreateCircle(10, 1, new Vector2(0, 5));
        ball.Position = new Vector2(100, 100);

        Run(world, 180);

        Assert.Equal(1, ball.Mass);
        Assert.InRange(ball.Position.Y, 184.5f, 185.5f);
    }

    [Fact]
    public void A_line_is_static_with_its_origin_in_the_middle()
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, 600) };
        var line = world.CreateLine(new Vector2(0, 200), new Vector2(640, 220));

        Assert.True(line.IsStatic);
        Assert.Equal(0, line.Mass);
        Assert.Equal(320, line.Position.X, 1e-3f);
        Assert.Equal(210, line.Position.Y, 1e-3f);
        Assert.Equal(0, line.Angle);

        var box = Box(world, 32, 32, 1, new Vector2(320, 100));
        Run(world, 180);

        // the line is 210 at x 320 and slopes by 1.8 degrees: the box's centre rests 16 px above it, give or take
        Assert.InRange(box.Position.Y, 190, 196);
        Assert.InRange(box.Position.X, 310, 330);
        Assert.True(box.Velocity.Length() < 1, $"still moving at {box.Velocity}");
    }

    // -------------------------------------------------------------------- motion

    [Fact]
    public void Without_gravity_a_body_stays_where_it_is()
    {
        var world = new PhysicsWorld2D();
        var box = Box(world, 32, 32, 1, new Vector2(50, 60));

        Run(world, 120);

        Assert.Equal(50, box.Position.X, 1e-3f);
        Assert.Equal(60, box.Position.Y, 1e-3f);
    }

    [Fact]
    public void With_gravity_a_body_falls_as_physics_says()
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, 600) };
        var box = Box(world, 32, 32, 1, Vector2.Zero);

        Run(world, 60);

        Assert.InRange(box.Velocity.Y, 580, 600);
        Assert.InRange(box.Position.Y, 290, 305);
    }

    [Fact]
    public void Bodies_lose_3_percent_of_their_speed_per_second()
    {
        var world = new PhysicsWorld2D();
        var box = Box(world, 32, 32, 1, Vector2.Zero);
        box.Velocity = new Vector2(100, 0);

        Run(world, 60);

        Assert.Equal(97, box.Velocity.X, 0.5f);
    }

    [Theory]
    [InlineData(32f, 64f)]
    [InlineData(16f, 32f)]
    public void Nothing_goes_faster_than_the_top_speed(float ppu, float perUpdate)
    {
        var world = new PhysicsWorld2D { PixelsPerUnit = ppu };
        var box = Box(world, 32, 32, 1, Vector2.Zero);
        box.Velocity = new Vector2(10000, 0);

        world.Update(1);

        Assert.Equal(2 * ppu * 60, world.TopSpeed);
        Assert.Equal(perUpdate, box.Position.X, 0.5f);
        Assert.Equal(world.TopSpeed, box.Velocity.X, 1f);
    }

    [Fact]
    public void Position_and_Angle_round_trip()
    {
        var world = new PhysicsWorld2D();
        var box = world.CreateBox(32, 32, 1, new Vector2(16, 16));
        var plank = world.CreateBox(64, 8, 0, new Vector2(32, 4));

        foreach (var body in new[] { box, plank })
        {
            body.Position = new Vector2(123.5f, -40);
            body.Angle = 30;
            Assert.Equal(123.5f, body.Position.X, 1e-3f);
            Assert.Equal(-40, body.Position.Y, 1e-3f);
            Assert.Equal(30, body.Angle, 1e-3f);
            body.Angle = 190;
            Assert.Equal(-170, body.Angle, 1e-3f);
            body.Angle = -190;
            Assert.Equal(170, body.Angle, 1e-3f);
            Assert.Equal(123.5f, body.Position.X, 1e-3f);
            Assert.Equal(-40, body.Position.Y, 1e-3f);
            world.Update(1);
            Assert.Equal(123.5f, body.Position.X, 1e-3f);
            Assert.Equal(-40, body.Position.Y, 1e-3f);
            Assert.Equal(170, body.Angle, 1e-3f);
        }
    }

    [Fact]
    public void A_teleport_keeps_velocity_and_wakes()
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, 600) };
        var faller = Box(world, 32, 32, 1, new Vector2(-500, 0));
        Run(world, 60);
        var vy = faller.Velocity.Y;

        faller.Position -= new Vector2(0, 100);
        Assert.Equal(vy, faller.Velocity.Y);
        world.Update(1);
        Assert.Equal(vy, faller.Velocity.Y, 0.02f * vy);

        Ground(world, 400);
        var sleeper = Box(world, 32, 32, 1, new Vector2(300, 384));
        Run(world, 180);
        Assert.True(sleeper.Asleep, "the box on the ground did not fall asleep");
        sleeper.Position = new Vector2(600, 384);
        Assert.False(sleeper.Asleep);
    }

    [Fact]
    public void Repositioning_a_static_wakes_what_rested_on_it()
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, 600) };
        // placed, so already moved once (an Aether kinematic body) before the box falls asleep on it: the first
        // move's change of body type wakes what touches it, a later one does not
        var platform = Box(world, 200, 8, 0, new Vector2(320, 300));
        var box = Box(world, 32, 32, 1, new Vector2(320, 280));
        Run(world, 180);
        Assert.True(box.Asleep, "the box on the static did not fall asleep");

        platform.Position += new Vector2(0, 5000);
        world.Update(1);

        Assert.False(box.Asleep);
        var y = box.Position.Y;
        Run(world, 30);
        Assert.True(box.Position.Y - y > 10, $"the box fell {box.Position.Y - y} px");
    }

    // ------------------------------------------------------------- moved statics

    /// <summary>Gravity (0, 600); a static box 200 x 8 centred at (320, 300); a box of 32, mass 1, resting on it;
    /// friction 1 on both; one second to settle.</summary>
    static (PhysicsWorld2D World, Body2D Platform, Body2D Box) Platform(bool line = false)
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, 600) };
        var platform = line
            ? world.CreateLine(new Vector2(220, 296), new Vector2(420, 296))
            : Box(world, 200, 8, 0, new Vector2(320, 300));
        var box = Box(world, 32, 32, 1, new Vector2(320, 280));
        SetFriction(platform, 1);
        SetFriction(box, 1);
        Run(world, 60);
        return (world, platform, box);
    }

    /// <summary>Moves <paramref name="platform"/> by (2, 0) before each of 120 updates (240 px).</summary>
    static void Carry(PhysicsWorld2D world, Body2D platform)
    {
        for (var i = 0; i < 120; i++)
        {
            platform.Position += new Vector2(2, 0);
            world.Update(1);
        }
    }

    [Fact]
    public void A_platform_moved_every_update_carries_what_stands_on_it()
    {
        var (world, platform, box) = Platform();
        var x = box.Position.X;

        Carry(world, platform);

        Assert.True(box.Position.X - x >= 216, $"carried {box.Position.X - x} px of 240");
        var gap = box.Position.Y + 16 - (platform.Position.Y - 4);
        Assert.True(MathF.Abs(gap) <= 1, $"the box's bottom is {gap} px from the platform's top");
    }

    [Fact]
    public void A_wall_moved_into_a_resting_box_pushes_it()
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, 600) };
        Ground(world, 400);
        var box = Box(world, 32, 32, 1, new Vector2(320, 384));
        var wall = Box(world, 8, 64, 0, new Vector2(290, 368));   // its right side 10 px left of the box
        Run(world, 30);

        var startX = box.Position.X;
        for (var i = 0; i < 240; i++)
        {
            wall.Position += new Vector2(1, 0);
            world.Update(1);
            Assert.True(box.Position.X > wall.Position.X, $"update {i}: the box is behind the wall");
            var overlap = wall.Position.X + 4 - (box.Position.X - 16);
            Assert.True(overlap <= 1, $"update {i}: the wall overlaps the box by {overlap} px");
        }
        Assert.True(box.Position.X - startX > 200, $"the box was pushed {box.Position.X - startX} px");
    }

    [Fact]
    public void A_platform_that_stops_stops_pushing()
    {
        var (world, platform, box) = Platform();
        Carry(world, platform);
        var put = platform.Position;
        var x = box.Position.X;

        Run(world, 60);

        Assert.Equal(put.X, platform.Position.X, 1e-3f);
        Assert.Equal(put.Y, platform.Position.Y, 1e-3f);
        Assert.Equal(0, platform.Native.LinearVelocity.X);
        Assert.Equal(0, platform.Native.LinearVelocity.Y);
        Assert.Equal(0, platform.Native.AngularVelocity);
        // slip from 120 px/s: v^2 / (2 * friction * g) = 14400 / 1200 = 12 px
        Assert.True(MathF.Abs(box.Position.X - x) <= 12 + 1, $"the box slid on {box.Position.X - x} px");
        Assert.True(MathF.Abs(box.Velocity.X) < 1, $"the box still moves at {box.Velocity.X} px/s");
    }

    [Fact]
    public void A_jump_too_far_for_one_step_is_a_reposition()
    {
        var (world, platform, box) = Platform();
        var to = platform.Position + new Vector2(5000, 0);
        var y = box.Position.Y;

        platform.Position = to;
        world.Update(1);

        Assert.Equal(to.X, platform.Position.X, 1e-3f);
        Assert.Equal(to.Y, platform.Position.Y, 1e-3f);
        Assert.True(MathF.Abs(box.Velocity.X) <= 1, $"the box was thrown at {box.Velocity.X} px/s");
        Run(world, 30);
        Assert.True(box.Position.Y - y > 10, $"the box fell {box.Position.Y - y} px");
    }

    [Fact]
    public void Turning_a_static_plank_turns_what_lies_on_it()
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, 600) };
        var plank = Box(world, 192, 8, 0, new Vector2(320, 300));
        var box = Box(world, 16, 32, 1, new Vector2(384, 280));
        SetFriction(plank, 1);
        SetFriction(box, 1);
        Run(world, 60);
        var y = box.Position.Y;

        for (var i = 0; i < 30; i++)
        {
            plank.Angle += 0.5f;
            world.Update(1);
        }

        Assert.Equal(15, plank.Angle, 1e-3f);
        Assert.InRange(box.Angle, 13, 16);
        Assert.True(box.Position.Y > y, "the box was not carried down");
    }

    [Fact]
    public void A_moved_static_stays_static_to_callers()
    {
        var (world, platform, _) = Platform();
        Carry(world, platform);

        Assert.True(platform.IsStatic);
        Assert.Equal(0, platform.Mass);
        Assert.False(platform.Asleep);
        Assert.Equal(Vector2.Zero, platform.Velocity);
        var error = Assert.Throws<InvalidOperationException>(() => platform.Velocity = new Vector2(1, 0));
        Assert.Equal("a static body cannot be moved this way", error.Message);
        platform.Position += new Vector2(2, 0);   // mid-move, before the update
        Assert.Equal(Vector2.Zero, platform.Velocity);
        world.Update(1);
        Assert.Equal(Vector2.Zero, platform.Velocity);
    }

    [Fact]
    public void A_moved_line_carries_too()
    {
        var (world, line, box) = Platform(line: true);
        var x = box.Position.X;

        Carry(world, line);

        Assert.True(box.Position.X - x >= 216, $"carried {box.Position.X - x} px of 240");
    }

    /// <summary>Drops a box of 32 at <paramref name="x"/>, 100 px above <paramref name="top"/>, and asserts that
    /// <paramref name="sleeper"/> is asleep after every one of the next 120 updates.</summary>
    static void AssertSleepsThroughAFarLanding(PhysicsWorld2D world, Body2D sleeper, float x, float top)
    {
        Assert.True(sleeper.Asleep, "the box did not fall asleep");
        Box(world, 32, 32, 1, new Vector2(x, top - 116));
        for (var i = 0; i < 120; i++)
        {
            world.Update(1);
            Assert.True(sleeper.Asleep, $"update {i}: the box far from the landing woke");
        }
    }

    [Fact]
    public void A_body_asleep_on_a_placed_ground_stays_asleep_when_another_lands_far_away()
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, 600) };
        Box(world, 2000, 20, 0, new Vector2(500, 400));   // top at 390, from x -500 to 1500
        var sleeper = Box(world, 32, 32, 1, new Vector2(0, 374));
        Run(world, 180);

        AssertSleepsThroughAFarLanding(world, sleeper, 1100, 390);
    }

    [Fact]
    public void A_platform_that_stopped_is_static_again()
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, 600) };
        var platform = Box(world, 2000, 20, 0, new Vector2(500, 400));
        var rider = Box(world, 32, 32, 1, new Vector2(0, 374));
        SetFriction(platform, 1);
        SetFriction(rider, 1);
        Run(world, 60);
        Carry(world, platform);
        Assert.True(platform.Kinematic, "the platform is not kinematic after the update that swept it");
        world.Update(0);   // no step: nothing changes
        Assert.True(platform.Kinematic, "the platform turned static in an update that took no step");
        world.Update(1);   // the first stepping update with no move
        Assert.False(platform.Kinematic, "the platform is still kinematic after a stepping update with no move");
        Run(world, 179);

        AssertSleepsThroughAFarLanding(world, rider, rider.Position.X + 1100, 390);
    }

    /// <summary>A box of 32 on a static box 200 x 20 under gravity 600, 600 updates; the static is put at the place it
    /// already is before every update when <paramref name="reput"/>. Returns in how many updates the box was
    /// asleep.</summary>
    static int UpdatesAsleep(bool reput)
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, 600) };
        var ground = Box(world, 200, 20, 0, new Vector2(320, 400));
        var box = Box(world, 32, 32, 1, new Vector2(320, 374));
        var asleep = 0;
        for (var i = 0; i < 600; i++)
        {
            if (reput)
            {
                ground.Position = new Vector2(320, 400);
                ground.Angle = 0;
            }
            world.Update(1);
            if (box.Asleep) asleep++;
        }
        return asleep;
    }

    [Fact]
    public void A_static_put_where_it_is_every_update_lets_what_rests_on_it_sleep()
    {
        var once = UpdatesAsleep(false);
        var everyUpdate = UpdatesAsleep(true);

        Assert.True(once >= 500, $"asleep {once} of 600 updates on a ground placed once");
        Assert.True(everyUpdate >= once - 5, $"asleep {everyUpdate} of 600 updates on a ground re-put every update, {once} placed once");
    }

    [Fact]
    public void A_static_put_where_it_is_is_not_swept()
    {
        var world = new PhysicsWorld2D();
        var wall = Box(world, 32, 32, 0, new Vector2(100, 100));
        world.Update(1);   // the placing sweep (a jump: put there)
        world.Update(1);

        wall.Position = new Vector2(100, 100);
        world.Update(1);

        Assert.False(wall.Kinematic);
        Assert.Null(wall.Target);
        Assert.Equal(new Vector2(100, 100), wall.Position);
    }

    // ------------------------------------------------------------------ stepping

    [Theory]
    [InlineData(1000f, 10)]
    [InlineData(0f, 0)]
    [InlineData(-1f, 0)]
    [InlineData(float.NaN, 0)]
    [InlineData(float.PositiveInfinity, 0)]
    [InlineData(1f, 1)]
    [InlineData(2f, 2)]
    [InlineData(0.5f, 1)]
    [InlineData(0.01f, 1)]
    [InlineData(0.009f, 0)]
    [InlineData(1e-20f, 0)]
    [InlineData(1e-37f, 0)]
    public void Steps_per_update(float elapsed, int steps)
    {
        var world = new PhysicsWorld2D();
        world.CreateBox(10, 10, 1, Vector2.Zero);

        world.Update(elapsed);

        Assert.Equal(steps, world.StepsTaken);
    }

    [Theory]
    [InlineData(1e-20f)]
    [InlineData(1e-37f)]
    public void A_tiny_elapsed_between_ordinary_updates_leaves_a_resting_box_at_rest(float tiny)
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, 600) };
        Ground(world, 400);
        var box = Box(world, 32, 32, 1, new Vector2(320, 300));
        Run(world, 45);   // landed and at rest, not yet asleep
        Assert.False(box.Asleep);
        Assert.True(box.Velocity.Length() < 1, $"the box still moves at {box.Velocity}");

        for (var i = 0; i < 60; i++)
        {
            world.Update(tiny);
            world.Update(1);
            Assert.True(float.IsFinite(box.Position.X) && float.IsFinite(box.Position.Y), $"position {box.Position}");
            Assert.True(box.Velocity.Length() < 1, $"update {i}: the box moves at {box.Velocity}");
            Assert.InRange(box.Position.Y, 383, 385);
        }
    }

    [Fact]
    public void A_world_without_bodies_takes_no_steps()
    {
        var world = new PhysicsWorld2D();

        world.Update(1);
        world.RemoveBody(world.CreateBox(10, 10, 1, Vector2.Zero));
        world.Update(1);

        Assert.Equal(0, world.StepsTaken);
    }

    [Fact]
    public void Dispose_frees_everything()
    {
        var world = new PhysicsWorld2D();
        var box = world.CreateBox(10, 10, 1, Vector2.Zero);
        var line = Ground(world, 100);

        world.Dispose();

        Assert.True(world.IsDisposed);
        Assert.True(box.IsRemoved);
        Assert.True(line.IsRemoved);
        Assert.Equal(0, world.BodyCount);
        Assert.Throws<ObjectDisposedException>(() => world.CreateBox(10, 10, 1, Vector2.Zero));
        Assert.Throws<ObjectDisposedException>(() => world.CreateCircle(10, 1, Vector2.Zero));
        Assert.Throws<ObjectDisposedException>(() => world.CreateLine(Vector2.Zero, Vector2.One));
        Assert.Throws<ObjectDisposedException>(() => world.Update(1));
        Assert.Throws<ObjectDisposedException>(() => world.RemoveBody(box));
        world.Dispose();   // a second time does nothing
    }
}
