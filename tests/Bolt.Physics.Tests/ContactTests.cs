using System.Numerics;
using Bolt.Scene;
using Xunit.Abstractions;
using static Bolt.Physics.Tests.TestScene;

namespace Bolt.Physics.Tests;

/// <summary>Physics contacts reported through the entities' collision lists (<see cref="Entity.Collisions"/>), next to
/// Blitz's own.</summary>
public class ContactTests(ITestOutputHelper output)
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

    /// <summary>A 1 x 1 x 1 box of mass 3 whose bottom is 0.01 above the ground's top.</summary>
    static (Model Entity, EntityBody Body) BoxOnGround(World world, PhysicsWorld physics)
    {
        var box = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 0.51f, 0));
        return (box, physics.SetBody(box, 3));
    }

    [Fact]
    public void A_box_resting_on_the_ground_reports_one_collision_each_way()
    {
        var (world, physics) = Scene();
        var ground = Ground(world, physics);
        var (box, body) = BoxOnGround(world, physics);

        Run(world, 0.5f);

        Assert.False(body.Asleep);
        var c = Assert.Single(box.Collisions);
        output.WriteLine($"box: position {c.Position}, normal {c.Normal}, force {c.Force}");
        Assert.Same(ground, c.Entity);
        Assert.True(c.Normal.Y > 0.99f, $"normal {c.Normal}");
        Assert.Equal(0f, c.Position.Y, 0.02f);
        Assert.Equal(0f, c.Time);
        Assert.Null(c.Surface);
        Assert.Equal(0, c.Triangle);
        Assert.Equal(3 * G, c.Force, 0.15f * 3 * G);

        var d = Assert.Single(ground.Collisions);
        Assert.Same(box, d.Entity);
        Assert.True(d.Normal.Y < -0.99f, $"normal {d.Normal}");
        Assert.Equal(c.Position, d.Position);
        Assert.Equal(c.Force, d.Force);
    }

    [Theory] // box sizes giving 1, 4 and 8 solver substeps (PhysicsSettings.For)
    [InlineData(1f)]
    [InlineData(0.1f)]
    [InlineData(0.01f)]
    public void The_resting_force_is_the_weight_whatever_the_substeps(float size)
    {
        var (world, physics) = Scene();
        Ground(world, physics);
        var box = Cube(world, new Vector3(size, size, size), new Vector3(0, 0.51f * size, 0));
        var body = physics.SetBody(box, 3);

        Run(world, 0.5f);

        Assert.False(body.Asleep);
        var c = Assert.Single(box.Collisions);
        output.WriteLine($"size {size}: force {c.Force}");
        Assert.Equal(3 * G, c.Force, 0.15f * 3 * G);
    }

    [Fact]
    public void Nothing_is_reported_before_they_touch()
    {
        var (world, physics) = Scene();
        var ground = Ground(world, physics);
        var box = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 2.5f, 0));
        physics.SetBody(box, 3);

        // 2 units of fall take about 0.64 s; until just before it the box is near enough for a speculative contact
        for (var i = 0; i < 36; i++)
        {
            world.Update();
            Assert.True(box.GetY(true) > 0.55f, $"the box reached the ground early, at update {i}");
            Assert.Empty(box.Collisions);
            Assert.Empty(ground.Collisions);
        }
    }

    [Fact]
    public void A_hard_landing_reports_more_force_than_resting()
    {
        var (world, physics) = Scene();
        Ground(world, physics);
        var box = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 5.5f, 0));
        physics.SetBody(box, 3);

        float landing = 0;
        for (var i = 0; i < 120 && landing == 0; i++)
        {
            world.Update();
            if (box.Collisions.Count > 0) landing = box.Collisions[0].Force;
        }
        Assert.True(landing > 0, "the box never touched the ground");
        Run(world, 0.3f);   // settled, not yet asleep
        var resting = Assert.Single(box.Collisions).Force;

        output.WriteLine($"landing {landing}, resting {resting}");
        Assert.True(landing > 5 * resting, $"landing {landing}, resting {resting}");
    }

    [Fact]
    public void A_sleeping_pair_reports_nothing()
    {
        var (world, physics) = Scene();
        var ground = Ground(world, physics);
        var (box, body) = BoxOnGround(world, physics);

        Run(world, 3);

        Assert.True(body.Asleep, "the box did not fall asleep within 3 s");
        Assert.Empty(box.Collisions);
        Assert.Empty(ground.Collisions);
    }

    [Fact]
    public void Entity_Collided_finds_a_body_by_its_type()
    {
        var (world, physics) = Scene();
        Ground(world, physics);
        var (other, _) = BoxOnGround(world, physics);   // a dynamic body under the box: a two-body contact
        other.SetCollisionType(7);
        var box = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 1.52f, 0));
        physics.SetBody(box, 1);

        Run(world, 0.5f);

        Assert.Same(other, box.Collided(7));
        Assert.Null(box.Collided(8));
        var c = Assert.Single(box.Collisions);
        Assert.True(c.Normal.Y > 0.99f, $"normal {c.Normal}");
        Assert.Equal(1f, c.Position.Y, 0.02f);
        Assert.Equal(G, c.Force, 0.15f * G);
        var below = other.Collisions.Single(r => r.Entity == box);
        Assert.True(below.Normal.Y < -0.99f, $"normal {below.Normal}");
    }

    [Fact]
    public void Blitz_and_physics_records_share_one_list()
    {
        var (world, physics) = Scene();
        var ground = Ground(world, physics);
        ground.SetCollisionType(2);
        var (box, _) = BoxOnGround(world, physics);
        var probe = world.CreatePivot();
        probe.SetCollisionType(1);
        probe.SetRadius(0.5f);
        world.Collisions(1, 2, 2, 1);
        Run(world, 0.5f);

        probe.SetPosition(10, 2, 0);
        probe.Reset();
        probe.SetPosition(10, 0.2f, 0);   // down into the ground's top
        world.Update();

        Assert.Equal(2, ground.Collisions.Count);
        var blitz = ground.Collisions[0];
        Assert.Same(probe, blitz.Entity);
        Assert.Equal(0f, blitz.Force);
        Assert.NotNull(blitz.Surface);
        var contact = ground.Collisions[1];
        Assert.Same(box, contact.Entity);
        Assert.True(contact.Force > 0);
    }

    [Fact]
    public void Hiding_an_entity_clears_its_physics_records_but_not_Blitz_ones()
    {
        var (world, physics) = Scene();
        var ground = Ground(world, physics);
        ground.SetCollisionType(2);
        var (box, _) = BoxOnGround(world, physics);
        box.SetCollisionType(1);
        box.SetRadius(0.5f);
        var probe = world.CreatePivot();
        probe.SetCollisionType(3);
        probe.SetRadius(0.25f);
        world.Collisions(3, 1, 1, 1);
        Run(world, 0.5f);

        probe.SetPosition(0, 3, 0);
        probe.Reset();
        probe.SetPosition(0, 0.5f, 0);   // into the box, which is a Blitz destination for it
        world.Update();
        Assert.Equal(2, box.Collisions.Count);   // the probe's, then the ground's contact
        var blitz = box.Collisions[0];
        Assert.Same(probe, blitz.Entity);

        box.Hidden = true;
        probe.SetPosition(20, 3, 0);
        world.Update();

        Assert.Equal([blitz], box.Collisions);
    }
}
