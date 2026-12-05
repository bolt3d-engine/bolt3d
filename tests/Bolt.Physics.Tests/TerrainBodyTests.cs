using System.Numerics;
using Bolt.Scene;
using static Bolt.Physics.Tests.ShapeScene;
using static Bolt.Physics.Tests.TestScene;

namespace Bolt.Physics.Tests;

/// <summary>Bodies of terrains: static meshes of the height grid (shapes 0 and 2), rebuilt after
/// <see cref="Terrain.SetHeight"/>, or a hull of its grid points (shape 5).</summary>
public class TerrainBodyTests
{
    const float G = 9.81f;

    /// <summary>A height of 0.5 as a terrain stores it (127 / 255).</summary>
    const float Half = 127f / 255f;

    static (World World, PhysicsWorld Physics) Scene(float gravity = 0)
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        physics.Gravity = new Vector3(0, -gravity, 0);
        return (world, physics);
    }

    /// <summary>A 32 x 32 terrain with every height <paramref name="height"/>, scaled (1, 4, 1) and moved to
    /// (-16, 0, -16), as a static body.</summary>
    static Terrain Plateau(World world, PhysicsWorld physics, float height)
    {
        var terrain = Terrain(world, 32, height);
        terrain.SetScale(1, 4, 1);
        terrain.SetPosition(-16, 0, -16);
        physics.SetBody(terrain, 0);
        return terrain;
    }

    /// <summary>A ball of diameter 1 at (0, <paramref name="y"/>, 0) moving along Y at <paramref name="speed"/>, for
    /// <paramref name="seconds"/>; its body.</summary>
    static EntityBody Ball(World world, PhysicsWorld physics, float y, float speed, float seconds)
    {
        var ball = Sphere(world, 1, new Vector3(0, y, 0));
        var body = physics.SetBody(ball, 1);
        body.Velocity = new Vector3(0, speed, 0);
        Run(world, seconds);
        return body;
    }

    /// <summary>A ball that rests on the plateau of height 0.5: centre within 0.02 of 4 x 0.498039 + 0.5, asleep.</summary>
    static void AssertRestsOnPlateau(EntityBody ball)
    {
        Assert.Equal(4 * Half + 0.5f, ball.Entity.GetY(true), 0.02f);
        Assert.True(ball.Asleep, $"the ball at {ball.Entity.GetY(true)} did not come to rest");
    }

    [Fact]
    public void A_terrain_body_is_the_drawn_grid()
    {
        var (world, physics) = Scene();
        var terrain = world.CreateTerrain(4);
        for (var z = 0; z < 4; z++)
            for (var x = 0; x < 4; x++)
                terrain.SetHeight(x, z, x * z % 3 / 3f);
        terrain.SetScale(2, 3, 2);
        terrain.SetPosition(5, 1, -2);
        terrain.SetRotation(0, 30, 0);

        var body = physics.SetBody(terrain, 0);

        Assert.Equal(BodyShape.Polygons, body.Shape);
        Assert.Equal(32, body.TriangleCount);
        var expected = new List<(Vector3 A, Vector3 B, Vector3 C)>();
        var m = terrain.WorldMatrix;
        var vertices = new Vertex3D[terrain.ChunkVertexCount];
        var indices = new uint[terrain.ChunkTriangleCount * 3];
        for (var cz = 0; cz < terrain.ChunksPerSide; cz++)
            for (var cx = 0; cx < terrain.ChunksPerSide; cx++)
            {
                terrain.BuildChunk(cx, cz, vertices, indices);
                for (var k = 0; k < indices.Length; k += 3)
                    expected.Add((Vector3.Transform(vertices[indices[k]].Position, m),
                        Vector3.Transform(vertices[indices[k + 2]].Position, m),
                        Vector3.Transform(vertices[indices[k + 1]].Position, m)));
            }
        var actual = physics.WorldTriangles(body);
        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            Assert.True(Vector3.Distance(expected[i].A, actual[i].A) <= 1e-4f, $"triangle {i}: {actual[i]} is not {expected[i]}");
            Assert.True(Vector3.Distance(expected[i].B, actual[i].B) <= 1e-4f, $"triangle {i}: {actual[i]} is not {expected[i]}");
            Assert.True(Vector3.Distance(expected[i].C, actual[i].C) <= 1e-4f, $"triangle {i}: {actual[i]} is not {expected[i]}");
        }
    }

    [Fact]
    public void A_ball_lands_on_a_terrain_and_a_ball_from_below_passes()
    {
        var (above, abovePhysics) = Scene(G);
        Plateau(above, abovePhysics, 0.5f);   // top at 1.99216
        AssertRestsOnPlateau(Ball(above, abovePhysics, 6, 0, 3));

        var (below, belowPhysics) = Scene();
        Plateau(below, belowPhysics, 0.5f);
        var y = Ball(below, belowPhysics, -3, 5, 1.5f).Entity.GetY(true);
        Assert.True(y > 3, $"the ball from below stopped at {y}");
    }

    [Fact]
    public void ModifyTerrain_after_EntityBody_is_followed_at_the_next_update()
    {
        var (world, physics) = Scene(G);
        var terrain = Plateau(world, physics, 0);

        for (var z = 0; z <= 32; z++)
            for (var x = 0; x <= 32; x++)
                terrain.SetHeight(x, z, 0.5f);

        AssertRestsOnPlateau(Ball(world, physics, 6, 0, 3));
    }

    [Fact]
    public void Several_ModifyTerrain_calls_rebuild_once()
    {
        var (world, physics) = Scene();
        var terrain = Plateau(world, physics, 0);
        var built = physics.ShapesBuilt;

        for (var i = 0; i < 10; i++) terrain.SetHeight(i, i, 0.1f * i);
        world.Update();
        Assert.Equal(built + 1, physics.ShapesBuilt);

        world.Update();
        Assert.Equal(built + 1, physics.ShapesBuilt);
    }

    [Fact]
    public void A_hidden_terrain_is_rebuilt_when_it_returns()
    {
        var (world, physics) = Scene(G);
        var terrain = Plateau(world, physics, 0);
        var built = physics.ShapesBuilt;

        terrain.Hidden = true;
        world.Update();
        for (var z = 0; z <= 32; z++)
            for (var x = 0; x <= 32; x++)
                terrain.SetHeight(x, z, 0.5f);
        world.Update();
        Assert.Equal(built, physics.ShapesBuilt);

        terrain.Hidden = false;
        world.Update();
        Assert.Equal(built + 1, physics.ShapesBuilt);
        AssertRestsOnPlateau(Ball(world, physics, 6, 0, 3));
    }

    [Fact]
    public void A_terrain_hull_whose_rebuild_failed_follows_the_next_height_change()
    {
        var (world, physics) = Scene(G);
        var terrain = Hills(world, 8);
        terrain.SetScale(2, 4, 2);
        terrain.SetPosition(-8, 0, -8);
        var body = physics.SetBody(terrain, 0, BodyShape.Hull);
        var built = physics.ShapesBuilt;

        // flat: a hull with no volume, which cannot be built
        for (var z = 0; z <= 8; z++)
            for (var x = 0; x <= 8; x++)
                terrain.SetHeight(x, z, 0.5f);
        world.Update();
        Assert.Equal(1, body.FailedRebuilds);
        Assert.True(body.Out, "the body stayed in with a hull that cannot be built");

        for (var i = 0; i < 10; i++) world.Update();
        Assert.Equal(1, body.FailedRebuilds);
        Assert.Equal(built, physics.ShapesBuilt);
        Assert.True(body.Out);

        // the corners (one grid point, wrapping) lowered: a plateau at 4 x 0.498039 with sloped corners
        terrain.SetHeight(0, 0, 0);
        world.Update();
        Assert.False(body.Out, "the hull did not return after the heights changed");
        Assert.Equal(built + 1, physics.ShapesBuilt);
        Assert.InRange(body.HullPointCount, 4, ShapeBuilder.MaxHullPoints);
        AssertRestsOnPlateau(Ball(world, physics, 6, 0, 3));
    }

    [Theory]
    [InlineData(BodyShape.Sphere)]
    [InlineData(BodyShape.Box)]
    [InlineData(BodyShape.Capsule)]
    public void A_convex_body_of_a_terrain_is_not_rebuilt_by_SetHeight(BodyShape shape)
    {
        var (world, physics) = Scene();
        var terrain = Hills(world, 8);
        terrain.SetRadius(1, 2);   // taller than wide: a capsule, not a sphere
        var body = physics.SetBody(terrain, 0, shape);
        Assert.Equal(shape, body.Shape);
        var (built, index) = (physics.ShapesBuilt, body.ShapeIndex);

        terrain.SetHeight(2, 3, 0.9f);
        for (var i = 0; i < 5; i++) world.Update();

        Assert.Equal(built, physics.ShapesBuilt);
        // ShapesBuilt counts only meshes and hulls: a rebuilt convex shape shows as a new shape index
        Assert.Equal(index, body.ShapeIndex);
    }

    [Fact]
    public void Rebuilding_a_terrain_does_not_grow_memory()
    {
        var (world, physics) = Scene();
        var terrain = Terrain(world, 64, 0.25f);
        physics.SetBody(terrain, 0);
        var built = physics.ShapesBuilt;

        var afterThird = 0UL;
        for (var i = 1; i <= 50; i++)
        {
            terrain.SetHeight(i, i, i % 5 / 5f);
            world.Update();
            if (i == 3) afterThird = physics.PoolBytes;
        }

        Assert.Equal(built + 50, physics.ShapesBuilt);
        Assert.Equal(afterThird, physics.PoolBytes);
    }

    /// <summary>A terrain of <paramref name="size"/> with hills, heights 0.2 to 0.8.</summary>
    static Terrain Hills(World world, int size)
    {
        var terrain = world.CreateTerrain(size);
        for (var z = 0; z <= size; z++)
            for (var x = 0; x <= size; x++)
                terrain.SetHeight(x, z, 0.5f + 0.3f * MathF.Sin(x * 0.4f) * MathF.Cos(z * 0.3f));
        return terrain;
    }

    [Fact]
    public void A_terrain_must_be_static_unless_it_is_a_hull()
    {
        var (world, physics) = Scene(G);
        var terrain = Hills(world, 8);
        terrain.SetPosition(0, 10, 0);

        var auto = Assert.Throws<BodyRefusedException>(() => physics.SetBody(terrain, 1));
        Assert.Equal(BodyRefusal.MustBeStatic, auto.Reason);
        Assert.Equal("polygons and terrain cannot move; give it mass 0 or shape 5", auto.Message);
        Assert.Equal(BodyRefusal.MustBeStatic,
            Assert.Throws<BodyRefusedException>(() => physics.SetBody(terrain, 1, BodyShape.Polygons)).Reason);
        Assert.Null(physics.BodyOf(terrain));

        var hull = physics.SetBody(terrain, 1, BodyShape.Hull);
        Assert.Equal(BodyShape.Hull, hull.Shape);
        Assert.InRange(hull.HullPointCount, 4, ShapeBuilder.MaxHullPoints);

        Run(world, 1);
        Assert.True(terrain.GetY(true) < 10 - 4, $"the terrain hull fell only to {terrain.GetY(true)}");
    }

    [Fact]
    public void A_terrain_larger_than_1024_is_refused()
    {
        var (world, physics) = Scene();
        physics.SetBody(world.CreateCube(), 0);
        var big = world.CreateTerrain(2048);
        var (built, count) = (physics.ShapesBuilt, physics.BodyCount);

        for (var shape = BodyShape.Auto; shape <= BodyShape.Hull; shape++)
        {
            var refused = Assert.Throws<BodyRefusedException>(() => physics.SetBody(big, 0, shape));
            Assert.Equal(BodyRefusal.TerrainTooLarge, refused.Reason);
            Assert.Equal("a terrain larger than 1024 x 1024 cannot have a body", refused.Message);
        }
        foreach (var shape in new[] { BodyShape.Sphere, BodyShape.Box, BodyShape.Capsule, BodyShape.Hull })
            Assert.Equal(BodyRefusal.TerrainTooLarge,
                Assert.Throws<BodyRefusedException>(() => physics.SetBody(big, 1, shape)).Reason);
        // refused as moving first
        Assert.Equal(BodyRefusal.MustBeStatic, Assert.Throws<BodyRefusedException>(() => physics.SetBody(big, 1)).Reason);

        Assert.Equal(built, physics.ShapesBuilt);
        Assert.Equal(count, physics.BodyCount);
        Assert.Null(physics.BodyOf(big));

        // 1024 is not refused (a sphere: Part 1's shape, cheap to build)
        Assert.Equal(BodyShape.Sphere, physics.SetBody(world.CreateTerrain(1024), 0, BodyShape.Sphere).Shape);
    }

    /// <summary>Three balls rolling on a 64 x 64 terrain of hills for five seconds; the terrain and the balls.</summary>
    static (Terrain Terrain, Model[] Balls) Rolling()
    {
        var (world, physics) = Scene(G);
        var terrain = Hills(world, 64);
        terrain.SetScale(1, 4, 1);
        terrain.SetPosition(-32, 0, -32);
        physics.SetBody(terrain, 0);
        var balls = new[]
        {
            Sphere(world, 1, new Vector3(-5, 8, 0)),
            Sphere(world, 1, new Vector3(0, 9, 3)),
            Sphere(world, 1, new Vector3(4, 10, -2)),
        };
        for (var i = 0; i < balls.Length; i++)
            physics.SetBody(balls[i], 1).Velocity = new Vector3(2 - i, 0, i - 1);
        Run(world, 5);
        return (terrain, balls);
    }

    [Fact]
    public void Two_runs_on_a_terrain_give_identical_positions()
    {
        var (terrain, first) = Rolling();
        var (_, second) = Rolling();

        // they met the hills: each centre is a radius (more on a slope) above the surface under it, and they are at
        // different heights, not on one flat floor
        foreach (var ball in first)
        {
            var p = ball.GetPosition(true);
            var gap = p.Y - terrain.TerrainY(p.X, p.Y, p.Z);
            Assert.True(MathF.Abs(p.X) < 31 && MathF.Abs(p.Z) < 31, $"a ball left the terrain at {p}");
            Assert.True(gap is >= 0.45f and <= 0.65f, $"a ball at {p} is {gap} above the surface under it");
        }
        var (low, high) = (first.Min(b => b.GetY(true)), first.Max(b => b.GetY(true)));
        Assert.True(high - low > 0.1f, $"the balls end between heights {low} and {high}");

        for (var i = 0; i < first.Length; i++)
        {
            Assert.Equal(first[i].GetPosition(true), second[i].GetPosition(true));
            Assert.Equal(first[i].WorldMatrix, second[i].WorldMatrix);
        }
    }

    /// <summary>The lowest centre height of the fast shot fired from <paramref name="raised"/> above its usual start
    /// at a flat 64 x 64 terrain whose top is at 0.498039, while the ball is over it.</summary>
    static float LowestShot(float raised)
    {
        var (world, physics) = Scene(G);
        var terrain = Terrain(world, 64, 0.5f);
        terrain.SetPosition(-32, 0, -32);
        physics.SetBody(terrain, 0);
        var ball = Shot(world, physics, Half + raised);

        var lowest = float.MaxValue;
        for (var i = 0; i < 120; i++)
        {
            world.Update();
            var p = ball.GetPosition(true);
            if (MathF.Abs(p.X) > 20 || MathF.Abs(p.Z) > 20) break;   // off the ground: free to fall
            lowest = MathF.Min(lowest, p.Y);
        }
        return lowest;
    }

    [Theory]
    [MemberData(nameof(PolygonTests.ShotHeights), MemberType = typeof(PolygonTests))]
    public void A_fast_small_sphere_does_not_pass_through_a_terrain(float raised)
    {
        var lowest = LowestShot(raised);

        Assert.True(lowest <= Half + 0.1f + 0.05f, $"the sphere never reached the terrain: lowest centre {lowest}");
        Assert.True(lowest >= Half - 0.1f, $"the sphere's centre went down to {lowest}");
    }
}
