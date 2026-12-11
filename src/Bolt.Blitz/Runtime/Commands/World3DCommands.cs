using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>The world and setup commands of bbblitz3d.cpp (RenderWorld, UpdateWorld, CaptureWorld, ClearWorld, AmbientLight,
/// WireFrame, AntiAlias, TrisRendered, ActiveTextures, Stats3D, the driver queries and the commands kept without effect),
/// plus the few creation and entity commands B1 needs to test with. Thin: the world layer does the work; <see cref="Blitz3DState"/> resolves handles
/// with Blitz3D's debug-mode messages. Graphics3D is in <see cref="GraphicsCommands"/>.</summary>
[BlitzCommands]
public static class World3DCommands
{
    /// <summary>HWTexUnits: 8, the texture layers the world layer has (Blitz3D 1.98 answers 8 on this machine too).</summary>
    const int TextureUnits = 8;

    /// <summary>GfxDriverCaps3D: 110, "all standard operations" and cubic environment mapping (Blitz3D 1.98 answers 110 on
    /// this machine too).</summary>
    const int DriverCaps = 110;

    static Blitz3DState S(BlitzRuntime runtime) => Blitz3DState.Of(runtime);

    // ----- rendering -----

    /// <summary>RenderWorld: the world drawn into the back buffer, whatever buffer is current (Blitz3D's scene always
    /// targets the back buffer; the manual: rendering to other buffers is not supported). Pending 2D drawing is sent
    /// first and 2D drawn afterwards lands on top (2D never tests depth). Origin, viewport, colours, font and the current
    /// buffer are untouched; the display's CPU copy becomes stale, so a following ReadPixel reads the 3D picture, and the
    /// display counts as changed for presenting. The world's clock (<see cref="World.Time"/>) is set from MilliSecs first:
    /// what moves by itself in the picture moves by the program's time.</summary>
    [BlitzCommand] public static void RenderWorld(BlitzRuntime runtime, float tween = 1)
    {
        var state = S(runtime);
        var world = state.World;
        var graphics = runtime.Graphics;
        graphics.FlushDrawing();             // pending 2D drawing into texture buffers must land before they are synced
        TextureBuffers.Of(runtime).Sync();   // drawing into texture buffers reaches the textures
        world.Time = WorldSeconds(runtime);
        world.Render(graphics.DrawInto(graphics.Back), tween);
        state.TrisRendered = world.TrianglesRendered;
        BlitzAudio.Of(runtime).Render(world);   // listener and emitted sounds follow their entities
    }

    /// <summary>The world's time for a render (RenderWorld, RenderCamera, RenderCubeMap), in seconds: the host's
    /// MilliSecs, or the window host's test clock when a test set one (<see cref="WindowHost.WorldClockForTests"/>).</summary>
    internal static float WorldSeconds(BlitzRuntime runtime) =>
        (runtime.Host is WindowHost { WorldClockForTests: { } clock } ? clock() : runtime.Host.MilliSecs) / 1000f;

    [BlitzCommand] public static void UpdateWorld(BlitzRuntime runtime, float elapsed_time = 1) => S(runtime).World.Update(elapsed_time);

    [BlitzCommand] public static void CaptureWorld(BlitzRuntime runtime) => S(runtime).World.Capture();

    [BlitzCommand] public static void ClearWorld(BlitzRuntime runtime, int entities = 1, int brushes = 1, int textures = 1) =>
        S(runtime).ClearWorld(entities != 0, brushes != 0, textures != 0);

    [BlitzCommand] public static int TrisRendered(BlitzRuntime runtime) => S(runtime).TrisRendered;

    /// <summary>ActiveTextures: the textures' pixels alive (see <see cref="TextureLoader.ActiveCount"/>); 0 without
    /// Graphics3D (bbActiveTextures has no 3D-mode check; closing the 3D mode frees every texture).</summary>
    [BlitzCommand] public static int ActiveTextures(BlitzRuntime runtime)
    {
        var state = S(runtime);
        return state.IsOpen ? state.World.Textures.ActiveCount : 0;
    }

    /// <summary>Stats3D: Blitz3D's collision and terrain statistics, which Bolt does not have yet: 0 for every type
    /// (bbStats3D has no checks; it reads past its ten numbers for a type outside 0..9).</summary>
    [BlitzCommand] public static float Stats3D(BlitzRuntime runtime, int type) => 0;

    // ----- settings -----

    [BlitzCommand] public static void AmbientLight(BlitzRuntime runtime, float red, float green, float blue) =>
        S(runtime).World.AmbientRgb = Blitz3DState.Rgb(red, green, blue);

    [BlitzCommand] public static void WireFrame(BlitzRuntime runtime, int enable) => S(runtime).World.Wireframe = enable != 0;

    /// <summary>AntiAlias: real multisampling on or off.</summary>
    [BlitzCommand] public static void AntiAlias(BlitzRuntime runtime, int enable) => S(runtime).World.Antialias = enable != 0;

    [BlitzCommand] public static void HWMultiTex(BlitzRuntime runtime, int enable) => NoEffect(runtime, nameof(HWMultiTex));
    [BlitzCommand] public static void Dither(BlitzRuntime runtime, int enable) => NoEffect(runtime, nameof(Dither));
    [BlitzCommand] public static void WBuffer(BlitzRuntime runtime, int enable) => NoEffect(runtime, nameof(WBuffer));

    static void NoEffect(BlitzRuntime runtime, string command)
    {
        var state = S(runtime);
        _ = state.World;
        state.WarnNoEffect(command);
    }

    [BlitzCommand] public static int HWTexUnits(BlitzRuntime runtime)
    {
        _ = S(runtime).World;
        return TextureUnits;
    }

    [BlitzCommand] public static int GfxDriverCaps3D(BlitzRuntime runtime)
    {
        _ = S(runtime).World;
        return DriverCaps;
    }

    // ----- creation (the rest of the entity, camera and light commands come with B2 and B5) -----

    /// <summary>CreateCamera: the new camera's viewport is the current buffer's 2D viewport (bbCreateCamera).</summary>
    [BlitzCommand] public static int CreateCamera(BlitzRuntime runtime, int parent = 0)
    {
        var state = S(runtime);
        var p = state.Parent(parent);
        var viewport = runtime.Graphics.Current.Viewport;
        state.World.SetDefaultViewport(viewport.Left, viewport.Top, viewport.Width, viewport.Height);
        return state.HandleOf(state.World.CreateCamera(p));
    }

    [BlitzCommand] public static int CreateLight(BlitzRuntime runtime, int type = 1, int parent = 0)
    {
        var state = S(runtime);
        var p = state.Parent(parent);
        return state.HandleOf(state.World.CreateLight((LightKind)type, p));
    }

    [BlitzCommand] public static int CreateCube(BlitzRuntime runtime, int parent = 0)
    {
        var state = S(runtime);
        var p = state.Parent(parent);
        return state.HandleOf(state.World.CreateCube(p));
    }

    [BlitzCommand] public static void PositionEntity(BlitzRuntime runtime, int entity, float x, float y, float z, int global = 0)
    {
        var e = S(runtime).Entity(entity);
        e.SetPosition(x, y, z, global != 0);
        EntityCommands.WarnIfNaN(runtime, nameof(PositionEntity), e);
    }

    [BlitzCommand] public static void TurnEntity(BlitzRuntime runtime, int entity, float pitch, float yaw, float roll, int global = 0)
    {
        var e = S(runtime).Entity(entity);
        e.Turn(pitch, yaw, roll, global != 0);
        EntityCommands.WarnIfNaN(runtime, nameof(TurnEntity), e);
    }

    [BlitzCommand] public static void EntityColor(BlitzRuntime runtime, int entity, float red, float green, float blue) =>
        S(runtime).Model(entity).Rgb = Blitz3DState.Rgb(red, green, blue);
}
