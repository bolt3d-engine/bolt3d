using System.Numerics;
using Bolt.World.Geom;

namespace Bolt.World;

/// <summary>How a camera projects (Blitz3D's <c>CameraProjMode</c>).</summary>
public enum CameraProjection
{
    /// <summary>The camera draws nothing.</summary>
    None = 0,

    /// <summary>Perspective projection (the default).</summary>
    Perspective = 1,

    /// <summary>Orthographic projection: the view volume is a box as wide and high as the perspective one is at the
    /// near distance.</summary>
    Orthographic = 2
}

/// <summary>A camera's fog (Blitz3D's <c>CameraFogMode</c>).</summary>
public enum CameraFogMode
{
    /// <summary>No fog (the default).</summary>
    None = 0,

    /// <summary>Fog growing linearly from <see cref="CameraEntity.FogNear"/> to <see cref="CameraEntity.FogFar"/>.</summary>
    Linear = 1
}

/// <summary>
/// An entity the world is seen through, as Blitz3D's camera (blitz3d/camera.cpp and the camera commands of
/// bbruntime/bbblitz3d.cpp): a viewport in pixels of the target, clear colour and switches, near and far range, zoom,
/// projection and fog. It looks along its own +Z axis.
/// </summary>
/// <remarks>Copying a camera gives a <see cref="Pivot"/>, as in Blitz3D. A camera with a zero-size viewport, or
/// with <see cref="CameraProjection.None"/>, draws nothing.</remarks>
public sealed class CameraEntity : Entity
{
    int _vpX, _vpY, _vpWidth, _vpHeight;
    BFrustum? _frustum;      // camera.cpp local_frustum, rebuilt when zoom, range or viewport change
    float _frustumWidth, _frustumHeight;

    /// <summary>A camera with <paramref name="world"/>'s <see cref="World.DefaultViewport"/>
    /// (bbCreateCamera takes the current viewport of the graphics buffer).</summary>
    internal CameraEntity(World world) : base(world)
    {
        var v = world.DefaultViewportPixels;
        SetViewport(v.X, v.Y, v.Width, v.Height);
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
    }

    /// <summary>The colour the viewport is cleared to, 0..1 per channel; black by default.</summary>
    public Vector3 ClearColor
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    }

    /// <summary>Blitz3D's <c>CameraClsColor</c>: channels in 0..255 (each times 1/255).</summary>
    public void SetClearColor(float red, float green, float blue) =>
        ClearColor = new Vector3(red * Brush.ColorScale, green * Brush.ColorScale, blue * Brush.ColorScale);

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

    /// <summary>The near distance (Blitz3D's <c>CameraRange</c>); 1 by default.</summary>
    public float Near
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; _frustum = null; }
    } = 1;

    /// <summary>The far distance; 1000 by default.</summary>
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
    public CameraProjection ProjectionMode
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    } = CameraProjection.Perspective;

    /// <summary>The fog (Blitz3D's <c>CameraFogMode</c>); none by default.</summary>
    public CameraFogMode FogMode
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    }

    /// <summary>The fog colour, 0..1 per channel; black by default.</summary>
    public Vector3 FogColor
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    }

    /// <summary>Blitz3D's <c>CameraFogColor</c>: channels in 0..255 (each times 1/255).</summary>
    public void SetFogColor(float red, float green, float blue) =>
        FogColor = new Vector3(red * Brush.ColorScale, green * Brush.ColorScale, blue * Brush.ColorScale);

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

    /// <summary>Whether this camera draws: not <see cref="CameraProjection.None"/> (camera.cpp
    /// <c>beginRenderFrame</c>) and a viewport with a positive width and height (a smaller one has nothing to
    /// draw into).</summary>
    internal bool Draws => ProjectionMode != CameraProjection.None && _vpWidth > 0 && _vpHeight > 0;

    /// <summary>Blitz3D's <c>CameraProject</c>: projects the world point onto the viewport and stores the result in
    /// <see cref="World.ProjectedX"/>, <see cref="World.ProjectedY"/> (pixels from the viewport's top left corner)
    /// and <see cref="World.ProjectedZ"/> (the near distance). A point behind the camera or beyond the far distance
    /// is not projected: all three become 0 and the result is false. Orthographic cameras project every point.
    /// Uses the camera's current transform (not a tweened one).</summary>
    public bool Project(Vector3 point)
    {
        ThrowIfFreed();
        var v = WorldTform.Inverse() * BVector.FromNumerics(point);
        var f = Frustum;
        if (ProjectionMode == CameraProjection.Orthographic)
        {
            World.Projected = new BVector((v.X / _frustumWidth + .5f) * _vpWidth, (.5f - v.Y / _frustumHeight) * _vpHeight, Near);
            return true;
        }
        if (v.Z > 0)
        {
            var fr = +f.GetPlane(BFrustum.PlaneFar).D;
            if (v.Z <= fr)
            {
                var nr = Near;
                World.Projected = new BVector(
                    (v.X * nr / v.Z / _frustumWidth + .5f) * _vpWidth,
                    (.5f - v.Y * nr / v.Z / _frustumHeight) * _vpHeight, nr);
                return true;
            }
        }
        World.Projected = new BVector();
        return false;
    }

    /// <summary>Blitz3D's <c>EntityInView</c>: whether <paramref name="entity"/> may be in this camera's view
    /// volume. For a model, any corner of its mesh's box (an empty mesh's box spans +-10000000, so it is always in
    /// view); for any other entity, its position. Ignores hiding and the projection mode, as Blitz3D does; a
    /// zero-size viewport sees nothing.</summary>
    public bool IsInView(Entity entity)
    {
        ThrowIfFreed();
        entity.ThrowIfFreed();
        var inverse = WorldTform.Inverse();
        if (entity is Model model)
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
