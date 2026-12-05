using System.Numerics;
using Bolt.Scene.Geom;

namespace Bolt.Scene;

// World.RenderCubeMap: the six views around a point drawn into a cube map's faces.
public sealed partial class World
{
    /// <summary>The camera the cube-map views are seen through: never in the entity tree, set up anew for each
    /// <see cref="RenderCubeMap(Frame, WorldTexture, Vector3, CameraEntity, Entity?)"/>.</summary>
    CameraEntity? _cubeCamera;

    /// <summary>
    /// Draws the world around <paramref name="position"/> into the six faces of frame 0 of <paramref name="cube"/>:
    /// each face is the picture a 90-degree square camera at <paramref name="position"/> sees in that face's direction
    /// (<see cref="CubeTexture.GetFaceView"/>, the views of Blitz3D's <c>SetCubeFace</c> example), cleared to black
    /// first, seeing 1 to 1000 without fog. Lighting, ambient light, wireframe and draw order are those of
    /// <see cref="Render"/>, with the current state (no tweening). Like <see cref="Render"/> it is called with a frame
    /// between <see cref="Frame"/>'s begin and end, any time before the cube is drawn: the frame's target, viewport,
    /// scissor and blend are as they were afterwards, and <see cref="TrianglesRendered"/> still counts the last
    /// <see cref="Render"/>.
    /// </summary>
    /// <param name="frame">The frame to draw with.</param>
    /// <param name="cube">A cube map (<see cref="WorldTexture.IsCube"/>).</param>
    /// <param name="position">The centre of the views, in world space.</param>
    /// <param name="hide">An entity not drawn, with its children (usually the object that shows the reflection); it is
    /// not changed.</param>
    /// <remarks>Whatever samples frame 0 of <paramref name="cube"/> is not drawn into it either (a draw cannot sample
    /// the cube it draws into): an entity or surface whose brush has the cube in a layer is left out of the faces, hidden
    /// or not. Mirrors are not drawn into the faces. Surfaces that show <see cref="SceneTexture"/> are, each face from a
    /// copy of that face; camera effects do not run in the faces, whatever camera gives the settings. Shadows are drawn
    /// as by <see cref="Render"/> (see <see cref="LightEntity.Shadows"/>), the six faces sharing one set of maps: a
    /// directional light's cascades are fitted around <paramref name="position"/> (each holds everything its end depth
    /// reaches from any face), and spot and point maps are made or reused for the frame. The faces' render targets (with
    /// depth) are made by the first call and kept with the texture.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="frame"/> or <paramref name="cube"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="cube"/> is not a cube map, or <paramref name="hide"/>
    /// belongs to another world.</exception>
    /// <exception cref="ObjectDisposedException"><paramref name="cube"/> is gone or <paramref name="hide"/> was
    /// freed.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="cube"/> was made without a graphics device, or this is
    /// called from inside a camera effect of this world (<see cref="Effect"/>).</exception>
    public void RenderCubeMap(Frame frame, WorldTexture cube, Vector3 position, Entity? hide = null) =>
        RenderCubeMapCore(frame, cube, position, settings: null, hide);

    /// <summary>
    /// <see cref="RenderCubeMap(Frame, WorldTexture, Vector3, Entity?)"/> seen with <paramref name="camera"/>'s range
    /// (<see cref="CameraEntity.Near"/>, <see cref="CameraEntity.Far"/>), fog (mode, colour, range) and clearing
    /// (<see cref="CameraEntity.ClearRgb"/>; <see cref="CameraEntity.ClearColorEnabled"/> false keeps each face's
    /// pixels where nothing is drawn). Its position, rotation, viewport, zoom and projection are not used, and depth is
    /// always cleared. The camera need not be visible.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="camera"/> is null, and as the other overload.</exception>
    /// <exception cref="ArgumentException"><paramref name="camera"/> belongs to another world, and as the other overload.</exception>
    /// <exception cref="ObjectDisposedException"><paramref name="camera"/> was freed, and as the other overload.</exception>
    /// <exception cref="InvalidOperationException">As the other overload.</exception>
    public void RenderCubeMap(Frame frame, WorldTexture cube, Vector3 position, CameraEntity camera, Entity? hide = null)
    {
        ArgumentNullException.ThrowIfNull(camera);
        RenderCubeMapCore(frame, cube, position, camera, hide);
    }

    void RenderCubeMapCore(Frame frame, WorldTexture cube, Vector3 position, CameraEntity? settings, Entity? hide)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(cube);
        _renderer?.ThrowIfRunningAfterPass();
        var list = BuildCubeMapList(cube, position, settings, hide);
        (_renderer ??= new WorldRenderer(this)).RenderCubeMap(frame, list, cube);
    }

    /// <summary>What <see cref="RenderCubeMap(Frame, WorldTexture, Vector3, CameraEntity, Entity?)"/> draws: one camera
    /// pass per face in <see cref="CubeFace"/> order, each through the cube camera from <paramref name="position"/>,
    /// without <paramref name="hide"/>'s subtree, and the lights.</summary>
    internal RenderList BuildCubeMapList(WorldTexture cube, Vector3 position, CameraEntity? settings, Entity? hide)
    {
        ArgumentNullException.ThrowIfNull(cube);
        if (!cube.IsCube) throw new ArgumentException("The texture is not a cube map (TextureFlags.CubeMap).", nameof(cube));
        _ = cube.CubeFrames;   // throws when the texture is gone
        if (settings is not null)
        {
            settings.ThrowIfFreed();
            if (settings.World != this) throw new ArgumentException("The camera belongs to another world.", nameof(settings));
        }
        if (hide is not null)
        {
            hide.ThrowIfFreed();
            if (hide.World != this) throw new ArgumentException("The entity to hide belongs to another world.", nameof(hide));
        }
        var camera = CubeCamera(cube.Width, settings);
        Span<BTransform> views = stackalloc BTransform[6];
        for (var f = 0; f < 6; f++)
        {
            var t = Matrix4x4.Transpose(CubeTexture.GetFaceView((CubeFace)f));   // rows: right, up, centre
            t.Translation = position;
            views[f] = BTransform.FromNumerics(t);
        }
        return RenderListBuilder.BuildViews(this, camera, views, hide);
    }

    /// <summary>The cube camera set up for faces of <paramref name="size"/> pixels from <paramref name="settings"/>
    /// (range, fog, clear colour and switch) or the defaults.</summary>
    CameraEntity CubeCamera(int size, CameraEntity? settings)
    {
        var c = _cubeCamera ??= new CameraEntity(this);   // not attached: no entity of the tree
        c.SetViewport(0, 0, size, size);
        c.Zoom = 1;
        c.Projection = CameraProjection.Perspective;
        c.ClearDepthEnabled = true;
        c.Near = settings?.Near ?? 1;
        c.Far = settings?.Far ?? 1000;
        c.Fog = settings?.Fog ?? FogMode.None;
        c.FogRgb = settings?.FogRgb ?? Vector3.Zero;
        c.FogNear = settings?.FogNear ?? 1;
        c.FogFar = settings?.FogFar ?? 1000;
        c.ClearRgb = settings?.ClearRgb ?? Vector3.Zero;
        c.ClearColorEnabled = settings?.ClearColorEnabled ?? true;
        return c;
    }
}
