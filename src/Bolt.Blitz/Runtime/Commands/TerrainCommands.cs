using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>The terrain commands of bbblitz3d.cpp (bbCreateTerrain … bbModifyTerrain): creating and loading terrains,
/// their size, heights and the TerrainX/Y/Z conversions, shading and detail. Thin: the world layer's
/// <see cref="Terrain"/> keeps the heights (one byte each, wrapping at the edge, as Blitz3D) and draws the terrain at full
/// detail; <see cref="Blitz3DState"/> resolves handles with Blitz3D's debug-mode messages ("Entity is not a terrain"),
/// always on. Values confirmed on Blitz3D 1.98 (Bolt.Blitz.SmokeTests World3DTerrainTests).</summary>
[BlitzCommands]
public static class TerrainCommands
{
    const string IllegalSize = "Illegal terrain size";

    static Blitz3DState S(BlitzRuntime runtime) => Blitz3DState.Of(runtime);

    /// <summary>CreateTerrain: a flat terrain of grid_size x grid_size squares; the size is a power of two from 1 to
    /// 16384, else "Illegal terrain size" (after the parent check, as bbCreateTerrain). Real Blitz3D also accepts larger
    /// powers of two (and then fails to make the terrain); Bolt refuses them with the same text.</summary>
    [BlitzCommand] public static int CreateTerrain(BlitzRuntime runtime, int grid_size, int parent = 0)
    {
        var state = S(runtime);
        var p = state.Parent(parent);
        if (!Terrain.IsValidSize(grid_size))
            throw new BlitzRuntimeException(IllegalSize);
        try
        {
            return state.HandleOf(state.World.CreateTerrain(grid_size, p));
        }
        catch (OutOfMemoryException)
        {
            throw new BlitzRuntimeException("Not enough memory for the terrain");
        }
    }

    /// <summary>LoadTerrain: a terrain the size of the heightmap image (path as the 2D loaders take it), each height the
    /// largest of the pixel's red, green and blue over 255, the image's bottom row at z = 0. Blitz3D's errors, in both
    /// modes (RTEX): "Unable to load heightmap image", "Terrain must be square", "Illegal terrain size".</summary>
    [BlitzCommand] public static int LoadTerrain(BlitzRuntime runtime, string heightmap_file, int parent = 0)
    {
        var state = S(runtime);
        var p = state.Parent(parent);
        var terrain = state.World.LoadTerrain(BlitzPath.Resolve(runtime, heightmap_file), p, out var error);
        return error switch
        {
            TerrainLoadError.None => state.HandleOf(terrain),
            TerrainLoadError.NotSquare => throw new BlitzRuntimeException("Terrain must be square"),
            TerrainLoadError.IllegalSize => throw new BlitzRuntimeException(IllegalSize),
            _ => throw new BlitzRuntimeException("Unable to load heightmap image"),
        };
    }

    /// <summary>TerrainDetail: kept (read by nothing); Bolt always draws terrains at full detail, so it warns that it has
    /// no effect.</summary>
    [BlitzCommand] public static void TerrainDetail(BlitzRuntime runtime, int terrain, int detail_level, int morph = 0)
    {
        var state = S(runtime);
        state.Terrain(terrain).SetDetail(detail_level, morph != 0);
        state.WarnNoEffect(nameof(TerrainDetail));
    }

    /// <summary>TerrainShading: lit by the slope's normals when on; when off every point is lit as flat ground.</summary>
    [BlitzCommand] public static void TerrainShading(BlitzRuntime runtime, int terrain, int enable) =>
        S(runtime).Terrain(terrain).Shading = enable != 0;

    [BlitzCommand] public static int TerrainSize(BlitzRuntime runtime, int terrain) => S(runtime).Terrain(terrain).Size;

    /// <summary>TerrainHeight: the height of a grid point, 0..1; x or z equal to the size read row/column 0, beyond the
    /// terrain 0.</summary>
    [BlitzCommand] public static float TerrainHeight(BlitzRuntime runtime, int terrain, int terrain_x, int terrain_z) =>
        S(runtime).Terrain(terrain).GetHeight(terrain_x, terrain_z);

    /// <summary>ModifyTerrain: sets a grid point's height (stored as one byte: height*255 truncated, the low byte kept);
    /// realtime updates the collision data at once instead of at the next collision.</summary>
    [BlitzCommand] public static void ModifyTerrain(BlitzRuntime runtime, int terrain, int terrain_x, int terrain_z, float height,
        int realtime = 0) =>
        S(runtime).Terrain(terrain).SetHeight(terrain_x, terrain_z, height, realtime != 0);

    // ----- the world point on the terrain -----

    const string Degenerate = "the terrain is scaled to 0 on an axis, or a coordinate is not a number";

    [BlitzCommand] public static float TerrainX(BlitzRuntime runtime, int terrain, float world_x, float world_y, float world_z) =>
        Checked(runtime, nameof(TerrainX), S(runtime).Terrain(terrain).TerrainX(world_x, world_y, world_z));

    [BlitzCommand] public static float TerrainY(BlitzRuntime runtime, int terrain, float world_x, float world_y, float world_z) =>
        Checked(runtime, nameof(TerrainY), S(runtime).Terrain(terrain).TerrainY(world_x, world_y, world_z));

    [BlitzCommand] public static float TerrainZ(BlitzRuntime runtime, int terrain, float world_x, float world_y, float world_z) =>
        Checked(runtime, nameof(TerrainZ), S(runtime).Terrain(terrain).TerrainZ(world_x, world_y, world_z));

    static float Checked(BlitzRuntime runtime, string command, float value)
    {
        if (float.IsNaN(value))
            S(runtime).WarnOnce(command, $"{command} produced NaN: {Degenerate}");
        return value;
    }
}
