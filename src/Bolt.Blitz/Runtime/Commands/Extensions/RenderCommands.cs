using Bolt.Scene;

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

    /// <summary>RenderCamera camera, texture [, frame]: what the camera sees drawn into that frame of the texture, now
    /// (<see cref="CameraEntity.RenderTo"/>): its viewport in pixels of the texture, clipped to it (a camera made before
    /// any viewport was set uses the whole texture); hidden or not; what shows that frame of the texture and mirrors are
    /// left out. Pending 2D drawing is sent and drawing into texture buffers reaches the textures first (as RenderWorld);
    /// the world's clock is set from MilliSecs; afterwards the frame's buffer reads the picture. Nothing on the display
    /// changes. Errors: "Entity is not a camera", "Texture does not exist", "The scene texture cannot be drawn into",
    /// "Texture is a cube map" (RenderCubeMap draws those), "Texture frame out of range".</summary>
    [BlitzCommand] public static void RenderCamera(BlitzRuntime runtime, int camera, int texture, int frame = 0)
    {
        var state = Blitz3DState.Of(runtime);
        var world = state.World;
        var cam = state.Camera(camera);
        var tex = state.Texture(texture);
        if (tex.IsSceneTexture)
            throw new BlitzRuntimeException(SceneTextureIsNotDrawnInto);
        if (tex.IsCube)
            throw new BlitzRuntimeException("Texture is a cube map");
        if (frame < 0 || frame >= tex.FrameCount)
            throw new BlitzRuntimeException("Texture frame out of range");
        var graphics = runtime.Graphics;
        graphics.FlushDrawing();             // pending 2D drawing into texture buffers must land before they are synced
        var buffers = TextureBuffers.Of(runtime);
        buffers.Sync();                      // drawing into texture buffers reaches the textures, under the render
        world.Time = World3DCommands.WorldSeconds(runtime);
        cam.RenderTo(graphics.OpenFrame(), tex, frame);
        buffers.MarkRendered(tex, frame);
    }

    /// <summary>CameraClipPlane camera, surface: from the next render on, the camera draws nothing below the surface
    /// entity's local XZ plane (the plane through its position, its local +Y axis pointing to the side that is drawn;
    /// <see cref="CameraEntity.ClipSurface"/>), in its mirror passes and RenderCamera too. Any entity will do, hidden or
    /// not; moving or turning it moves the plane. Surface 0 switches clipping off, as does freeing the surface. Errors:
    /// "Entity is not a camera", "Entity does not exist".</summary>
    [BlitzCommand] public static void CameraClipPlane(BlitzRuntime runtime, int camera, int surface)
    {
        var state = Blitz3DState.Of(runtime);
        var cam = state.Camera(camera);
        cam.ClipSurface = surface == 0 ? null : state.Entity(surface);
    }

    /// <summary>The runtime error of every command that would draw into the scene texture (TextureBuffer, RenderCamera,
    /// SetCubeFace).</summary>
    internal const string SceneTextureIsNotDrawnInto = "The scene texture cannot be drawn into";

    /// <summary>SceneTexture(): the texture that shows the picture behind the surface being drawn
    /// (<see cref="World.SceneTexture"/>); the same handle every time until the 3D mode closes. Put it on an entity or a
    /// brush as any texture (TextureBlend, ScaleTexture, PositionTexture and RotateTexture apply): what shows it is drawn
    /// after everything else of its camera, far to near, from one copy of the picture so far, so two such surfaces do not
    /// show each other. The program does not own it: FreeTexture and ClearWorld leave it alone, and TextureBuffer,
    /// RenderCamera and SetCubeFace on it are the runtime error "The scene texture cannot be drawn into". TextureWidth
    /// and TextureHeight give the display's size (GraphicsWidth, GraphicsHeight).</summary>
    [BlitzCommand] public static int SceneTexture(BlitzRuntime runtime)
    {
        var state = Blitz3DState.Of(runtime);
        return state.Add(state.World.SceneTexture);
    }
}
