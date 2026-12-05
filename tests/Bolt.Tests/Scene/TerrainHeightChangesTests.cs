using Bolt.Scene;

namespace Bolt.Tests.Scene;

/// <summary><see cref="Terrain.HeightChanges"/>: what a terrain body compares to know its heights were changed.</summary>
public sealed class TerrainHeightChangesTests
{
    [Fact]
    public void SetHeight_on_the_grid_bumps_HeightChanges_and_off_the_grid_does_not()
    {
        var world = new World();
        var terrain = world.CreateTerrain(4);
        Assert.Equal(0, terrain.HeightChanges);

        terrain.SetHeight(0, 0, 0.5f);
        Assert.Equal(1, terrain.HeightChanges);
        terrain.SetHeight(4, 4, 0.25f, realtime: true);
        Assert.Equal(2, terrain.HeightChanges);
        // whatever the value: the same height again still counts
        terrain.SetHeight(0, 0, 0.5f);
        Assert.Equal(3, terrain.HeightChanges);

        terrain.SetHeight(-1, 0, 0.5f);
        terrain.SetHeight(5, 0, 0.5f);
        terrain.SetHeight(0, -1, 0.5f);
        terrain.SetHeight(0, 5, 0.5f);
        Assert.Equal(3, terrain.HeightChanges);
    }
}
