using System.Numerics;
using Bolt.Scene.Geom;

namespace Bolt.Scene;

/// <summary>
/// An entity the world is seen through, as Blitz3D's camera (blitz3d/camera.cpp and the camera commands of
/// bbruntime/bbblitz3d.cpp): a viewport in pixels of the target, clear colour and switches, near and far range, zoom,
/// projection and fog. It looks along its own +Z axis.
/// </summary>
/// <remarks>Copying a camera gives a <see cref="Pivot"/>, as in Blitz3D. A camera with a zero-size viewport, or
/// with <see cref="CameraProjection.None"/>, draws nothing.</remarks>
public sealed partial class CameraEntity : Entity
{
    int _vpX, _vpY, _vpWidth, _vpHeight;
    BFrustum? _frustum;      // camera.cpp local_frustum, rebuilt when zoom, range or viewport change
    float _frustumWidth, _frustumHeight;

    /// <summary>A camera with <paramref name="world"/>'s <see cref="World.DefaultViewport"/>
    /// (bbCreateCamera takes the current viewport of the graphics buffer), or following the target when the world's
    /// default viewport was never set.</summary>
    internal CameraEntity(World world) : base(world)
    {
        if (world.DefaultViewportPixels is { } v) SetViewport(v.X, v.Y, v.Width, v.Height);
        else FollowsTarget = true;
    }

    /// <summary>True while the viewport was never set: the camera was made before the world's
    /// <see cref="World.DefaultViewport"/> was set and <see cref="SetViewport"/> was not called since. Such a camera
    /// draws into the whole target: each <see cref="World.Render"/> sets its viewport to the target's size (0,0,0,0
    /// before the first render).</summary>
    public bool FollowsTarget
    {
        get { ThrowIfFreed(); return field; }
        private set;
    }

    /// <summary>For a camera that <see cref="FollowsTarget"/>: the viewport becomes the whole target.</summary>
    internal void FollowTarget(int width, int height)
    {
        if (!FollowsTarget || (_vpX, _vpY, _vpWidth, _vpHeight) == (0, 0, width, height)) return;
        (_vpX, _vpY, _vpWidth, _vpHeight) = (0, 0, width, height);
        _frustum = null;
    }

    private protected override Entity Clone() => new Pivot(this);

    /// <summary>The viewport in pixels of the target the world is drawn into (Blitz3D's <c>CameraViewport</c>);
    /// see <see cref="SetViewport"/>.</summary>
    public Rect Viewport
    {
        get { ThrowIfFreed(); return new Rect(_vpX, _vpY, _vpWidth, _vpHeight); }
    }

    /// <summary>Blitz3D's <c>CameraViewport</c>: where on the target the camera draws, in pixels.</summary>
    public void SetViewport(int x, int y, int width, int height)
    {
        ThrowIfFreed();
        (_vpX, _vpY, _vpWidth, _vpHeight) = (x, y, width, height);
        _frustum = null;
        FollowsTarget = false;
    }

    /// <summary>The colour the viewport is cleared to, 1 = full in each channel (Blitz3D's <c>CameraClsColor</c>
    /// divided by 255); black by default. Clearing writes 8-bit colour, so each channel is clamped to 0..1 there.</summary>
    public Vector3 ClearRgb
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    }

    /// <summary><see cref="ClearRgb"/> as an 8-bit colour: setting it sets <see cref="ClearRgb"/> to each channel
    /// times 1/255, as Blitz3D's <c>CameraClsColor</c> (alpha ignored); reading it clamps to 0..1 and rounds.</summary>
    public Color ClearColor
    {
        get => Color.FromRgb(ClearRgb);
        set => ClearRgb = Brush.ToVector(value);
    }

    /// <summary>Whether the viewport's colour is cleared before drawing (Blitz3D's <c>CameraClsMode</c>); true by
    /// default.</summary>
    public bool ClearColorEnabled
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    } = true;

    /// <summary>Whether the viewport's depth is cleared before drawing; true by default.</summary>
    public bool ClearDepthEnabled
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    } = true;

    /// <summary>The near distance (Blitz3D's <c>CameraRange</c>); 1 by default. At or below 0 the camera draws nothing
    /// (see <see cref="Camera.Near"/>).</summary>
    public float Near
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; _frustum = null; }
    } = 1;

    /// <summary>The far distance; 1000 by default. Equal to <see cref="Near"/>, the camera draws nothing.</summary>
    public float Far
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; _frustum = null; }
    } = 1000;

    /// <summary>The zoom (Blitz3D's <c>CameraZoom</c>): the view is <c>2 / Zoom</c> wide at distance 1; 1 by
    /// default (90 degrees across).</summary>
    public float Zoom
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; _frustum = null; }
    } = 1;

    /// <summary>The projection (Blitz3D's <c>CameraProjMode</c>). Values other than the named ones project as
    /// <see cref="CameraProjection.Perspective"/>, as in Blitz3D.</summary>
    public CameraProjection Projection
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    } = CameraProjection.Perspective;

    /// <summary>The fog (Blitz3D's <c>CameraFogMode</c>); none by default.</summary>
    public FogMode Fog
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    }

    /// <summary>The fog colour, 1 = full in each channel (Blitz3D's <c>CameraFogColor</c> divided by 255); black by
    /// default. The fog is drawn with 8-bit colour (<see cref="Camera.FogColor"/>), so each channel is clamped to 0..1
    /// there.</summary>
    public Vector3 FogRgb
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    }

    /// <summary><see cref="FogRgb"/> as an 8-bit colour: setting it sets <see cref="FogRgb"/> to each channel times
    /// 1/255, as Blitz3D's <c>CameraFogColor</c> (alpha ignored); reading it clamps to 0..1 and rounds.</summary>
    public Color FogColor
    {
        get => Color.FromRgb(FogRgb);
        set => FogRgb = Brush.ToVector(value);
    }

    /// <summary>Where the fog starts (Blitz3D's <c>CameraFogRange</c>); 1 by default.</summary>
    public float FogNear
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    } = 1;

    /// <summary>Where the fog is full; 1000 by default.</summary>
    public float FogFar
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    } = 1000;

    /// <summary>camera.cpp <c>getFrustum</c>: the view volume in camera space; at the near distance it is
    /// <c>Near * 2 / Zoom</c> wide and as high times the viewport's height/width.</summary>
    internal BFrustum Frustum
    {
        get
        {
            ThrowIfFreed();
            if (_frustum is null)
            {
                var ar = (float)_vpHeight / _vpWidth;
                _frustumWidth = Near * 2 / Zoom;
                _frustumHeight = Near * 2 / Zoom * ar;
                _frustum = new BFrustum(Near, Far, _frustumWidth, _frustumHeight);
            }
            return _frustum;
        }
    }

    /// <summary>The camera's enabled camera effects, in the order they run; read once per camera pass. Empty while
    /// the engine has no camera effects; settable so that the renderer's after-pass hook can be tested without them.</summary>
    internal IReadOnlyList<object> EffectsForRender { get; set; } = [];

    /// <summary>Whether <paramref name="pass"/>, a pass of this camera, goes through the renderer's
    /// <see cref="ScenePicture"/>: the camera has an enabled camera effect (<see cref="EffectsForRender"/>) or the pass
    /// has an item that shows the scene texture (<see cref="CameraPass.SceneItems"/>). Otherwise the pass is drawn
    /// straight into its target and no scene picture is made. (Camera effects do not run in cube-map renders: there a
    /// pass with effects only makes none either.)</summary>
    internal bool NeedsScenePicture(CameraPass pass) => EffectsForRender.Count > 0 || pass.SceneItems.Count > 0;

    /// <summary>Whether this camera draws: not <see cref="CameraProjection.None"/> (camera.cpp
    /// <c>beginRenderFrame</c>) and a viewport with a positive width and height (a smaller one has nothing to
    /// draw into).</summary>
    internal bool Draws => Projection != CameraProjection.None && _vpWidth > 0 && _vpHeight > 0;

    /// <summary>Blitz3D's <c>CameraProject</c>: the world point projected onto the viewport, as X and Y in pixels
    /// from the viewport's top left corner and Z = the camera's near distance; null for a point behind the camera
    /// or beyond the far distance (Blitz3D's <c>ProjectedX/Y/Z</c> are then 0). Orthographic cameras project every
    /// point. Uses the camera's current transform (not a tweened one).</summary>
    public Vector3? Project(Vector3 point)
    {
        ThrowIfFreed();
        var v = WorldTform.Inverse() * BVector.FromNumerics(point);
        var f = Frustum;
        if (Projection == CameraProjection.Orthographic)
        {
            return new Vector3((v.X / _frustumWidth + .5f) * _vpWidth, (.5f - v.Y / _frustumHeight) * _vpHeight, Near);
        }
        if (v.Z > 0)
        {
            var fr = +f.GetPlane(BFrustum.PlaneFar).D;
            if (v.Z <= fr)
            {
                var nr = Near;
                return new Vector3(
                    (v.X * nr / v.Z / _frustumWidth + .5f) * _vpWidth,
                    (.5f - v.Y * nr / v.Z / _frustumHeight) * _vpHeight, nr);
            }
        }
        return null;
    }

    /// <summary>Blitz3D's <c>EntityInView</c>: whether <paramref name="entity"/> may be in this camera's view
    /// volume. For a mesh model (<see cref="Model.IsMeshModel"/>), any corner of its mesh's box (an empty mesh's box
    /// spans +-10000000, so it is always in view); for any other entity, a sprite or plane included, its position. Ignores hiding and the projection mode, as Blitz3D does; a
    /// zero-size viewport sees nothing.</summary>
    public bool IsInView(Entity entity)
    {
        ThrowIfFreed();
        entity.ThrowIfFreed();
        var inverse = WorldTform.Inverse();
        if (entity is Model { IsMeshModel: true } model)
        {
            var b = model.Mesh.Box;
            var t = inverse * model.WorldTform;
            Span<BVector> p = stackalloc BVector[8];
            for (var k = 0; k < 8; ++k) p[k] = t * b.Corner(k);
            return Frustum.Cull(p);
        }
        return Frustum.Cull([inverse * entity.WorldTform.V]);
    }
}
