using System.Numerics;
using Bolt.Scene;

namespace Bolt.Physics.Tests;

/// <summary>Scene helpers for the physics tests: worlds with no graphics device.</summary>
static class TestScene
{
    /// <summary>A cube model (Blitz3D's <c>CreateCube</c>, side 2) scaled to <paramref name="size"/> and placed at
    /// <paramref name="position"/>.</summary>
    public static Model Cube(World world, Vector3 size, Vector3 position)
    {
        var cube = world.CreateCube();
        cube.SetScale(size.X / 2, size.Y / 2, size.Z / 2);
        cube.SetPosition(position.X, position.Y, position.Z);
        return cube;
    }

    /// <summary>A sphere model (radius 1) scaled to <paramref name="diameter"/> and placed at
    /// <paramref name="position"/>.</summary>
    public static Model Sphere(World world, float diameter, Vector3 position)
    {
        var sphere = world.CreateSphere();
        sphere.SetScale(diameter / 2, diameter / 2, diameter / 2);
        sphere.SetPosition(position.X, position.Y, position.Z);
        return sphere;
    }

    /// <summary>Runs <paramref name="seconds"/> of simulated time: <c>world.Update()</c> 60 times a second (the
    /// default rate makes each update 1/60 s).</summary>
    public static void Run(World world, float seconds)
    {
        var updates = (int)MathF.Round(seconds * 60);
        for (var i = 0; i < updates; i++) world.Update();
    }
}
