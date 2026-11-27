using Bolt.Scene;

namespace Bolt.Tests.Scene;

/// <summary><see cref="Model.IsMesh"/>: what the Blitz command layer asks before a mesh command (Blitz3D's
/// <c>getMeshModel()</c>): true for plain models and their copies, false for sprites, planes and a terrain's copy (a plain
/// object in Blitz3D), and for their copies.</summary>
public sealed class ModelKindTests
{
    [Fact]
    public void Plain_models_and_their_copies_are_meshes()
    {
        using var world = new World();
        var cube = world.CreateCube();
        Assert.True(cube.IsMesh);
        Assert.True(cube.Copy().IsMesh);
        Assert.True(world.CreateModel().IsMesh);
    }

    [Fact]
    public void Sprites_planes_and_terrain_copies_are_not_meshes()
    {
        using var world = new World();
        Assert.False(world.CreateSprite().IsMesh);
        Assert.False(world.CreateSprite().Copy().IsMesh);
        Assert.False(world.CreatePlane().IsMesh);
        Assert.False(world.CreatePlane().Copy().IsMesh);
        var copy = world.CreateTerrain(4).Copy();
        Assert.IsNotType<Terrain>(copy);
        Assert.False(copy.IsMesh);
        Assert.False(copy.Copy().IsMesh);
    }
}
