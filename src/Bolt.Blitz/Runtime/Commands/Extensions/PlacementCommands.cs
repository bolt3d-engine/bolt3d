using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>Bolt's own commands for placing entities and seeing from them, which Blitz3D does not have (Milestone 5,
/// the placement and instances track). Thin: the world layer does the work; <see cref="Blitz3DState"/> resolves handles
/// and checks the 3D mode.</summary>
[BlitzCommands(Extension = true)]
public static class PlacementCommands
{
    /// <summary>RenderCubeMap entity, texture: the world around the entity drawn into the six faces of frame 0 of a cube
    /// texture, now (<see cref="World.RenderCubeMap(Frame, WorldTexture, System.Numerics.Vector3, Entity?)"/>): each face
    /// is what a 90-degree square view from the entity's world position sees in that face's direction (the views of
    /// SetCubeFace's example), its rotation and scale not used. The entity, with its children, is left out of its own map,
    /// hidden or not; so is whatever shows the cube (a draw cannot sample the cube it draws into), and mirrors. A camera
    /// gives its range, fog and clear colour and mode; any other entity sees 1 to 1000 without fog, cleared to black.
    /// Pending 2D drawing is sent and drawing into texture buffers reaches the textures first (as RenderWorld); the world's
    /// clock is set from MilliSecs; afterwards the cube's buffer reads the picture in every face. Nothing on the display
    /// changes. Errors: "Entity does not exist", "Texture does not exist", "Texture is not a cube map".</summary>
    [BlitzCommand] public static void RenderCubeMap(BlitzRuntime runtime, int entity, int texture)
    {
        var state = Blitz3DState.Of(runtime);
        var world = state.World;
        var e = state.Entity(entity);
        var tex = state.Texture(texture);
        if (!tex.IsCube)
            throw new BlitzRuntimeException("Texture is not a cube map");
        var graphics = runtime.Graphics;
        graphics.FlushDrawing();             // pending 2D drawing into texture buffers must land before they are synced
        var buffers = TextureBuffers.Of(runtime);
        buffers.Sync();                      // drawing into texture buffers reaches the textures, under the render
        world.Time = runtime.Host.MilliSecs / 1000f;
        var position = e.GetPosition(global: true);
        if (e is CameraEntity camera)
            world.RenderCubeMap(graphics.OpenFrame(), tex, position, camera, hide: e);
        else
            world.RenderCubeMap(graphics.OpenFrame(), tex, position, hide: e);
        buffers.MarkRendered(tex, 0);
    }
}
