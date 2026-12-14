using System.Numerics;
using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>The Quake 3 level commands of bbblitz3d.cpp: LoadBSP, BSPLighting and BSPAmbientLight. Thin: the scene
/// layer's <see cref="World.LoadBsp(string, float, Entity?, string?, out string?, bool)"/> reads the level and
/// <see cref="BspModel"/> draws it. The file name follows <see cref="BlitzPath"/> (relative to the run's current
/// directory, which ChangeDir moves); the level's textures are looked for beside it, then as the file writes them from
/// the run's current directory, and in compatibility mode (the default) stretched to power-of-two sides as LoadTexture
/// does. A missing or unreadable file, or one that is not a Quake 3 level, gives 0; a malformed level gives 0 with a
/// debug warning naming what is wrong (real Blitz3D may crash on such a file). A level is a model (EntityClass "BSP")
/// but not a mesh.
///
/// Errors: BSPLighting and BSPAmbientLight take debugBSP's checks, "Entity does not exist", "Entity is not a model",
/// then "Entity is not a BSP Model". Values confirmed on Blitz3D 1.98 (Bolt.Blitz.SmokeTests World3DBspTests).</summary>
[BlitzCommands]
public static class BspCommands
{
    /// <summary>The largest channel value of BSPAmbientLight (Blitz3D's colour range).</summary>
    const float MaxChannel = 255;

    static Blitz3DState S(BlitzRuntime runtime) => Blitz3DState.Of(runtime);

    /// <summary>The level of a handle (debugBSP): "Entity does not exist", then "Entity is not a model", then "Entity is
    /// not a BSP Model".</summary>
    static BspModel Level(BlitzRuntime runtime, int bsp) =>
        S(runtime).Model(bsp) as BspModel ?? throw new BlitzRuntimeException("Entity is not a BSP Model");

    /// <summary>LoadBSP: the level under the parent (checked first: debugParent), lit by its lightmaps, each lightmap
    /// colour byte through <paramref name="gamma_adj"/> (q3bsprep.cpp <c>createLightMaps</c>); 0 when the file cannot be
    /// loaded (<see cref="LoadingCommands.Guarded"/> for unexpected failures), with "LoadBSP could not load "file":
    /// problem" as a debug warning when the file is a malformed level.</summary>
    [BlitzCommand] public static int LoadBSP(BlitzRuntime runtime, string file, float gamma_adj = 0, int parent = 0)
    {
        var state = S(runtime);
        var p = state.Parent(parent);
        return state.HandleOf(LoadingCommands.Guarded(state, nameof(LoadBSP), file, () =>
        {
            var level = state.World.LoadBsp(BlitzPath.ResolveForReading(runtime, file), gamma_adj, p,
                FileState.Of(runtime).CurrentDirectory, out var problem, runtime.Options.Compatibility3D);
            if (problem is not null)
                state.WarnOnce(nameof(LoadBSP) + " " + file, $"{nameof(LoadBSP)} could not load \"{file}\": {problem}");
            return level;
        }, () => null));
    }

    /// <summary>BSPLighting: lit by the lightmaps (non-zero) or by the vertex colours, which glow (0). Shared with the
    /// level's copies.</summary>
    [BlitzCommand] public static void BSPLighting(BlitzRuntime runtime, int bsp, int use_lightmaps) =>
        Level(runtime, bsp).UseLightmaps = use_lightmaps != 0;

    /// <summary>BSPAmbientLight: the level's own ambient light, 0..255 per channel (clamped, NaN as 0, the fraction
    /// dropped as gxscene.cpp <c>setAmbient2</c> drops it). Shared with the level's copies.</summary>
    [BlitzCommand] public static void BSPAmbientLight(BlitzRuntime runtime, int bsp, float red, float green, float blue) =>
        Level(runtime, bsp).AmbientRgb = new Vector3(Channel(red), Channel(green), Channel(blue));

    /// <summary>One ambient channel over 255: <paramref name="v"/> clamped to 0..255 (NaN as 0), truncated.</summary>
    static float Channel(float v)
    {
        if (float.IsNaN(v)) return 0;
        var clamped = Math.Clamp(v, 0, MaxChannel);
        return MathF.Truncate(clamped / MaxChannel * MaxChannel) / MaxChannel;
    }
}
