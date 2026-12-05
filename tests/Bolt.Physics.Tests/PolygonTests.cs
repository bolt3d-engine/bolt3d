using System.Numerics;
using Bolt.Scene;
using static Bolt.Physics.Tests.ShapeScene;
using static Bolt.Physics.Tests.TestScene;

namespace Bolt.Physics.Tests;

/// <summary>Static bodies made of a mesh's own triangles (<see cref="BodyShape.Polygons"/>), and the shape a static
/// mesh gets by default.</summary>
public class PolygonTests
{
    const float G = 9.81f;

    static (World World, PhysicsWorld Physics) Scene(float gravity = 0)
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        physics.Gravity = new Vector3(0, -gravity, 0);
        return (world, physics);
    }

    [Fact]
    public void Auto_on_a_static_entity_follows_how_it_was_made()
    {
        var (world, physics) = Scene();
        var ground = world.CreateCube();
        ground.SetScale(10, 0.5f, 10);
        var box = physics.SetBody(ground, 0);
        Assert.Equal(BodyShape.Box, box.Shape);
        Assert.True(Vector3.Distance(new Vector3(20, 1, 20), box.Size) <= 1e-5f, $"size {box.Size}");

        var sphere = world.CreateSphere();
        sphere.SetPosition(20, 0, 0);
        Assert.Equal(BodyShape.Sphere, physics.SetBody(sphere, 0).Shape);

        var cylinder = world.CreateCylinder();
        cylinder.SetPosition(40, 0, 0);
        var drum = physics.SetBody(cylinder, 0);
        Assert.Equal(BodyShape.Polygons, drum.Shape);
        Assert.True(drum.TriangleCount > 0);

        var edited = world.CreateCube();
        edited.SetPosition(60, 0, 0);
        MeshOps.Position(edited, 0, 0, 0);
        var polygons = physics.SetBody(edited, 0);
        Assert.Equal(BodyShape.Polygons, polygons.Shape);
        Assert.Equal(12, polygons.TriangleCount);

        var asked = world.CreateCube();
        asked.SetPosition(80, 0, 0);
        Assert.Equal(BodyShape.Polygons, physics.SetBody(asked, 0, BodyShape.Polygons).Shape);

        var dynamic = world.CreateCube();
        dynamic.SetPosition(100, 0, 0);
        Assert.Equal(BodyShape.Box, physics.SetBody(dynamic, 1).Shape);
    }

    [Fact]
    public void Bepu_sees_each_triangle_from_the_side_Blitz_draws()
    {
        var (world, physics) = Scene();
        var body = physics.SetBody(Floor(world, 5), 0);

        var triangles = physics.WorldTriangles(body);

        Assert.Equal(2, triangles.Count);
        foreach (var (a, b, c) in triangles)
        {
            // Bepu collides with a triangle seen clockwise in right-handed coordinates: from above, its normal points down
            var y = Vector3.Cross(b - a, c - a).Y;
            Assert.True(y < 0, $"triangle {a} {b} {c} has normal y {y}");
        }
    }

    [Fact]
    public void A_box_rests_on_a_polygon_ground_as_on_a_box()
    {
        var (world, physics) = Scene(G);
        physics.SetBody(Cube(world, new Vector3(20, 1, 20), Vector3.Zero), 0, BodyShape.Polygons);
        var box = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 3, 0));
        var body = physics.SetBody(box, 1);

        Run(world, 3);

        Assert.Equal(1f, box.GetY(true), 0.02f);
        Assert.True(body.Asleep, "the box did not fall asleep on the polygon ground");
    }

    /// <summary>A ball of diameter 1 at <paramref name="y"/> moving along Y at <paramref name="speed"/>, for
    /// <paramref name="seconds"/>; its body.</summary>
    static EntityBody Ball(World world, PhysicsWorld physics, float y, float speed, float seconds)
    {
        var ball = Sphere(world, 1, new Vector3(0, y, 0));
        var body = physics.SetBody(ball, 1);
        body.Velocity = new Vector3(0, speed, 0);
        Run(world, seconds);
        return body;
    }

    /// <summary>Floor(5) as a static polygon body, mirrored along Z when <paramref name="mirrored"/> (Bolt then draws
    /// it from below), in a world of gravity <paramref name="gravityY"/> along Y.</summary>
    static (World World, PhysicsWorld Physics) FloorScene(bool mirrored, float gravityY)
    {
        var (world, physics) = Scene();
        physics.Gravity = new Vector3(0, gravityY, 0);
        var floor = Floor(world, 5);
        if (mirrored) floor.SetScale(1, 1, -1);
        physics.SetBody(floor, 0);
        return (world, physics);
    }

    /// <summary>A ball that rests against the floor: pressed on it by gravity, centre within 0.02 of
    /// <paramref name="y"/>, asleep.</summary>
    static void AssertRests(EntityBody ball, float y)
    {
        Assert.Equal(y, ball.Entity.GetY(true), 0.02f);
        Assert.True(ball.Asleep, $"the ball at {ball.Entity.GetY(true)} did not come to rest");
    }

    [Fact]
    public void Polygons_are_solid_on_the_drawn_side_only()
    {
        // from the drawn side, under gravity: it lands and rests on the floor
        var (above, abovePhysics) = FloorScene(mirrored: false, -G);
        AssertRests(Ball(above, abovePhysics, 3, -5, 3), 0.5f);

        // from the other side, without gravity: it passes through
        var (below, belowPhysics) = FloorScene(mirrored: false, 0);
        var y = Ball(below, belowPhysics, -3, 5, 1.5f).Entity.GetY(true);
        Assert.True(y > 2, $"the ball from below stopped at {y}");
    }

    [Fact]
    public void A_mirrored_mesh_is_solid_on_the_side_it_is_drawn()
    {
        // drawn from below now: the ball from above passes through, without gravity
        var (above, abovePhysics) = FloorScene(mirrored: true, 0);
        var y = Ball(above, abovePhysics, 3, -5, 1.5f).Entity.GetY(true);
        Assert.True(y < -2, $"the ball from above stopped at {y}");

        // and the ball from below, under gravity pointing up, rests against its underside
        var (below, belowPhysics) = FloorScene(mirrored: true, G);
        AssertRests(Ball(below, belowPhysics, -3, 5, 3), -0.5f);
    }

    /// <summary>The lowest centre height of the fast shot fired from <paramref name="raised"/> above its usual start
    /// at a polygon ground whose top is at 0.5, while the ball is over the ground.</summary>
    internal static float LowestShot(float raised)
    {
        var (world, physics) = Scene(G);
        physics.SetBody(Cube(world, new Vector3(40, 1, 40), Vector3.Zero), 0, BodyShape.Polygons);   // top at 0.5
        var ball = Shot(world, physics, 0.5f + raised);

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

    /// <summary>Start heights 0.35 apart, over a whole step's drop (3.54) and more: the ball meets the ground at every
    /// point of its last step, so the test cannot pass by luck.</summary>
    public static TheoryData<float> ShotHeights() => [0f, 0.35f, 0.7f, 1.05f, 1.4f, 1.75f, 2.1f, 2.45f, 2.8f, 3.15f, 3.5f];

    [Theory]
    [MemberData(nameof(ShotHeights))]
    public void A_fast_small_sphere_does_not_pass_through_a_polygon_ground(float raised)
    {
        var lowest = LowestShot(raised);

        // seen on the ground (centre within half a radius of resting at 0.6), so a shot that never arrives cannot pass
        Assert.True(lowest <= 0.5f + 0.1f + 0.05f, $"the sphere never reached the ground: lowest centre {lowest}");
        Assert.True(lowest >= 0.5f - 0.1f, $"the sphere's centre went down to {lowest}");
    }

    /// <summary>Five cubes of side 1 stacked with gaps of 0.01 on <paramref name="shape"/> ground 20 x 1 x 20 (top at
    /// 0) under gravity 9.81: the top box's position after 3 and after 5 seconds, its speed over the last update (as
    /// seen moving: a body asleep keeps reporting the velocity it fell asleep with), and the boxes.</summary>
    static (Vector3 At3, Vector3 At5, float Speed, PhysicsWorld Physics, Model[] Boxes) Stack5(BodyShape shape)
    {
        var (world, physics) = Scene(G);
        physics.SetBody(Cube(world, new Vector3(20, 1, 20), new Vector3(0, -0.5f, 0)), 0, shape);
        var boxes = new Model[5];
        for (var i = 0; i < boxes.Length; i++)
        {
            boxes[i] = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 0.5f + i * 1.01f + 0.01f, 0));
            physics.SetBody(boxes[i], 1);
        }
        Run(world, 3);
        var at3 = boxes[^1].GetPosition(true);
        Run(world, 2 - 1 / 60f);
        var before = boxes[^1].GetPosition(true);
        world.Update();
        var at5 = boxes[^1].GetPosition(true);
        return (at3, at5, Vector3.Distance(before, at5) * 60, physics, boxes);
    }

    [Theory]
    [InlineData(BodyShape.Polygons)]
    [InlineData(BodyShape.Box)]   // the same bounds hold on Part 1's box ground
    public void A_stack_rests_without_jitter_on_a_polygon_ground_as_on_a_box(BodyShape ground)
    {
        var (at3, at5, speed, physics, boxes) = Stack5(ground);

        // StackTests' bounds (sideways, overlap, asleep), and no drift or motion of the top box once at rest
        Assert.True(MathF.Abs(at5.Y - 4.5f) < 0.05f, $"top box at {at5.Y}, ideal 4.5");
        var below = -0.5f;
        foreach (var box in boxes)
        {
            var p = box.GetPosition(true);
            var sideways = new Vector2(p.X, p.Z).Length();
            Assert.True(sideways < 0.01f, $"a box moved {sideways} sideways");
            var overlap = 1 - (p.Y - below);
            Assert.True(overlap <= 0.01f, $"neighbours overlap by {overlap}");
            below = p.Y;
            Assert.True(physics.IsAsleep(physics.BodyOf(box)!), "a box is still awake");
        }
        var drift = Vector3.Distance(at3, at5);
        Assert.True(drift <= 1e-4f, $"the top box drifted {drift} between 3 and 5 seconds");
        Assert.True(speed <= 1e-4f, $"the top box still moves at {speed}");
    }

    [Fact]
    public void Dynamic_polygons_and_polygons_without_triangles_are_refused()
    {
        var (world, physics) = Scene();
        var cube = world.CreateCube();
        var held = physics.SetBody(cube, 1);

        var dynamic = Assert.Throws<BodyRefusedException>(() => physics.SetBody(cube, 1, BodyShape.Polygons));
        Assert.Equal(BodyRefusal.MustBeStatic, dynamic.Reason);
        Assert.Equal("polygons and terrain cannot move; give it mass 0 or shape 5", dynamic.Message);
        Assert.Same(held, physics.BodyOf(cube));

        var pivot = world.CreatePivot();
        var shapeless = Assert.Throws<BodyRefusedException>(() => physics.SetBody(pivot, 0, BodyShape.Polygons));
        Assert.Equal(BodyRefusal.NoMesh, shapeless.Reason);
        Assert.Equal("shapes 2 (polygons) and 5 (hull) need an entity with a mesh", shapeless.Message);

        var points = world.CreateModel();
        var s = points.CreateSurface();
        s.AddVertex(0, 0, 0);
        s.AddVertex(1, 0, 0);
        s.AddVertex(0, 0, 1);
        Assert.Equal(BodyRefusal.NoMesh,
            Assert.Throws<BodyRefusedException>(() => physics.SetBody(points, 0, BodyShape.Polygons)).Reason);

        // its only triangle has two equal corners: no area, left out, so nothing is left
        var flat = world.CreateModel();
        var f = flat.CreateSurface();
        f.AddVertex(0, 0, 0);
        f.AddVertex(1, 1, 1);
        f.AddVertex(1, 1, 1);
        f.AddTriangle(0, 1, 2);
        var before = physics.SetBody(flat, 1, BodyShape.Box);
        Assert.Equal(BodyRefusal.NoMesh,
            Assert.Throws<BodyRefusedException>(() => physics.SetBody(flat, 0, BodyShape.Polygons)).Reason);
        Assert.Same(before, physics.BodyOf(flat));

        f.AddVertex(1, 0, 0);
        f.AddTriangle(0, 1, 3);
        Assert.Equal(1, physics.SetBody(flat, 0, BodyShape.Polygons).TriangleCount);
    }

    [Fact]
    public void ScaleEntity_rebuilds_a_polygon_body()
    {
        var (world, physics) = Scene();
        var floor = Floor(world, 5);
        physics.SetBody(floor, 0);
        var built = physics.ShapesBuilt;

        floor.SetScale(2, 1, 1);
        world.Update();
        Assert.Equal(built + 1, physics.ShapesBuilt);

        physics.Gravity = new Vector3(0, -G, 0);
        var ball = Sphere(world, 1, new Vector3(8, 3, 0));
        physics.SetBody(ball, 1);
        Run(world, 3);
        Assert.Equal(0.5f, ball.GetY(true), 0.02f);
    }

    [Fact]
    public void Replacing_and_removing_polygon_bodies_returns_their_memory()
    {
        var (world, physics) = Scene();
        // 224 triangles: the buffers of a 12-triangle mesh (a cube) fit in blocks the pool already has, so leaking them
        // (Shapes.Remove instead of RemoveAndDispose) would not grow it and the test would not catch it
        var ground = world.CreateSphere(8);
        Assert.Equal(0UL, physics.PoolBytes);

        var afterThird = 0UL;
        for (var i = 1; i <= 50; i++)
        {
            physics.SetBody(ground, 0, BodyShape.Polygons);
            if (i == 3) afterThird = physics.PoolBytes;
        }
        Assert.Equal(afterThird, physics.PoolBytes);

        physics.RemoveBody(ground);
        Assert.Equal(afterThird, physics.PoolBytes);
    }

    [Fact]
    public void A_moved_polygon_static_carries_what_stands_on_it()
    {
        var (world, physics) = Scene(G);
        var platform = Cube(world, new Vector3(6, 1, 6), new Vector3(0, -0.5f, 0));
        physics.SetBody(platform, 0, BodyShape.Polygons);
        var box = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 0.51f, 0));
        physics.SetBody(box, 1);
        Run(world, 2);
        var start = box.GetX(true);

        for (var i = 0; i < 120; i++)
        {
            platform.SetPosition(platform.GetX(true) + 0.05f, -0.5f, 0, true);
            world.Update();
        }

        Assert.Equal(6f, platform.GetX(true), 1e-3f);
        Assert.True(box.GetX(true) - start >= 5, $"the box moved {box.GetX(true) - start} in x");
        Assert.Equal(0.5f, box.GetY(true), 0.05f);
        Assert.True(MathF.Abs(box.GetX(true) - platform.GetX(true)) < 3, "the box is off the platform");
    }
}
