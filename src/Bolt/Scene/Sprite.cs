using System.Numerics;
using Bolt.Scene.Collision;
using Bolt.Scene.Geom;

namespace Bolt.Scene;

/// <summary>How a <see cref="Sprite"/> turns to the camera (Blitz3D's <c>SpriteViewMode</c>, same numbers). A value
/// outside the named ones is kept as given and draws as <see cref="Fixed"/>, as in Blitz3D.</summary>
public enum SpriteViewMode
{
    /// <summary>Faces the camera, turning and rolling with it (the default).</summary>
    Free = 1,

    /// <summary>Keeps the entity's own orientation: seen only from the front.</summary>
    Fixed = 2,

    /// <summary>The camera's facing direction replaces the entity's z axis; its y axis stays in the sprite's plane
    /// (Blitz3D's "upright": tree style).</summary>
    Upright = 3,

    /// <summary>Turned by the camera's yaw only, on top of the entity's own orientation (Blitz3D's "upright 2").</summary>
    UprightYaw = 4,
}

/// <summary>
/// A flat quad drawn facing the camera (blitz3d/sprite.cpp): a model with no surfaces of its own, drawn as a 2x2
/// square (x and y -1..1 before its <see cref="ScaleX"/>/<see cref="ScaleY"/>) built per camera from its
/// <see cref="ViewMode"/>, <see cref="Rotation"/>, scale and handle. Colour, alpha, blend, effects and textures are the
/// model's (the entity brush), and it is queued as any model (opaque or far-to-near transparent by its blend). Made by
/// <see cref="World.CreateSprite(Entity?)"/> and <see cref="World.LoadSprite"/>.
/// </summary>
/// <remarks>As in Blitz3D, polygon collisions and picks never hit a sprite (sprite.cpp has no <c>collide</c>), and the
/// surface list stays empty: the quad is not a mesh a program can edit.</remarks>
public sealed class Sprite : Model
{
    SpriteViewMode _viewMode = SpriteViewMode.Free;
    float _rotationDegrees;
    float _rot, _xScale = 1, _yScale = 1;      // sprite.cpp rot, xscale, yscale (rot in radians)
    float _rRot, _rXScale, _rYScale;           // sprite.cpp r_rot, r_xscale, r_yscale: captured, then drawn
    float _xHandle, _yHandle;

    /// <summary>sprite.cpp <c>Sprite()</c>.</summary>
    internal Sprite(World world) : base(world)
    {
        world.SpriteQuads.AddSprite();
    }

    /// <summary>sprite.cpp copy constructor: view mode, handle, rotation and scale; not captured.</summary>
    Sprite(Sprite source) : base(source)
    {
        _viewMode = source._viewMode;
        _xHandle = source._xHandle;
        _yHandle = source._yHandle;
        _rotationDegrees = source._rotationDegrees;
        _rot = source._rot;
        _xScale = source._xScale;
        _yScale = source._yScale;
        World.SpriteQuads.AddSprite();
    }

    private protected override Entity Clone() => new Sprite(this);

    /// <summary>Not a mesh model (Blitz3D's <c>Sprite</c> has no <c>getMeshModel</c>): in view by its position.</summary>
    internal override bool IsMeshModel => false;

    /// <inheritdoc/>
    public override Sprite Copy(Entity? parent = null) => (Sprite)base.Copy(parent);

    /// <summary>Releases the brush (as a model), then this sprite's share of the world's quad.</summary>
    private protected override void OnFreed()
    {
        Cleanup.All(() => base.OnFreed(), World.SpriteQuads.RemoveSprite);
    }

    /// <summary>Blitz3D's <c>SpriteViewMode</c>; <see cref="SpriteViewMode.Free"/> by default.</summary>
    public SpriteViewMode ViewMode
    {
        get { ThrowIfFreed(); return _viewMode; }
        set { ThrowIfFreed(); _viewMode = value; }
    }

    /// <summary>Blitz3D's <c>RotateSprite</c>: the roll of the quad in its own plane, in degrees as given (drawn
    /// with <c>angle * dtor</c> radians, as bbRotateSprite stores it); 0 by default.</summary>
    public float Rotation
    {
        get { ThrowIfFreed(); return _rotationDegrees; }
        set
        {
            ThrowIfFreed();
            _rotationDegrees = value;
            _rot = value * BGeom.DegToRad;
        }
    }

    /// <summary>The x half of Blitz3D's <c>ScaleSprite</c>: the half-width of the quad; 1 by default.</summary>
    public float ScaleX
    {
        get { ThrowIfFreed(); return _xScale; }
        set { ThrowIfFreed(); _xScale = value; }
    }

    /// <summary>The y half of Blitz3D's <c>ScaleSprite</c>: the half-height of the quad; 1 by default.</summary>
    public float ScaleY
    {
        get { ThrowIfFreed(); return _yScale; }
        set { ThrowIfFreed(); _yScale = value; }
    }

    /// <summary>The x half of Blitz3D's <c>HandleSprite</c>: the point of the quad placed at the entity's position,
    /// in the quad's own units before scaling (-1 left edge, 1 right edge); 0 by default.</summary>
    public float HandleX
    {
        get { ThrowIfFreed(); return _xHandle; }
        set { ThrowIfFreed(); _xHandle = value; }
    }

    /// <summary>The y half of Blitz3D's <c>HandleSprite</c> (-1 bottom edge, 1 top edge); 0 by default.</summary>
    public float HandleY
    {
        get { ThrowIfFreed(); return _yHandle; }
        set { ThrowIfFreed(); _yHandle = value; }
    }

    // ------------------------------------------------------------------ capture, tween, draw (sprite.cpp)

    /// <summary>sprite.cpp <c>capture</c>: the model's state, then rotation and scale.</summary>
    internal override void Capture()
    {
        base.Capture();
        _rRot = _rot;
        _rXScale = _xScale;
        _rYScale = _yScale;
    }

    /// <summary>sprite.cpp <c>beginRender</c>: the model's alpha tween, then rotation and scale tweened from the
    /// captured ones into the same fields, so a second render with a tween below 1 before the next capture starts
    /// from the first one's values (as in Blitz3D). Always true: a sprite at alpha 0 is still drawn (and counted in
    /// <see cref="World.TrianglesRendered"/>).</summary>
    private protected override bool BeginRender(float tween)
    {
        base.BeginRender(tween);
        if (tween == 1 || !IsCaptured)
        {
            _rRot = _rot;
            _rXScale = _xScale;
            _rYScale = _yScale;
        }
        else
        {
            _rRot = (_rot - _rRot) * tween + _rRot;
            _rXScale = (_xScale - _rXScale) * tween + _rXScale;
            _rYScale = (_yScale - _rYScale) * tween + _rYScale;
        }
        return true;
    }

    /// <summary>The rotation and scale <see cref="BeginRender"/> left (sprite.cpp <c>r_rot</c>, <c>r_xscale</c>,
    /// <c>r_yscale</c>), which the next tweened render starts from: read and put back around the views of
    /// <see cref="World.RenderCubeMap(Frame, WorldTexture, Vector3, Entity?)"/>, which are no render of the world's
    /// cameras and must not move them.</summary>
    internal (float Rotation, float XScale, float YScale) TweenState
    {
        get => (_rRot, _rXScale, _rYScale);
        set => (_rRot, _rXScale, _rYScale) = value;
    }

    /// <summary>sprite.cpp <c>render</c> for one camera (after model.cpp <c>doAutoFade</c>): nothing when it fades
    /// out or its four corners are outside the view; otherwise one item, queued by the entity brush's blend, drawing
    /// the world's shared quad (<see cref="SpriteQuad"/>) through the view mode's matrix with the handle folded in,
    /// with the winding swapped in a reflected pass.</summary>
    private protected override void CollectDrawItems(RenderCollector collector)
    {
        var t = collector.RenderTform(this);
        if (!AutoFadeAlpha(collector.Eye, t.V, out var alpha)) return;

        t.M = ViewMatrix(t.M, collector.CameraTform.M);
        Span<BVector> verts = stackalloc BVector[4];
        Corners(t, verts);
        if (!collector.WorldFrustum.Cull(verts)) return;

        var combined = collector.Combined;
        SpriteDrawSource.Combine(this, alpha, combined);
        // verts[k] = t * (corner - handle) = t.M * corner + (t.V - t.M * handle): the shared quad through this matrix
        var draw = new BTransform(t.M, t.V - t.M * new BVector(_xHandle, _yHandle, 0));
        collector.Add(collector.IsReflected ? SpriteDrawSource.Reflected : SpriteDrawSource.Front, null, combined.Blend,
            alpha, draw.ToNumerics());
    }

    /// <summary>sprite.cpp <c>render</c>'s matrix: the view mode applied to the render matrix <paramref name="m"/>
    /// for a camera with matrix <paramref name="camera"/>, then the roll and the scale (the drawn ones).</summary>
    BMatrix ViewMatrix(BMatrix m, BMatrix camera)
    {
        if (_viewMode == SpriteViewMode.Free)
        {
            m = camera;
        }
        else if (_viewMode == SpriteViewMode.Upright)
        {
            m.K = camera.K;
            m.Orthogonalize();
        }
        else if (_viewMode == SpriteViewMode.UprightYaw)
        {
            m = BMatrix.FromYaw(camera.Yaw()) * m;
        }
        return m * BMatrix.FromRoll(_rRot) * BMatrix.Scale(_rXScale, _rYScale, 1);
    }

    /// <summary>sprite.cpp <c>verts[0..3]</c>: top left, top right, bottom right, bottom left of the quad through
    /// <paramref name="t"/>, the handle subtracted first.</summary>
    void Corners(BTransform t, Span<BVector> verts)
    {
        verts[0] = t * new BVector(-1 - _xHandle, 1 - _yHandle, 0);
        verts[1] = t * new BVector(1 - _xHandle, 1 - _yHandle, 0);
        verts[2] = t * new BVector(1 - _xHandle, -1 - _yHandle, 0);
        verts[3] = t * new BVector(-1 - _xHandle, -1 - _yHandle, 0);
    }

    /// <summary>Sprites have no surfaces: nothing to hit (Blitz3D's <c>Sprite</c> keeps <c>Object::collide</c>).</summary>
    private protected override bool HitTest(in HitQuery query, ref HitResult result) => false;

    /// <summary>Frees the world's shared quad meshes (made again when next drawn).</summary>
    private protected override void ReleaseGraphics() => World.SpriteQuads.ReleaseMeshes();
}

/// <summary>Draws a sprite's item: the world's shared quad (<see cref="SpriteQuad"/>), front or reflected winding, and
/// the sprite's entity brush with the item's alpha (model.cpp enqueues a sprite with its render brush alone).</summary>
internal sealed class SpriteDrawSource : IDrawSource
{
    /// <summary>A camera's own pass: triangles 0,1,2 and 0,2,3.</summary>
    public static readonly SpriteDrawSource Front = new(reflected: false);

    /// <summary>A reflected (mirror) pass: triangles 0,2,1 and 0,3,2.</summary>
    public static readonly SpriteDrawSource Reflected = new(reflected: true);

    /// <summary>The default brush, combined with the entity's: gives the entity brush alone (brush.cpp
    /// <c>Brush(a,b)</c> with a white, opaque, untextured <c>a</c>). Never changed.</summary>
    static readonly Brush Plain = new();

    readonly bool _reflected;

    SpriteDrawSource(bool reflected) => _reflected = reflected;

    /// <summary>The render state of <paramref name="sprite"/> at <paramref name="alpha"/> into
    /// <paramref name="into"/>.</summary>
    public static void Combine(Sprite sprite, float alpha, CombinedBrush into) =>
        Plain.Combine(sprite.BrushState, alpha, into, sways: false);

    public void Combine(in DrawItem item, CombinedBrush into) => Combine((Sprite)item.Entity, item.Alpha, into);

    public Mesh GetMesh(in DrawItem item, out int triangles)
    {
        triangles = 2;
        return item.Entity.World.SpriteQuads.GetMesh(_reflected);
    }
}

/// <summary>
/// The quad every sprite of a world draws (sprite.cpp shares one mesh among all sprites too): sprite.cpp's four
/// corners and texture coordinates, white, with no normal, in two engine meshes, one per winding. Made on first draw;
/// freed by <see cref="World.ReleaseGraphics"/> (made again on the next draw) and when the world's last sprite goes.
/// </summary>
internal sealed class SpriteQuad
{
    /// <summary>sprite.cpp's corners (-1,1), (1,1), (1,-1), (-1,-1) with <c>tex_coords0..3</c> in both sets.</summary>
    internal static readonly Vertex3D[] Vertices =
    [
        Vertex(-1, 1, 0, 0),
        Vertex(1, 1, 1, 0),
        Vertex(1, -1, 1, 1),
        Vertex(-1, -1, 0, 1),
    ];

    /// <summary>sprite.cpp <c>setTriangle</c> for a camera's own pass.</summary>
    internal static readonly uint[] FrontIndices = [0, 1, 2, 0, 2, 3];

    /// <summary>sprite.cpp <c>setTriangle</c> when <c>rc.isReflected()</c>.</summary>
    internal static readonly uint[] ReflectedIndices = [0, 2, 1, 0, 3, 2];

    Mesh? _front, _reflected;
    int _sprites;

    static Vertex3D Vertex(float x, float y, float u, float v) => new()
    {
        Position = new Vector3(x, y, 0),
        Normal = Vector3.Zero,
        Color = Color.White,
        TexCoord0 = new Vector2(u, v),
        TexCoord1 = new Vector2(u, v),
    };

    /// <summary>Whether either engine mesh exists (for tests).</summary>
    internal bool HasMeshes => _front is not null || _reflected is not null;

    /// <summary>The number of live sprites of the world (for tests).</summary>
    internal int Sprites => _sprites;

    /// <summary>The engine mesh of one winding, made if need be (needs the graphics device).</summary>
    public Mesh GetMesh(bool reflected)
    {
        ref var mesh = ref reflected ? ref _reflected : ref _front;
        if (mesh is { IsDisposed: false }) return mesh;
        return mesh = Mesh.Create(Vertices, reflected ? ReflectedIndices : FrontIndices);
    }

    public void AddSprite() => _sprites++;

    /// <summary>One sprite fewer; the last frees the meshes (sprite.cpp <c>freeIndex</c>).</summary>
    public void RemoveSprite()
    {
        if (--_sprites == 0) ReleaseMeshes();
    }

    /// <summary>Frees both meshes, both even if one throws.</summary>
    public void ReleaseMeshes()
    {
        var (front, reflected) = (_front, _reflected);
        (_front, _reflected) = (null, null);
        Cleanup.All(() => front?.Dispose(), () => reflected?.Dispose());
    }
}
