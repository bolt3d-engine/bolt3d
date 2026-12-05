using System.Numerics;
using static Bolt.Physics.Tests.World2D.Scene2D;

namespace Bolt.Physics.Tests.World2D;

/// <summary>The pick (a ray cast) of the 2D world, with no gravity: boxes of 40 at x 100 and 200 on y 100.</summary>
public class Pick2DTests
{
    static (PhysicsWorld2D World, Body2D Near, Body2D Far) Boxes()
    {
        var world = new PhysicsWorld2D();
        var near = Box(world, 40, 40, 1, new Vector2(100, 100));
        var far = Box(world, 40, 40, 1, new Vector2(200, 100));
        return (world, near, far);
    }

    static void Near(Vector2 expected, Vector2 actual)
    {
        Assert.True(Vector2.Distance(expected, actual) <= 0.5f, $"hit at {actual}, expected {expected}");
    }

    [Fact]
    public void Pick_returns_the_nearest_body_and_where_it_was_hit()
    {
        var (world, near, _) = Boxes();

        var hit = world.Pick(new Vector2(0, 100), new Vector2(400, 100), out var point);

        Assert.Same(near, hit);
        Near(new Vector2(80, 100), point);
    }

    [Fact]
    public void Pick_sees_statics_and_lines()
    {
        var world = new PhysicsWorld2D();
        var wall = Box(world, 40, 40, 0, new Vector2(200, 100));
        var line = world.CreateLine(new Vector2(300, 0), new Vector2(300, 200));
        world.Update(1);

        Assert.Same(wall, world.Pick(new Vector2(0, 100), new Vector2(400, 100), out var onWall));
        Near(new Vector2(180, 100), onWall);
        Assert.Same(line, world.Pick(new Vector2(250, 100), new Vector2(400, 100), out var onLine));
        Near(new Vector2(300, 100), onLine);
        Assert.Same(line, world.Pick(new Vector2(400, 100), new Vector2(250, 100), out var fromBehind));
        Near(new Vector2(300, 100), fromBehind);
    }

    [Fact]
    public void A_pick_starting_inside_a_body_finds_the_next_one()
    {
        var (world, _, far) = Boxes();

        var hit = world.Pick(new Vector2(100, 100), new Vector2(400, 100), out var point);

        Assert.Same(far, hit);
        Near(new Vector2(180, 100), point);
    }

    [Fact]
    public void A_miss_and_a_zero_length_pick_return_null_and_0_0()
    {
        var (world, _, _) = Boxes();

        Assert.Null(world.Pick(new Vector2(0, 300), new Vector2(400, 300), out var missed));
        Assert.Equal(Vector2.Zero, missed);
        Assert.Null(world.Pick(new Vector2(90, 100), new Vector2(90, 100), out var still));
        Assert.Equal(Vector2.Zero, still);
    }

    [Theory]
    [InlineData(90f, true)]
    [InlineData(-90f, false)]
    public void Angle_turns_clockwise_on_screen(float angle, bool below)
    {
        var world = new PhysicsWorld2D();
        var bar = world.CreateBox(64, 8, 1, new Vector2(0, 4));
        bar.Position = new Vector2(100, 100);
        bar.Angle = angle;

        var under = world.Pick(new Vector2(90, 150), new Vector2(110, 150), out _);
        var over = world.Pick(new Vector2(90, 50), new Vector2(110, 50), out _);

        Assert.Equal(below ? bar : null, under);
        Assert.Equal(below ? null : bar, over);
    }

    [Fact]
    public void Pick_sees_a_placed_static_before_any_update()
    {
        var world = new PhysicsWorld2D();
        var wall = world.CreateBox(40, 40, 0, new Vector2(20, 20));
        wall.Position = new Vector2(200, 100);

        Assert.Same(wall, world.Pick(new Vector2(0, 100), new Vector2(400, 100), out var point));
        Near(new Vector2(180, 100), point);
        Assert.Null(world.Pick(new Vector2(-400, 0), new Vector2(400, 0), out _));
    }

    [Fact]
    public void A_pick_does_not_disturb_a_platform_being_moved()
    {
        // Task 1's carry scene (World2DTests.Platform and Carry) with a pick across the platform before each update
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, 600) };
        var platform = Box(world, 200, 8, 0, new Vector2(320, 300));
        var box = Box(world, 32, 32, 1, new Vector2(320, 280));
        platform.Friction = 1;
        box.Friction = 1;
        Run(world, 60);
        var x = box.Position.X;

        for (var i = 0; i < 120; i++)
        {
            platform.Position += new Vector2(2, 0);
            Assert.Same(platform, world.Pick(new Vector2(-1000, 300), new Vector2(2000, 300), out var point));
            Near(new Vector2(platform.Position.X - 100, 300), point);
            world.Update(1);
        }

        Assert.True(box.Position.X - x >= 216, $"carried {box.Position.X - x} px of 240");
        var gap = box.Position.Y + 16 - (platform.Position.Y - 4);
        Assert.True(MathF.Abs(gap) <= 1, $"the box's bottom is {gap} px from the platform's top");
    }

    /// <summary>One scene, 240 updates under gravity 600: a stack of three boxes on a static ground, a static platform
    /// with a box on it moved 1 px right before every update (a pending sweep), a static post put 300 px away and back
    /// before every update (a pending jump), and a bar pinned to the world. With <paramref name="pick"/>, four picks
    /// cross the scene after the moves and before every update. Returns, for every update, every body's position, angle,
    /// velocity, spin, sleep flag and contact records in order, exactly.</summary>
    static List<string> PickScene(bool pick)
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, 600) };
        var bodies = new List<Body2D>
        {
            Box(world, 600, 20, 0, new Vector2(320, 410)),   // ground
            Box(world, 32, 32, 1, new Vector2(100, 384)),
            Box(world, 32, 32, 1, new Vector2(100, 350)),
            Box(world, 32, 32, 1, new Vector2(100, 316)),
            Box(world, 120, 8, 0, new Vector2(300, 300)),    // platform
            Box(world, 32, 32, 1, new Vector2(300, 280)),
            Box(world, 16, 16, 0, new Vector2(500, 200)),    // post
            world.CreateBox(64, 8, 1, new Vector2(0, 4)),     // bar
        };
        var (platform, post, bar) = (bodies[4], bodies[6], bodies[7]);
        bar.Position = new Vector2(400, 100);
        world.CreatePin(bar, null, new Vector2(400, 100));
        for (var i = 0; i < bodies.Count; i++) bodies[i].Handle = i + 1;

        var frames = new List<string>();
        for (var update = 0; update < 240; update++)
        {
            platform.Position += new Vector2(1, 0);
            post.Position = new Vector2(update % 2 == 0 ? 200 : 500, 200);
            if (pick)
            {
                world.Pick(new Vector2(-1000, 300), new Vector2(2000, 300), out _);
                world.Pick(new Vector2(-1000, 200), new Vector2(2000, 200), out _);
                world.Pick(new Vector2(100, -1000), new Vector2(100, 1000), out _);
                world.Pick(new Vector2(0, 0), new Vector2(640, 480), out _);
            }
            world.Update(1);
            var frame = new System.Text.StringBuilder();
            foreach (var body in bodies)
            {
                frame.Append($"{body.Handle}: {body.Position.X:R} {body.Position.Y:R} {body.Angle:R} {body.Velocity.X:R} ");
                frame.Append($"{body.Velocity.Y:R} {body.Spin:R} {body.Asleep} [");
                foreach (var record in body.Contacts)
                    frame.Append($"{record.Other.Handle} {record.Point.X:R} {record.Point.Y:R}; ");
                frame.Append("]\n");
            }
            frames.Add(frame.ToString());
        }
        return frames;
    }

    [Fact]
    public void Picks_change_nothing_the_world_does()
    {
        var without = PickScene(false);
        var with = PickScene(true);

        for (var update = 0; update < without.Count; update++)
            Assert.True(without[update] == with[update],
                $"update {update} differs:\nwithout picks:\n{without[update]}with picks:\n{with[update]}");
    }

    [Theory]
    [InlineData(float.NaN, 0f)]
    [InlineData(0f, float.PositiveInfinity)]
    public void A_pick_point_that_is_not_finite_is_refused(float x, float y)
    {
        var (world, _, _) = Boxes();

        Assert.Throws<ArgumentOutOfRangeException>(() => world.Pick(new Vector2(x, y), new Vector2(400, 100), out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.Pick(new Vector2(0, 100), new Vector2(x, y), out _));
    }

    [Fact]
    public void Pick_on_a_disposed_world_throws()
    {
        var (world, _, _) = Boxes();
        world.Dispose();

        Assert.Throws<ObjectDisposedException>(() => world.Pick(Vector2.Zero, new Vector2(400, 100), out _));
    }
}
