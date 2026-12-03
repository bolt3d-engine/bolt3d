using System.Numerics;
using Bolt.Scene;

namespace Bolt.Physics.Tests;

public class PhysicsWorldTests
{
    [Fact]
    public void For_returns_the_same_object_and_Find_is_null_before()
    {
        var world = new World();

        Assert.Null(PhysicsWorld.Find(world));
        var physics = PhysicsWorld.For(world);

        Assert.Same(physics, PhysicsWorld.For(world));
        Assert.Same(physics, PhysicsWorld.Find(world));
    }

    [Fact]
    public void Gravity_starts_at_zero_and_Rate_at_60()
    {
        var physics = PhysicsWorld.For(new World());

        Assert.Equal(Vector3.Zero, physics.Gravity);
        Assert.Equal(60f, physics.Rate);
        Assert.Equal(0, physics.BodyCount);
    }

    [Fact]
    public void Gravity_can_be_set_but_not_to_a_non_finite_value()
    {
        var physics = PhysicsWorld.For(new World());

        physics.Gravity = new Vector3(0, -9.81f, 0);

        Assert.Equal(new Vector3(0, -9.81f, 0), physics.Gravity);
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.Gravity = new Vector3(0, float.NaN, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.Gravity = new Vector3(float.PositiveInfinity, 0, 0));
        Assert.Equal(new Vector3(0, -9.81f, 0), physics.Gravity);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    public void Rate_must_be_positive(float rate)
    {
        var physics = PhysicsWorld.For(new World());

        Assert.Throws<ArgumentOutOfRangeException>(() => physics.Rate = rate);
        Assert.Equal(60f, physics.Rate);
    }

    [Fact]
    public void Dispose_detaches()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        physics.Gravity = new Vector3(0, -10, 0);

        physics.Dispose();

        Assert.Null(PhysicsWorld.Find(world));
        world.Update();
        var fresh = PhysicsWorld.For(world);
        Assert.NotSame(physics, fresh);
        Assert.Equal(Vector3.Zero, fresh.Gravity);
    }

    [Fact]
    public void A_world_without_bodies_takes_no_steps()
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);

        world.Update();

        Assert.Equal(0, physics.StepsTaken);
    }
}
