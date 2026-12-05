using System.Numerics;
using static Bolt.Physics.Tests.World2D.Scene2D;

namespace Bolt.Physics.Tests.World2D;

/// <summary>The physics trial's 2D stack (spikes/physics-trial, AetherTrial) as a regression, in pixels at the default
/// 32 pixels per unit: a ground line at y 0, ten boxes of side s above it with gaps of 0.01 s, gravity down.</summary>
public class Stack2DTests
{
    const int Count = 10;
    const float Gap = 0.01f;

    /// <summary>The world and its ten boxes, bottom first, before any update.</summary>
    static (PhysicsWorld2D World, Body2D[] Boxes) Stack(float s, float g)
    {
        var world = new PhysicsWorld2D { Gravity = new Vector2(0, g) };
        Ground(world, 0);
        var boxes = new Body2D[Count];
        for (var i = 0; i < Count; i++)
            boxes[i] = Box(world, s, s, 1, new Vector2(0, -s * (0.5f + i * (1 + Gap) + Gap)));
        return (world, boxes);
    }

    [Theory]
    [InlineData(32f, 313.9f)]
    [InlineData(128f, 1255.7f)]
    public void A_stack_of_10_stands_and_sleeps(float s, float g)
    {
        var (world, boxes) = Stack(s, g);

        var firstAllAsleep = -1;
        for (var update = 1; update <= 600; update++)
        {
            world.Update(1);
            if (firstAllAsleep < 0 && boxes.All(b => b.Asleep)) firstAllAsleep = update;
        }

        var top = boxes[^1].Position.Y;
        var ideal = -s * (Count - 0.5f);
        Assert.True(MathF.Abs(top - ideal) < 0.5f * s, $"top box at {top}, ideal {ideal}");
        var below = 0.5f * s;   // the centre of a box of side s just under the ground line
        foreach (var box in boxes)
        {
            var p = box.Position;
            Assert.True(MathF.Abs(p.X) < 0.25f * s, $"a box moved {p.X} sideways");
            var overlap = s - (below - p.Y);
            Assert.True(overlap <= 0.01f * s, $"neighbours overlap by {overlap}");
            below = p.Y;
            Assert.True(box.Asleep, "a box is still awake");
        }
        Assert.True(firstAllAsleep is > 0 and < 300, $"all asleep first at update {firstAllAsleep}");
    }

    [Fact]
    public void Two_runs_give_identical_positions()
    {
        var (firstWorld, first) = Stack(32, 313.9f);
        var (secondWorld, second) = Stack(32, 313.9f);
        Run(firstWorld, 30);
        Run(secondWorld, 30);

        for (var i = 0; i < Count; i++)
        {
            Assert.Equal(first[i].Position.X, second[i].Position.X);
            Assert.Equal(first[i].Position.Y, second[i].Position.Y);
            Assert.Equal(first[i].Angle, second[i].Angle);
        }
    }
}
