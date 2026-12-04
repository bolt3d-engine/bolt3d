using System.Numerics;

namespace Bolt.Physics.Tests.World2D;

/// <summary>Scene helpers for the 2D physics tests. Everything is in pixels, y down.</summary>
static class Scene2D
{
    /// <summary>Calls <c>world.Update(elapsed)</c> <paramref name="updates"/> times (an elapsed of 1 is 1/60 s).</summary>
    public static void Run(PhysicsWorld2D world, int updates, float elapsed = 1)
    {
        for (var i = 0; i < updates; i++) world.Update(elapsed);
    }

    /// <summary>A static line from (-1000, <paramref name="y"/>) to (2000, <paramref name="y"/>).</summary>
    public static Body2D Ground(PhysicsWorld2D world, float y) => world.CreateLine(new Vector2(-1000, y), new Vector2(2000, y));

    /// <summary>A box of <paramref name="width"/> by <paramref name="height"/> with its origin at its centre, placed
    /// with its centre at <paramref name="centre"/>.</summary>
    public static Body2D Box(PhysicsWorld2D world, float width, float height, float mass, Vector2 centre)
    {
        var box = world.CreateBox(width, height, mass, new Vector2(width / 2, height / 2));
        box.Position = centre;
        return box;
    }

    /// <summary>Sets the friction of every fixture of <paramref name="body"/> (Task 2 adds <c>Body2D.Friction</c>);
    /// call before the body touches anything, as Aether keeps the mixed value a contact was made with.</summary>
    public static void SetFriction(Body2D body, float friction)
    {
        foreach (var fixture in body.Native.FixtureList) fixture.Friction = friction;
    }
}
