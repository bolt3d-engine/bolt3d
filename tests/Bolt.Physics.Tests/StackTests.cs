using System.Numerics;
using Bolt.Scene;
using static Bolt.Physics.Tests.TestScene;

namespace Bolt.Physics.Tests;

/// <summary>The physics trial's stack (spikes/physics-trial) as a regression: a static cube 20 x 1 x 20 sides as the
/// ground, ten cubes of side s above it with gaps of 0.01 s, ten seconds.</summary>
public class StackTests
{
    const int Count = 10;
    const float Gap = 0.01f;

    /// <summary>The stack after ten seconds, every box given <paramref name="bounce"/>.</summary>
    internal static (PhysicsWorld Physics, Model[] Boxes) Stack(float s, float g, float bounce = 0)
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        physics.Gravity = new Vector3(0, -g, 0);
        physics.SetBody(Cube(world, new Vector3(20 * s, s, 20 * s), new Vector3(0, -0.5f * s, 0)), 0);
        var boxes = new Model[Count];
        for (var i = 0; i < Count; i++)
        {
            boxes[i] = Cube(world, new Vector3(s, s, s), new Vector3(0, s * (0.5f + i * (1 + Gap) + Gap), 0));
            physics.SetBody(boxes[i], 1).Bounce = bounce;
        }
        Run(world, 10);
        return (physics, boxes);
    }

    internal static void AssertStands(float s, PhysicsWorld physics, Model[] boxes)
    {
        var top = boxes[^1].GetY(true);
        Assert.True(MathF.Abs(top - s * (Count - 0.5f)) < 0.5f * s, $"top box at {top}, ideal {s * (Count - 0.5f)}");
        var below = -0.5f * s;   // the ground's centre
        foreach (var box in boxes)
        {
            var p = box.GetPosition(true);
            var sideways = new Vector2(p.X, p.Z).Length();
            Assert.True(sideways < 0.25f * s, $"a box moved {sideways} sideways");
            var overlap = s - (p.Y - below);
            Assert.True(overlap <= 0.01f * s, $"neighbours overlap by {overlap}");
            below = p.Y;
            Assert.True(physics.IsAsleep(physics.BodyOf(box)!), "a box is still awake");
        }
    }

    [Theory]
    [InlineData(1f, 9.81f)]
    [InlineData(100f, 981f)]
    [InlineData(100f, 9.81f)]
    public void A_stack_of_10_stands_and_sleeps(float s, float g)
    {
        var (physics, boxes) = Stack(s, g);

        AssertStands(s, physics, boxes);
    }

    [Fact]
    public void A_small_stack_under_strong_gravity_gets_substeps_and_stands()
    {
        var (physics, boxes) = Stack(1, 98.1f);

        AssertStands(1, physics, boxes);
    }

    [Fact]
    public void Two_runs_give_identical_positions()
    {
        var (_, first) = Stack(1, 9.81f);
        var (_, second) = Stack(1, 9.81f);

        for (var i = 0; i < Count; i++)
        {
            Assert.Equal(first[i].GetPosition(true), second[i].GetPosition(true));
            Assert.Equal(first[i].WorldMatrix, second[i].WorldMatrix);
        }
    }
}
