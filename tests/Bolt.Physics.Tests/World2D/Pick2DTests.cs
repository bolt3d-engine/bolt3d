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
