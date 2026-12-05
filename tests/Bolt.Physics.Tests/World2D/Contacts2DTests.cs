using System.Numerics;
using static Bolt.Physics.Tests.World2D.Scene2D;

namespace Bolt.Physics.Tests.World2D;

/// <summary>The contact records of 2D bodies: gravity (0, 600), a ground line at y 400, a box of 32 and mass 1 dropped
/// from y 350.</summary>
public class Contacts2DTests
{
    const float Floor = 400;

    static (PhysicsWorld2D World, Body2D Ground, Body2D Box) Drop()
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, 600) };
        var ground = Ground(world, Floor);
        var box = Box(world, 32, 32, 1, new Vector2(100, 350));
        return (world, ground, box);
    }

    [Fact]
    public void A_landed_box_and_the_ground_report_each_other()
    {
        var (world, ground, box) = Drop();

        Run(world, 20);

        Assert.False(box.Asleep);
        var record = Assert.Single(box.Contacts);
        Assert.Same(ground, record.Other);
        Assert.True(MathF.Abs(record.Point.Y - Floor) <= 1, $"contact point at y {record.Point.Y}");
        Assert.True(MathF.Abs(record.Point.X - box.Position.X) <= 16,
            $"contact point at x {record.Point.X}, box at {box.Position.X}");
        var other = Assert.Single(ground.Contacts);
        Assert.Same(box, other.Other);
        Assert.Equal(record.Point, other.Point);
    }

    [Fact]
    public void Nothing_is_reported_before_they_touch()
    {
        var (world, ground, box) = Drop();

        for (var update = 1; update <= 5; update++)
        {
            world.Update(1);
            Assert.Empty(box.Contacts);
            Assert.Empty(ground.Contacts);
        }
    }

    [Fact]
    public void A_sleeping_pair_reports_nothing()
    {
        var (world, ground, box) = Drop();

        Run(world, 300);

        Assert.True(box.Asleep);
        Assert.True(ground.IsStatic);
        Assert.Empty(box.Contacts);
        Assert.Empty(ground.Contacts);
    }

    [Fact]
    public void A_touch_inside_a_long_update_is_reported()
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, 600) };
        var ground = Ground(world, Floor);
        var ball = world.CreateCircle(16, 1, Vector2.Zero);
        ball.Bounce = 1;
        ball.Position = new Vector2(100, 300);

        var reportedInTheAir = false;
        for (var update = 0; update < 60 && !reportedInTheAir; update++)
        {
            world.Update(10);
            var bottom = ball.Position.Y + 16;
            if (ball.Contacts.Any(c => c.Other == ground) && bottom < Floor - 1) reportedInTheAir = true;
        }

        Assert.True(reportedInTheAir, "no update reported the ground while the ball was in the air at its end");
    }

    [Fact]
    public void One_record_per_pair_per_update()
    {
        var (world, ground, box) = Drop();
        Run(world, 25);

        Assert.False(box.Asleep);
        var edge = box.Native.ContactList;
        while (edge is not null && !edge.Contact.IsTouching) edge = edge.Next;
        Assert.NotNull(edge);
        Assert.Equal(2, edge.Contact.Manifold.PointCount);
        Assert.Single(box.Contacts);
        Assert.Single(ground.Contacts);
    }

    [Fact]
    public void Removing_a_body_takes_its_records_from_the_others()
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, 600) };
        var ground = Ground(world, Floor);
        var lower = Box(world, 32, 32, 1, new Vector2(100, Floor - 16.5f));
        var upper = Box(world, 32, 32, 1, new Vector2(100, Floor - 49));
        Run(world, 20);
        Assert.Contains(upper.Contacts, c => c.Other == lower);

        world.RemoveBody(lower);

        Assert.DoesNotContain(upper.Contacts, c => c.Other == lower);
        Assert.DoesNotContain(ground.Contacts, c => c.Other == lower);
        Assert.Empty(lower.Contacts);
        Assert.Null(lower.Native.Tag);
        var landed = false;
        for (var update = 0; update < 60 && !landed; update++)
        {
            world.Update(1);
            Assert.DoesNotContain(upper.Contacts, c => c.Other == lower);
            Assert.DoesNotContain(ground.Contacts, c => c.Other == lower);
            landed = upper.Contacts.Any(c => c.Other == ground);
        }
        Assert.True(landed, "the upper box never reported the ground");
    }

    [Fact]
    public void An_update_with_no_step_keeps_the_records()
    {
        var (world, ground, box) = Drop();
        Run(world, 20);
        var before = box.Contacts.ToArray();
        Assert.NotEmpty(before);

        world.Update(0);

        Assert.Equal(before, box.Contacts);
        Assert.Single(ground.Contacts);
    }

    [Fact]
    public void Disposing_the_world_leaves_no_records()
    {
        var (world, ground, box) = Drop();
        Run(world, 20);
        Assert.NotEmpty(box.Contacts);

        world.Dispose();

        Assert.Empty(box.Contacts);
        Assert.Empty(ground.Contacts);
    }
}
