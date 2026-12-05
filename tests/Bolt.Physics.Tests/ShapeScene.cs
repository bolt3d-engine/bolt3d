using System.Numerics;
using Bolt.Scene;

namespace Bolt.Physics.Tests;

/// <summary>Scene helpers for the tests of polygon, hull and terrain bodies.</summary>
static class ShapeScene
{
    /// <summary>A flat square mesh of half-width <paramref name="half"/> at y 0: one surface, vertices
    /// (-h,0,-h), (-h,0,h), (h,0,h), (h,0,-h) and triangles (0,1,2), (0,2,3), so Blitz draws it from above.</summary>
    public static Model Floor(World world, float half)
    {
        var floor = world.CreateModel();
        var s = floor.CreateSurface();
        s.AddVertex(-half, 0, -half);
        s.AddVertex(-half, 0, half);
        s.AddVertex(half, 0, half);
        s.AddVertex(half, 0, -half);
        s.AddTriangle(0, 1, 2);
        s.AddTriangle(0, 2, 3);
        return floor;
    }

    /// <summary>A terrain of <paramref name="size"/> (<c>CreateTerrain</c>) with every grid point set to
    /// <paramref name="height"/> (stored as Blitz3D stores it: 0.5 reads back as 0.498039).</summary>
    public static Terrain Terrain(World world, int size, float height)
    {
        var terrain = world.CreateTerrain(size);
        for (var z = 0; z <= size; z++)
            for (var x = 0; x <= size; x++)
                terrain.SetHeight(x, z, height);
        return terrain;
    }

    /// <summary>The physics trial's fast small sphere: radius 0.1, mass 1, fired down at 45 degrees at 300 units per
    /// second (5 units, 50 radii, per step) from 10 units back along X and 12.03 above <paramref name="top"/>, at
    /// z 0.37.</summary>
    public static Model Shot(World world, PhysicsWorld physics, float top)
    {
        var ball = TestScene.Sphere(world, 0.2f, new Vector3(-10, top + 12.03f, 0.37f));
        var body = physics.SetBody(ball, 1);
        body.Velocity = new Vector3(1, -1, 0) * (300 / MathF.Sqrt(2));
        return ball;
    }
}
