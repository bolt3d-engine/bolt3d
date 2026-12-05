using System.Numerics;
using static Bolt.Physics.Tests.World2D.Scene2D;

namespace Bolt.Physics.Tests.World2D;

/// <summary>Pins with limits, welds and springs of 2D bodies: gravity (0, 600) unless a test says otherwise; the bar is
/// a box of 64 by 8 and mass 1 whose origin is the middle of its left end, (0, 4).</summary>
public class Joints2DTests
{
    static readonly Vector2 Down = new(0, 600);

    static PhysicsWorld2D World(bool gravity = true) => new() { Gravity = gravity ? Down : Vector2.Zero };

    static Body2D Bar(PhysicsWorld2D world, Vector2 position, float angle = 0)
    {
        var bar = world.CreateBox(64, 8, 1, new Vector2(0, 4));
        bar.Position = position;
        bar.Angle = angle;
        return bar;
    }

    // ------------------------------------------------------------ pins

    [Fact]
    public void A_bar_pinned_at_its_end_to_the_world_swings_down_clockwise()
    {
        var world = World();
        var bar = Bar(world, new Vector2(100, 100));
        var pin = world.CreatePin(bar, null, new Vector2(100, 100));

        Run(world, 60);

        Assert.Equal(BodyJointKind.Pin, pin.Kind);
        Assert.Same(bar, pin.Body1);
        Assert.Null(pin.Body2);
        Assert.True(bar.Angle > 45, $"bar at {bar.Angle} degrees after 1 s");
        Assert.True(pin.Angle > 45, $"pin at {pin.Angle} degrees after 1 s");
        Assert.True(Vector2.Distance(bar.Position, new Vector2(100, 100)) <= 1, $"pinned end at {bar.Position}");
    }

    [Theory]
    [InlineData(0f, 30f, -1f, 33f)]
    [InlineData(-30f, 0f, -1f, 1f)]
    public void Pin_limits_hold(float min, float max, float low, float high)
    {
        var world = World();
        var bar = Bar(world, new Vector2(100, 100));
        var pin = world.CreatePin(bar, null, new Vector2(100, 100));
        pin.SetLimits(min, max);

        for (var update = 1; update <= 600; update++)
        {
            world.Update(1);
            Assert.True(bar.Angle >= low && bar.Angle <= high, $"bar at {bar.Angle} degrees in update {update}");
        }
    }

    [Fact]
    public void Limits_count_from_the_angle_when_pinned()
    {
        var world = World();
        var bar = Bar(world, new Vector2(100, 100), 45);
        var pin = world.CreatePin(bar, null, new Vector2(100, 100));
        pin.SetLimits(0, 30);

        var (least, most) = (float.MaxValue, float.MinValue);
        for (var update = 1; update <= 600; update++)
        {
            world.Update(1);
            Assert.True(bar.Angle >= 44 && bar.Angle <= 77, $"bar at {bar.Angle} degrees in update {update}");
            (least, most) = (MathF.Min(least, bar.Angle), MathF.Max(most, bar.Angle));
        }
        Assert.True(most > 70, $"the bar turned only to {most} degrees, not down to its limit");
    }

    [Fact]
    public void Equal_limits_lock_the_pin()
    {
        var world = World();
        var bar = Bar(world, new Vector2(100, 100));
        var pin = world.CreatePin(bar, null, new Vector2(100, 100));
        pin.SetLimits(0, 0);

        for (var update = 1; update <= 600; update++)
        {
            world.Update(1);
            Assert.True(MathF.Abs(bar.Angle) <= 1, $"bar at {bar.Angle} degrees in update {update}");
        }
    }

    [Fact]
    public void A_bar_rests_on_its_limit()
    {
        var world = World();
        var bar = Bar(world, new Vector2(100, 100));
        var pin = world.CreatePin(bar, null, new Vector2(100, 100));
        pin.SetLimits(0, 30);

        Run(world, 600);

        Assert.True(bar.Angle >= 28 && bar.Angle <= 30.5f, $"bar rests at {bar.Angle} degrees");
    }

    [Fact]
    public void Wider_limits_wake_a_bar_asleep_on_its_limit()
    {
        var world = World();
        var bar = Bar(world, new Vector2(100, 100));
        var pin = world.CreatePin(bar, null, new Vector2(100, 100));
        pin.SetLimits(0, 30);
        Run(world, 300);
        Assert.True(bar.Asleep, $"the bar on its limit is awake at {bar.Angle} degrees");

        pin.SetLimits(0, 90);

        Assert.False(bar.Asleep);
        Run(world, 120);
        Assert.True(bar.Angle > 60, $"the bar turned only to {bar.Angle} degrees with limits 0 to 90");
    }

    [Fact]
    public void A_narrow_range_still_swings()
    {
        var world = World();
        var bar = Bar(world, new Vector2(100, 100));
        var pin = world.CreatePin(bar, null, new Vector2(100, 100));
        pin.SetLimits(0, 5);

        var most = float.MinValue;
        for (var update = 1; update <= 600; update++)
        {
            world.Update(1);
            most = MathF.Max(most, bar.Angle);
        }

        Assert.True(most >= 4, $"the bar turned only to {most} degrees of 5");
    }

    [Fact]
    public void A_bar_rests_on_a_limit_of_10()
    {
        var world = World();
        var bar = Bar(world, new Vector2(100, 100));
        var pin = world.CreatePin(bar, null, new Vector2(100, 100));
        pin.SetLimits(0, 10);

        Run(world, 600);

        Assert.True(bar.Angle >= 8 && bar.Angle <= 10.5f, $"bar rests at {bar.Angle} degrees");
    }

    [Fact]
    public void Joined_bodies_do_not_collide()
    {
        var world = World(gravity: false);
        var a = Box(world, 32, 32, 1, new Vector2(100, 100));
        var b = Box(world, 32, 32, 1, new Vector2(110, 100));
        world.CreatePin(a, b, new Vector2(105, 100));

        Run(world, 60);

        Assert.True(a.Velocity.Length() < 1, $"a moves at {a.Velocity}");
        Assert.True(b.Velocity.Length() < 1, $"b moves at {b.Velocity}");
    }

    [Fact]
    public void A_pin_to_a_static_just_put_somewhere_holds_where_it_reads()
    {
        var world = World();
        var post = Box(world, 16, 16, 0, new Vector2(100, 100));   // put there; Aether has it at (0, 0) until the update
        var bar = Bar(world, new Vector2(100, 100));
        world.CreatePin(bar, post, new Vector2(100, 100));

        Run(world, 60);

        Assert.True(Vector2.Distance(bar.Position, new Vector2(100, 100)) <= 1, $"pinned end at {bar.Position}");
    }

    [Fact]
    public void A_pin_to_a_moved_static_survives_the_sweep()
    {
        var world = World();
        var post = Box(world, 16, 16, 0, new Vector2(100, 100));
        var bar = Bar(world, new Vector2(100, 100));
        var pin = world.CreatePin(bar, post, new Vector2(100, 100));
        Run(world, 30);

        post.Position = new Vector2(110, 100);   // swept as an Aether kinematic body in the next update
        world.Update(1);
        Assert.True(post.Kinematic);
        Run(world, 60);                           // an Aether static body again from the update after

        Assert.False(post.Kinematic);
        Assert.False(pin.IsRemoved);
        Assert.Same(pin, Assert.Single(post.Joints));
        Assert.NotNull(post.Native.JointList);
        Assert.True(Vector2.Distance(bar.Position, new Vector2(110, 100)) <= 1, $"pinned end at {bar.Position}");
    }

    // ------------------------------------------------------------ welds

    [Fact]
    public void A_weld_keeps_distance_and_angle()
    {
        var world = World();
        Ground(world, 400);
        var a = Box(world, 32, 32, 1, new Vector2(100, 300));
        var b = Box(world, 32, 32, 1, new Vector2(116, 284));
        var weld = world.CreateWeld(a, b);
        var distance = Vector2.Distance(a.Position, b.Position);

        Run(world, 300);

        Assert.Equal(BodyJointKind.Weld, weld.Kind);
        Assert.Equal(0, weld.Angle);
        Assert.True(a.Position.Y > 340, $"the welded pair did not fall: a at {a.Position}");
        Assert.True(MathF.Abs(Vector2.Distance(a.Position, b.Position) - distance) <= 0.5f,
            $"centres {Vector2.Distance(a.Position, b.Position)} apart, {distance} when welded");
        var turn = b.Angle - a.Angle;
        turn -= 360 * MathF.Floor((turn + 180) / 360);
        Assert.True(MathF.Abs(turn) <= 0.5f, $"b turned {turn} degrees relative to a");
    }

    // ------------------------------------------------------------ springs

    static (PhysicsWorld2D World, Body2D Anchor, Body2D Box) SpringScene(float frequency, float damping)
    {
        var world = World(gravity: false);
        var anchor = Box(world, 32, 32, 0, new Vector2(100, 100));
        var box = Box(world, 32, 32, 1, new Vector2(196, 100));
        world.CreateSpring(box, anchor, 64, frequency, damping);
        return (world, anchor, box);
    }

    [Fact]
    public void A_spring_oscillates_at_its_frequency()
    {
        var (world, _, box) = SpringScene(1, 0);

        var speeds = new List<float>();
        for (var update = 0; update < 180; update++)
        {
            world.Update(1);
            speeds.Add(box.Velocity.X);
        }
        var minima = new List<int>();
        for (var i = 1; i < speeds.Count - 1; i++)
            if (speeds[i] < speeds[i - 1] && speeds[i] <= speeds[i + 1]) minima.Add(i);

        Assert.True(minima.Count >= 2, $"velocity minima at updates {string.Join(", ", minima)}");
        Assert.True(Math.Abs(minima[1] - minima[0] - 60) <= 2,
            $"velocity minima at updates {string.Join(", ", minima)}, not 60 apart");
    }

    [Fact]
    public void A_damped_spring_settles_at_its_length()
    {
        var (world, anchor, box) = SpringScene(1, 1);

        Run(world, 300);

        var distance = Vector2.Distance(anchor.Position, box.Position);
        Assert.True(MathF.Abs(distance - 64) <= 1, $"centres {distance} apart");
    }

    [Fact]
    public void A_spring_of_frequency_0_is_rigid()
    {
        var world = World();
        var anchor = Box(world, 32, 32, 0, new Vector2(100, 100));
        var ball = world.CreateCircle(8, 1, Vector2.Zero);
        ball.Position = new Vector2(100, 164);
        var spring = world.CreateSpring(ball, anchor, 64, 0, 0);
        ball.Velocity = new Vector2(100, 0);

        for (var update = 1; update <= 300; update++)
        {
            world.Update(1);
            var distance = Vector2.Distance(anchor.Position, ball.Position);
            Assert.True(MathF.Abs(distance - 64) <= 0.5f, $"centres {distance} apart in update {update}");
        }
        Assert.Equal(BodyJointKind.Spring, spring.Kind);
        Assert.Same(anchor, spring.Body2);
    }

    [Theory]
    [InlineData(1e19f, 0f)]
    [InlineData(1e30f, 0f)]
    [InlineData(1f, 1e30f)]
    [InlineData(1e30f, 1e30f)]
    [InlineData(30f, float.MaxValue)]
    public void A_huge_spring_stays_finite(float frequency, float damping)
    {
        var (world, _, box) = SpringScene(frequency, damping);

        Run(world, 60);

        Assert.True(float.IsFinite(box.Position.X) && float.IsFinite(box.Position.Y), $"box at {box.Position}");
        Assert.True(float.IsFinite(box.Velocity.X) && float.IsFinite(box.Velocity.Y), $"box moves at {box.Velocity}");
    }

    [Fact]
    public void A_spring_above_30_Hz_is_a_spring_of_30_Hz()
    {
        var (huge, _, a) = SpringScene(1e30f, 0);
        var (thirty, _, b) = SpringScene(30, 0);

        Run(huge, 60);
        Run(thirty, 60);

        Assert.Equal(b.Position, a.Position);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    public void A_spring_of_a_huge_length_is_refused(float frequency)
    {
        var world = World(gravity: false);
        var anchor = Box(world, 32, 32, 0, new Vector2(100, 100));
        var box = Box(world, 32, 32, 1, new Vector2(196, 100));

        // 1e30 pixels is beyond the largest size (its square in units overflows): nothing reaches Aether
        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreateSpring(box, anchor, 1e30f, frequency, 1));
        Run(world, 60);

        Assert.Empty(box.Joints);
        Assert.True(float.IsFinite(box.Position.X) && float.IsFinite(box.Position.Y), $"box at {box.Position}");
        Assert.True(float.IsFinite(box.Velocity.X) && float.IsFinite(box.Velocity.Y), $"box moves at {box.Velocity}");
    }

    // ------------------------------------------------------------ removal

    [Fact]
    public void Removing_a_body_removes_its_joints()
    {
        var world = World();
        var box = Box(world, 32, 32, 1, new Vector2(100, 100));
        var bar = Bar(world, new Vector2(100, 100));
        var pin = world.CreatePin(bar, box, new Vector2(100, 100));
        Assert.Same(pin, Assert.Single(bar.Joints));
        Assert.Same(pin, Assert.Single(box.Joints));

        var removed = world.RemoveBody(box);

        Assert.Same(pin, Assert.Single(removed));
        Assert.True(pin.IsRemoved);
        Assert.Empty(bar.Joints);
        Assert.Empty(box.Joints);
        world.RemoveJoint(pin);   // a removed joint: nothing
        Run(world, 10);
    }

    [Fact]
    public void Removing_a_joint_lets_the_body_go()
    {
        var world = World();
        var bar = Bar(world, new Vector2(100, 100));
        var pin = world.CreatePin(bar, null, new Vector2(100, 100));
        pin.SetLimits(0, 30);
        Run(world, 300);
        Assert.True(bar.Asleep, $"the bar on its limit is awake at {bar.Angle} degrees");
        var before = bar.Position.Y;

        world.RemoveJoint(pin);
        Run(world, 60);

        Assert.True(pin.IsRemoved);
        Assert.Empty(bar.Joints);
        Assert.True(bar.Position.Y - before > 50, $"the bar fell {bar.Position.Y - before} px in 1 s");
        world.RemoveJoint(pin);   // a removed joint: nothing
    }

    [Fact]
    public void Removing_the_world_removes_every_joint()
    {
        var world = World();
        var bar = Bar(world, new Vector2(100, 100));
        var pin = world.CreatePin(bar, null, new Vector2(100, 100));

        world.Dispose();

        Assert.True(pin.IsRemoved);
        Assert.Empty(bar.Joints);
    }

    // ------------------------------------------------------------ errors

    [Fact]
    public void Joint_errors()
    {
        var world = World();
        var a = Box(world, 32, 32, 1, new Vector2(100, 100));
        var b = Box(world, 32, 32, 1, new Vector2(200, 100));
        var s1 = Box(world, 32, 32, 0, new Vector2(300, 100));
        var s2 = Box(world, 32, 32, 0, new Vector2(400, 100));
        var gone = Box(world, 32, 32, 1, new Vector2(500, 100));
        world.RemoveBody(gone);

        Assert.Equal("a joint needs two different bodies",
            Assert.Throws<ArgumentException>(() => world.CreatePin(a, a, Vector2.Zero)).Message);
        Assert.Equal("a joint needs two different bodies",
            Assert.Throws<ArgumentException>(() => world.CreateWeld(a, a)).Message);
        Assert.Equal("a joint needs two different bodies",
            Assert.Throws<ArgumentException>(() => world.CreateSpring(a, a, 64, 1, 0)).Message);
        Assert.Equal("a joint needs a body with mass above 0",
            Assert.Throws<InvalidOperationException>(() => world.CreatePin(s1, s2, Vector2.Zero)).Message);
        Assert.Equal("a joint needs a body with mass above 0",
            Assert.Throws<InvalidOperationException>(() => world.CreateWeld(s1, null)).Message);
        Assert.Equal("a joint needs a body with mass above 0",
            Assert.Throws<InvalidOperationException>(() => world.CreateSpring(s1, s2, 64, 1, 0)).Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreateSpring(a, b, 0, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreateSpring(a, b, float.NaN, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreateSpring(a, b, 64, -1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreateSpring(a, b, 64, float.PositiveInfinity, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreateSpring(a, b, 64, 1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreateSpring(a, b, 64, 1, float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.CreatePin(a, b, new Vector2(float.NaN, 0)));
        Assert.Throws<ArgumentException>(() => world.CreatePin(gone, a, Vector2.Zero));
        Assert.Throws<ArgumentException>(() => world.CreateWeld(a, gone));
        Assert.Throws<ArgumentException>(() => world.CreateSpring(a, gone, 64, 1, 0));

        var weld = world.CreateWeld(a, b);
        Assert.Equal("only a pin has limits",
            Assert.Throws<InvalidOperationException>(() => weld.SetLimits(0, 30)).Message);
        var pin = world.CreatePin(a, s1, new Vector2(300, 100));
        Assert.Equal("min must not be above max",
            Assert.Throws<ArgumentException>(() => pin.SetLimits(30, 0)).Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => pin.SetLimits(float.NaN, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => pin.SetLimits(0, float.PositiveInfinity));
        Assert.Equal(2, a.Joints.Count);   // nothing refused was made
        Assert.Empty(s2.Joints);
    }
}
