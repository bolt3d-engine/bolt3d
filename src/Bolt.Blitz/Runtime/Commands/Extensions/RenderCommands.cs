namespace Bolt.Blitz;

/// <summary>Bolt's own rendering commands, which Blitz3D does not have (Milestone 5). Thin: the world layer does the
/// work; <see cref="Blitz3DState"/> resolves handles and checks the 3D mode.</summary>
[BlitzCommands(Extension = true)]
public static class RenderCommands
{
    /// <summary>LightingMode: how the world is lit from the next render on, 0 per vertex (Blitz3D's way) or 1 per pixel,
    /// with the same light formula. Graphics3D starts each new world from the command-line option
    /// (<see cref="BlitzRunOptions.PixelLighting"/>). Any other value is a runtime error.</summary>
    [BlitzCommand] public static void LightingMode(BlitzRuntime runtime, int mode)
    {
        if (mode is not (0 or 1))
            throw new BlitzRuntimeException("LightingMode must be 0 or 1");
        Blitz3DState.Of(runtime).World.Lighting = mode == 1 ? Bolt.LightingMode.PerPixel : Bolt.LightingMode.PerVertex;
    }
}
