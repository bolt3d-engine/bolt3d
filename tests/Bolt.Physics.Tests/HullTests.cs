using System.Numerics;
using Bolt.Scene;
using static Bolt.Physics.Tests.ShapeScene;
using static Bolt.Physics.Tests.TestScene;

namespace Bolt.Physics.Tests;

/// <summary>Bodies shaped as the convex hull of a mesh's points (<see cref="BodyShape.Hull"/>), reduced to at most
/// <see cref="ShapeBuilder.MaxHullPoints"/> of them.</summary>
public class HullTests
{
    const float G = 9.81f;

    static (World World, PhysicsWorld Physics) Scene(float gravity = 0)
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        physics.Gravity = new Vector3(0, -gravity, 0);
        return (world, physics);
    }

    /// <summary>A static box ground 40 x 1 x 40 whose top is at y 0.</summary>
    static void Ground(World world, PhysicsWorld physics) =>
        physics.SetBody(Cube(world, new Vector3(40, 1, 40), new Vector3(0, -0.5f, 0)), 0);

    /// <summary>The vertices of every surface of <paramref name="model"/>, surface by surface.</summary>
    static Vector3[] PointsOf(Model model)
    {
        var points = new List<Vector3>();
        foreach (var surface in model.Mesh.Surfaces)
            foreach (var v in surface.Vertices)
                points.Add(v.Coords.ToNumerics());
        return [.. points];
    }

    /// <summary><paramref name="n"/> points spread evenly over the unit sphere (a Fibonacci lattice).</summary>
    static Vector3[] FibonacciSphere(int n)
    {
        var points = new Vector3[n];
        for (var i = 0; i < n; i++)
        {
            var y = 1 - (2 * i + 1) / (double)n;
            var r = Math.Sqrt(1 - y * y);
            var phi = i * 2.399963229728653;
            points[i] = new Vector3((float)(r * Math.Cos(phi)), (float)y, (float)(r * Math.Sin(phi)));
        }
        return points;
    }

    [Fact]
    public void A_cube_mesh_reduces_to_its_8_corners()
    {
        var world = new World();
        var points = PointsOf(world.CreateCube());
        Assert.Equal(24, points.Length);

        var reduced = ShapeBuilder.ReduceHullPoints(points);

        var corners = new List<Vector3>();
        foreach (var p in points)
            if (!corners.Contains(p)) corners.Add(p);
        Assert.Equal(8, corners.Count);
        Assert.Equal(corners, reduced);
    }

    [Fact]
    public void At_most_64_points_are_kept_and_the_same_every_time()
    {
        var sphere = FibonacciSphere(2000);

        var reduced = ShapeBuilder.ReduceHullPoints(sphere);

        Assert.InRange(reduced.Length, 32, ShapeBuilder.MaxHullPoints);
        Assert.All(reduced, p => Assert.Contains(p, sphere));
        Assert.Equal(reduced.Length, reduced.Distinct().Count());
        Assert.Equal(reduced, ShapeBuilder.ReduceHullPoints(sphere));

        var sixtyFour = FibonacciSphere(64);
        Assert.Equal(sixtyFour, ShapeBuilder.ReduceHullPoints(sixtyFour));

        var sixtyFive = FibonacciSphere(65);
        Assert.True(ShapeBuilder.ReduceHullPoints(sixtyFive).Length <= ShapeBuilder.MaxHullPoints);
    }

    [Fact]
    public void A_hull_stack_stands_like_a_box_stack()
    {
        // Part 1's StackTests stack at s 1, g 9.81, each box a hull of its cube mesh
        const int count = 10;
        const float s = 1, gap = 0.01f;
        var (world, physics) = Scene(G);
        physics.SetBody(Cube(world, new Vector3(20 * s, s, 20 * s), new Vector3(0, -0.5f * s, 0)), 0);
        var boxes = new Model[count];
        for (var i = 0; i < count; i++)
        {
            boxes[i] = Cube(world, new Vector3(s, s, s), new Vector3(0, s * (0.5f + i * (1 + gap) + gap), 0));
            Assert.Equal(BodyShape.Hull, physics.SetBody(boxes[i], 1, BodyShape.Hull).Shape);
        }

        Run(world, 10);

        StackTests.AssertStands(s, physics, boxes);
    }

    [Fact]
    public void A_round_mesh_hull_rests_close_to_its_radius()
    {
        var (world, physics) = Scene(G);
        Ground(world, physics);
        var ball = world.CreateSphere(32);
        Assert.True(PointsOf(ball).Length > ShapeBuilder.MaxHullPoints);
        ball.SetPosition(0, 3, 0);
        var body = physics.SetBody(ball, 1, BodyShape.Hull);
        Assert.Equal(BodyShape.Hull, body.Shape);
        Assert.InRange(body.HullPointCount, 4, ShapeBuilder.MaxHullPoints);

        Run(world, 5);

        // keeping the first 64 vertices (a cap of the sphere) would rest far lower
        Assert.InRange(ball.GetY(true), 0.93f, 1.01f);
    }

    [Fact]
    public void An_off_centre_mesh_hull_rests_where_it_is_drawn()
    {
        var (world, physics) = Scene(G);
        Ground(world, physics);
        var cube = world.CreateCube();
        MeshOps.Position(cube, 5, 0, 0);
        cube.SetPosition(0, 1.5f, 0);
        var body = physics.SetBody(cube, 1, BodyShape.Hull);
        Assert.Equal(8, body.HullPointCount);

        Run(world, 3);

        Assert.True(body.Asleep, "the hull did not come to rest");
        Assert.Equal(0f, cube.GetX(true), 0.01f);
        Assert.Equal(1f, cube.GetY(true), 0.02f);
    }

    [Fact]
    public void A_flat_or_thin_mesh_is_refused()
    {
        var (world, physics) = Scene();
        var floor = Floor(world, 5);
        var held = physics.SetBody(floor, 0);
        var count = physics.BodyCount;

        void AssertRefused(Entity entity, BodyRefusal reason)
        {
            var refused = Assert.Throws<BodyRefusedException>(() => physics.SetBody(entity, 1, BodyShape.Hull));
            Assert.Equal(reason, refused.Reason);
            Assert.Equal(count, physics.BodyCount);
        }

        // refused while building the hull: the floor keeps the body it had
        var flat = Assert.Throws<BodyRefusedException>(() => physics.SetBody(floor, 1, BodyShape.Hull));
        Assert.Equal(BodyRefusal.FlatHull, flat.Reason);
        Assert.Equal("a hull needs a mesh with volume, not one that is flat or in a line", flat.Message);
        Assert.Equal(count, physics.BodyCount);
        Assert.Same(held, physics.BodyOf(floor));

        var three = world.CreateModel();
        var t = three.CreateSurface();
        t.AddVertex(0, 0, 0);
        t.AddVertex(1, 0, 0);
        t.AddVertex(0, 1, 1);
        AssertRefused(three, BodyRefusal.FlatHull);

        var line = world.CreateModel();
        var l = line.CreateSurface();
        for (var i = 0; i < 4; i++) l.AddVertex(i, i, 0);
        AssertRefused(line, BodyRefusal.FlatHull);

        var empty = world.CreateModel();
        empty.CreateSurface();
        AssertRefused(empty, BodyRefusal.NoMesh);
        var noVertex = Assert.Throws<BodyRefusedException>(() => physics.SetBody(empty, 1, BodyShape.Hull));
        Assert.Equal("shapes 2 (polygons) and 5 (hull) need an entity with a mesh", noVertex.Message);

        AssertRefused(world.CreatePivot(), BodyRefusal.NoMesh);
    }

    [Fact]
    public void ScaleEntity_rebuilds_a_hull()
    {
        var (world, physics) = Scene(G);
        Ground(world, physics);
        var cube = world.CreateCube();
        cube.SetPosition(0, 1.5f, 0);
        physics.SetBody(cube, 1, BodyShape.Hull);
        Run(world, 3);
        var resting = cube.GetY(true);
        Assert.Equal(1f, resting, 0.02f);
        var built = physics.ShapesBuilt;

        cube.SetScale(2, 2, 2);
        world.Update();
        Assert.Equal(built + 1, physics.ShapesBuilt);

        Run(world, 3);
        Assert.Equal(resting + 1, cube.GetY(true), 0.05f);
    }

    [Fact]
    public void A_static_hull_holds_a_box()
    {
        var (world, physics) = Scene(G);
        var block = world.CreateCube();   // top at y 1
        Assert.Equal(BodyShape.Hull, physics.SetBody(block, 0, BodyShape.Hull).Shape);
        var box = Cube(world, new Vector3(1, 1, 1), new Vector3(0, 3, 0));
        var body = physics.SetBody(box, 1);

        Run(world, 3);

        Assert.Equal(1.5f, box.GetY(true), 0.02f);
        Assert.True(body.Asleep, "the box did not come to rest on the hull");
    }
}
