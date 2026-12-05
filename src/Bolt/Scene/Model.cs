using System.Collections.ObjectModel;
using System.Numerics;
using Bolt.Scene.Collision;
using Bolt.Scene.Geom;

namespace Bolt.Scene;

/// <summary>
/// An entity with a mesh: a list of <see cref="Surface"/>s, plus entity-wide drawing properties (colour, alpha,
/// shininess, blend, effects, textures, auto fade), as Blitz3D's mesh entity (blitz3d/meshmodel.cpp, model.cpp).
/// </summary>
/// <remarks>
/// <para>The mesh is shared by copies for good, as in Blitz3D: <see cref="Copy"/> gives a new entity on the same
/// surfaces, so editing the mesh through one changes all of them (use <see cref="MeshOps.CopyMesh"/> for an
/// independent mesh). The mesh lives until the last model sharing it is freed.</para>
/// <para>The entity properties live in the model's own brush, which is combined with each surface's brush when
/// drawing; <see cref="Paint"/> replaces it. A model and its instances (<see cref="Entity.CopyInstance"/>) have one
/// brush between them: what is set through one of them (<see cref="Rgb"/>, <see cref="Alpha"/>,
/// <see cref="Shininess"/>, <see cref="Blend"/>, <see cref="Effects"/>, <see cref="SetTexture"/>, <see cref="Paint"/>)
/// is set for all, and read back the same from all.</para>
/// <para>Kinds of model inside the engine (Blitz3D's sprites, planes, MD2 models) derive from it and draw their own
/// items instead of the surfaces by overriding <c>CollectDrawItems</c>; it cannot be derived from outside the
/// engine.</para>
/// </remarks>
public class Model : Entity
{
    MeshData? _mesh;   // null once freed (after being released)
    Brush? _brush;     // the model's own entity brush; null once freed, and while the model is in a group
    InstanceGroup? _group;   // the instance group the model is in, whose brush is then the entity brush; null for most

    /// <summary>True only for a model made by <see cref="World.CreateSphere"/>; a copy keeps it.</summary>
    internal bool MadeAsSphere { get; set; }

    /// <summary>The mesh's <see cref="MeshData.MadeAsCube"/>: copies share the mesh, so a copy keeps it, and an edit
    /// of the geometry through any of them clears it for all.</summary>
    internal bool MadeAsCube => Mesh.MadeAsCube;

    internal Model(World world) : base(world)
    {
        _mesh = new MeshData();
        _brush = new Brush();
    }

    /// <summary>model.cpp/meshmodel.cpp copy constructors: same mesh (one more reference), a copy of the brush and
    /// the auto fade.</summary>
    private protected Model(Model source) : base(source)
    {
        _brush = source.BrushState.Clone();
        _mesh = source.Mesh;
        _mesh.References++;
        AutoFadeNear = source.AutoFadeNear;
        AutoFadeFar = source.AutoFadeFar;
        HasAutoFade = source.HasAutoFade;
        CapturedAlpha = source.CapturedAlpha;
        MadeAsSphere = source.MadeAsSphere;
    }

    /// <summary>An instance of <paramref name="source"/> (<see cref="Entity.CopyInstance"/>): as a copy, but in
    /// <paramref name="group"/> (the source's), whose brush is its entity brush too.</summary>
    Model(Model source, InstanceGroup group) : base(source)
    {
        _mesh = source.Mesh;
        _mesh.References++;
        AutoFadeNear = source.AutoFadeNear;
        AutoFadeFar = source.AutoFadeFar;
        HasAutoFade = source.HasAutoFade;
        CapturedAlpha = source.CapturedAlpha;
        _shadows = group.Shadows;   // shared, not the copy the base constructor made
        _group = group;
        group.Join();
    }

    private protected override Entity Clone() => new Model(this);

    /// <summary>A plain model without bones gives a member of its instance group, which it starts if it is in none
    /// (the group takes over its entity brush). The kinds that draw something other than a shared mesh (sprites,
    /// planes, terrain) give a copy; so do a model with bones and an MD2 model, each of which needs its own pose,
    /// and the world is warned.</summary>
    private protected override Entity CloneInstance()
    {
        ThrowIfFreed();
        if (GetType() != typeof(Model))
        {
            if (this is Md2Model)
                World.Warn(InstanceGroup.Md2Key, "An instance of an MD2 model is an ordinary copy: each one needs its own " +
                    "animation frame, so they are not drawn together.");
            return Clone();
        }
        if (Mesh.Skin is not null)
        {
            World.Warn(InstanceGroup.SkinnedKey, "An instance of a model with bones is an ordinary copy: each one needs its own " +
                "pose, so they are not drawn together.");
            return Clone();
        }
        if (_group is null)
        {
            _group = new InstanceGroup(World, _brush!, _shadows);
            _brush = null;
        }
        return new Model(this, _group);
    }

    /// <inheritdoc/>
    public override Model CopyInstance(Entity? parent = null) => (Model)base.CopyInstance(parent);

    /// <summary>Whether this model shares its drawing properties with instances (<see cref="Entity.CopyInstance"/>):
    /// true for an instance and, from its first instance on, for the model it was made of. It stays true when the
    /// others are freed.</summary>
    public bool IsInstanced
    {
        get { ThrowIfFreed(); return _group is not null; }
    }

    /// <summary>The instance group the model is in, or null (also once freed).</summary>
    internal InstanceGroup? Group => _group;

    /// <inheritdoc/>
    public override Model Copy(Entity? parent = null) => (Model)base.Copy(parent);

    /// <summary>Releases the entity brush (or leaves the instance group, whose last member releases the shared one)
    /// and this model's share of the mesh, both even if one throws, and drops the references.</summary>
    private protected override void OnFreed()
    {
        var brush = _brush;
        var group = _group;
        var mesh = _mesh;
        _brush = null;
        _group = null;
        _mesh = null;
        Cleanup.All(() => brush?.Free(), () => group?.Leave(), () => mesh?.Release());
    }

    /// <summary>Whether this is a mesh model as Blitz3D's <c>getMeshModel()</c> answers it: true for a plain model
    /// (meshmodel.cpp), false for kinds whose surfaces are not what they draw (sprites, planes; Blitz3D's terrain and
    /// MD2 models also answer null). <see cref="CameraEntity.IsInView"/> uses the mesh box only for mesh models.</summary>
    internal virtual bool IsMeshModel => true;

    /// <summary>Whether this is a mesh model (<see cref="IsMeshModel"/>): its <see cref="Surfaces"/> are what it draws
    /// and mesh operations apply to it. False for sprites, planes and the copy of a terrain.</summary>
    public bool IsMesh => IsMeshModel;

    /// <summary>The shared mesh (for mesh operations and drawing).</summary>
    internal MeshData Mesh
    {
        get { ThrowIfFreed(); return _mesh!; }
    }

    /// <summary>meshmodel.cpp <c>MeshModel::collide</c>: the swept sphere against the mesh's triangle tree, the mesh
    /// placed by the query's transform. A kind that is not a mesh model (<see cref="IsMeshModel"/> false: in Blitz3D a
    /// plain <c>Model</c> or object, whose <c>collide</c> is false) is never hit here, whatever surfaces it has; such a
    /// kind with a shape of its own (terrain, planes) overrides this.</summary>
    private protected override bool HitTest(in HitQuery query, ref HitResult result) =>
        IsMeshModel && Mesh.Collider.Collide(query.Line, query.Radius, ref result, query.Transform);

    // ------------------------------------------------------------------ surfaces

    /// <summary>The surfaces in creation order (Blitz3D's <c>GetSurface</c> index - 1), shared with every copy.
    /// A live view: do not add surfaces while enumerating it.</summary>
    public IReadOnlyList<Surface> Surfaces => Mesh.View;

    /// <summary>Adds an empty surface with a copy of <paramref name="brush"/> (null: a default brush), as
    /// Blitz3D's <c>CreateSurface</c>.</summary>
    public Surface CreateSurface(Brush? brush = null) => Mesh.CreateSurface(brush);

    /// <summary>The first surface whose brush draws like <paramref name="brush"/> (Blitz3D's <c>FindSurface</c>:
    /// same colour, alpha and shininess bits, effective blend and effects, and texture frames), or null.</summary>
    public Surface? FindSurface(Brush brush)
    {
        ArgumentNullException.ThrowIfNull(brush);
        return Mesh.FindSurface(brush);
    }

    // ------------------------------------------------------------------ entity brush

    /// <summary>A new brush copying the entity's (Blitz3D's <c>GetEntityBrush</c>); it holds its own texture
    /// references, so free it when done.</summary>
    public Brush GetBrush() => BrushState.Clone();

    /// <summary>The entity's brush itself, not a copy, for drawing: the model's own, or its instance group's.</summary>
    internal Brush BrushState
    {
        get { ThrowIfFreed(); return _group?.Brush ?? _brush!; }
    }

    /// <summary>Replaces the entity's brush with a copy of <paramref name="brush"/> (Blitz3D's
    /// <c>PaintEntity</c>); for an instanced model (<see cref="IsInstanced"/>) that is the brush of all of them.</summary>
    public void Paint(Brush brush)
    {
        ThrowIfFreed();
        ArgumentNullException.ThrowIfNull(brush);
        var old = BrushState;
        var copy = brush.Clone();
        if (_group is { } group) group.Brush = copy;
        else _brush = copy;
        old.Free();
    }

    /// <summary>The entity colour, 1 = full in each channel (Blitz3D's <c>EntityColor</c> divided by 255); any value
    /// is kept, above 1 or negative. White by default.</summary>
    public Vector3 Rgb
    {
        get { return BrushState.Rgb; }
        set { BrushState.Rgb = value; }
    }

    /// <summary><see cref="Rgb"/> as an 8-bit colour: setting it sets <see cref="Rgb"/> to each channel times 1/255,
    /// as Blitz3D's <c>EntityColor</c> (alpha ignored: see <see cref="Alpha"/>); reading it clamps <see cref="Rgb"/>
    /// to 0..1 and rounds.</summary>
    public Color Color
    {
        get { return BrushState.Color; }
        set { BrushState.Color = value; }
    }

    /// <summary>Blitz3D's <c>EntityAlpha</c>: 1 opaque, 0 or less not drawn.</summary>
    public float Alpha
    {
        get { return BrushState.Alpha; }
        set { BrushState.Alpha = value; }
    }

    /// <summary>Blitz3D's <c>EntityShininess</c>.</summary>
    public float Shininess
    {
        get { return BrushState.Shininess; }
        set { BrushState.Shininess = value; }
    }

    /// <summary>Blitz3D's <c>EntityBlend</c> (same numbers; see <see cref="Bolt.Scene.Brush.Blend"/>). Values outside
    /// 0..3 are kept for reading back and draw unblended.</summary>
    public MaterialBlend Blend
    {
        get { return BrushState.Blend; }
        set { BrushState.Blend = value; }
    }

    /// <summary>Blitz3D's <c>EntityFX</c> (same bits; see <see cref="Bolt.Scene.Brush.Effects"/>).</summary>
    public MaterialEffects Effects
    {
        get { return BrushState.Effects; }
        set { BrushState.Effects = value; }
    }

    /// <summary>
    /// Swaying in the wind, for plants, without animation data: the amount (how far a vertex one world unit above the
    /// entity's origin moves sideways) and the speed (radians per second of <see cref="World.Time"/>); (0, 0), no sway,
    /// by default. Lives in the entity's brush (<see cref="Bolt.Scene.Brush.Sway"/>), so <see cref="GetBrush"/> and
    /// <see cref="Paint"/> carry it and copies keep it; instances (<see cref="Entity.CopyInstance"/>) share their
    /// group's brush, so setting it on any member sways them all, each by its own position. Each vertex moves along
    /// world X and Z by
    /// <c>amount * h * (sin a, sin a * cos a)</c>, h its height above the entity's origin in world units (after any
    /// animation; below the origin nothing moves) and <c>a = time * speed + 0.7 * x + 1.3 * z</c> with (x, z) the
    /// entity's world position, so neighbours differ (see <see cref="Material.Sway"/>).
    /// </summary>
    /// <remarks>
    /// Meshes, skinned meshes and MD2 models sway; a sprite, plane or terrain keeps the value but draws without it.
    /// The move exists only on the GPU: collisions, picks, bounding boxes and vertex read-back use the unmoved mesh.
    /// Culling uses the unmoved bounds too, so a strongly swaying plant at the very edge of the view can vanish a
    /// moment before its moved top leaves the picture.
    /// It depends on the entity's world matrix and the world's time only, so every camera, mirror and render pass sees
    /// the same motion.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">An amount or speed that is NaN, infinite or larger than
    /// <see cref="Material.MaxSway"/> (a million) either way (a negative amount is kept: it sways the other way).</exception>
    /// <exception cref="ObjectDisposedException">The entity was freed.</exception>
    public (float Amount, float Speed) Sway
    {
        get { return BrushState.Sway; }
        set { BrushState.Sway = value; }
    }

    /// <summary>Blitz3D's <c>EntityTexture</c>: frame <paramref name="frame"/> of <paramref name="texture"/> in
    /// layer <paramref name="layer"/> (0..7) of the entity's brush.</summary>
    public void SetTexture(WorldTexture texture, int frame = 0, int layer = 0)
    {
        BrushState.SetTexture(texture, frame, layer);
    }

    /// <summary>Blitz3D's <c>EntityAutoFade</c>: from distance <paramref name="near"/> to <paramref name="far"/>
    /// from the camera the entity fades out; beyond <paramref name="far"/> it is not drawn.</summary>
    public void AutoFade(float near, float far)
    {
        ThrowIfFreed();
        AutoFadeNear = near;
        AutoFadeFar = far;
        HasAutoFade = true;
    }

    /// <summary>model.cpp <c>captured_alpha</c>: the alpha at the last <see cref="World.Capture"/>, 1 before any
    /// (render tweening of alpha uses it even when the model was never captured).</summary>
    internal float CapturedAlpha { get; private set; } = 1;

    /// <summary>model.cpp <c>capture</c>: the transform and the alpha.</summary>
    internal override void Capture()
    {
        base.Capture();
        CapturedAlpha = Alpha;
    }

    /// <summary>model.cpp <c>tweened_alpha</c>: the alpha of the render being built (<see cref="BeginRender"/>).</summary>
    internal float TweenedAlpha { get; private set; }

    /// <summary>model.cpp <c>beginRender</c>: the alpha tweened from the captured one; false when it is not above
    /// 0 (the model is skipped for every camera).</summary>
    private protected override bool BeginRender(float tween)
    {
        var alpha = Alpha;
        if (tween != 1 && alpha != CapturedAlpha)
            alpha = (alpha - CapturedAlpha) * tween + CapturedAlpha;
        TweenedAlpha = alpha;
        return alpha > 0;
    }

    /// <summary>model.cpp <c>doAutoFade</c>: the model's alpha for a camera at <paramref name="eye"/>, or false
    /// when it fades out. <paramref name="position"/> is the model's render position.</summary>
    internal bool AutoFadeAlpha(BVector eye, BVector position, out float alpha)
    {
        alpha = TweenedAlpha;
        if (!HasAutoFade) return true;
        var d = eye.Distance(position);
        if (d >= AutoFadeFar) return false;
        if (d >= AutoFadeNear)
        {
            var t = 1 - (d - AutoFadeNear) / (AutoFadeFar - AutoFadeNear);
            alpha *= t;
            if (alpha <= 0) return false;
        }
        return true;
    }

    /// <summary>meshmodel.cpp <c>render</c>: nothing when the model fades out for this camera, or its cull box (or
    /// mesh box) is empty or outside the view; otherwise one item per surface with vertices and triangles, in
    /// surface order, each queued by the blend of its brush combined with the model's. A mesh with bones
    /// (<see cref="MeshData.Skin"/>) draws through <see cref="Animation.Bones"/>.</summary>
    private protected override void CollectDrawItems(RenderCollector collector)
    {
        var skin = Mesh.Skin;
        AddSurfaceItems(collector, skin is null ? SurfaceDrawSource.Instance : Animation.Bones.SourceFor(this, skin, collector));
    }

    /// <summary>The fade, cull and per-surface loop of <see cref="CollectDrawItems"/>, queueing each surface with
    /// <paramref name="source"/> (a skinned model passes its own).</summary>
    private protected void AddSurfaceItems(RenderCollector collector, IDrawSource source)
    {
        var tform = collector.RenderTform(this);
        if (!AutoFadeAlpha(collector.Eye, tform.V, out var alpha)) return;
        var mesh = Mesh;
        var box = mesh.CullBox.Empty ? mesh.Box : mesh.CullBox;
        if (box.Empty) return;
        if (!collector.InView(box, tform)) return;

        var matrix = tform.ToNumerics();
        var entityBrush = BrushState;
        var combined = collector.Combined;
        foreach (var surface in mesh.Surfaces)
        {
            if (surface.VertexCount == 0 || surface.TriangleCount == 0) continue;
            surface.BrushState.Combine(entityBrush, alpha, combined);
            collector.Add(source, surface, combined.Blend, alpha, matrix);
        }
    }

    /// <summary>Frees the engine mesh of every surface (shared with the copies; made again when next drawn).</summary>
    private protected override void ReleaseGraphics()
    {
        foreach (var s in Mesh.Surfaces) s.ReleaseGpuMesh();
    }

    /// <summary>Whether <see cref="AutoFade"/> has been called.</summary>
    public bool HasAutoFade { get; private set; }

    /// <summary>The near distance of <see cref="AutoFade"/>.</summary>
    public float AutoFadeNear { get; private set; }

    /// <summary>The far distance of <see cref="AutoFade"/>.</summary>
    public float AutoFadeFar { get; private set; }
}

/// <summary>Draws a model's surface (<see cref="DrawItem.Part"/>): the surface's engine mesh, and its brush
/// combined with the model's render brush (brush.cpp:58-80).</summary>
internal sealed class SurfaceDrawSource : IDrawSource
{
    public static readonly SurfaceDrawSource Instance = new();

    SurfaceDrawSource()
    {
    }

    public Mesh GetMesh(in DrawItem item, out int triangles)
    {
        var surface = item.Surface;
        var mesh = WorldRenderer.GpuMeshOf(surface);
        triangles = surface.GpuMeshTriangles;
        return mesh;
    }

    public void Combine(in DrawItem item, CombinedBrush into) =>
        item.Surface.BrushState.Combine(item.Model.BrushState, item.Alpha, into);
}

/// <summary>meshmodel.cpp <c>MeshModel::Rep</c>: the surfaces shared by a model and its copies, with Blitz3D's
/// change counter (for the normals cache) and cull box.</summary>
internal sealed class MeshData
{
    readonly List<Surface> _surfaces = [];

    public MeshData() => View = new ReadOnlyCollection<Surface>(_surfaces);

    public ReadOnlyCollection<Surface> View { get; }

    public List<Surface> Surfaces => _surfaces;

    /// <summary>The number of models sharing this mesh.</summary>
    public int References = 1;

    /// <summary>Blitz3D's <c>geom_changes</c>: bumped by every change of vertex positions or triangles.</summary>
    public int GeometryChanges;

    /// <summary>True from the end of <see cref="World.CreateCube"/> until the mesh's vertices or triangles are first
    /// edited (every such edit passes through the surface's geometry change, which clears it).</summary>
    internal bool MadeAsCube;

    /// <summary>Blitz3D's <c>norms_valid</c>: <see cref="GeometryChanges"/> when normals were last computed.</summary>
    public int NormalsValid = -1;

    /// <summary>Blitz3D's <c>MeshCullBox</c>; empty when not set.</summary>
    public BBox CullBox = new();

    /// <summary>The bones of a skinned mesh (meshmodel.cpp's <c>bone_tforms</c> in the shared rep, with the per-vertex
    /// bones of its surfaces), set by the <c>.b3d</c> loader; null for a mesh without bones. Shared by the copies, so
    /// they are skinned too, each by its own bones.</summary>
    public Loading.LoadedSkin? Skin;

    public Surface CreateSurface(Brush? brush)
    {
        var s = new Surface(this, brush);
        _surfaces.Add(s);
        return s;
    }

    public Surface? FindSurface(Brush brush)
    {
        foreach (var s in _surfaces)
            if (s.BrushState.DrawsLike(brush)) return s;
        return null;
    }

    BBox _box;
    int _boxValid;
    bool _boxBuilt;

    /// <summary>Built by <see cref="Box"/> (for tests: a second call without edits does not rescan).</summary>
    internal int BoxesBuilt;

    /// <summary>The box around every vertex (meshmodel.cpp <c>getBox</c>); empty without vertices. Kept until
    /// <see cref="GeometryChanges"/> moves on (every vertex position edit bumps it), so rendering does not rescan the
    /// vertices of every model for every camera.</summary>
    public BBox Box
    {
        get
        {
            if (_boxBuilt && _boxValid == GeometryChanges) return _box;
            var box = new BBox();
            foreach (var s in _surfaces)
                foreach (ref var v in s.Vertices)
                    box.Update(v.Coords);
            (_box, _boxValid, _boxBuilt) = (box, GeometryChanges, true);
            BoxesBuilt++;
            return box;
        }
    }

    /// <summary>Built by <see cref="Collider"/> (for tests: a second call without edits does not rebuild).</summary>
    internal int CollidersBuilt;

    MeshCollider? _collider;
    int _colliderValid = -1;

    /// <summary>meshmodel.cpp <c>getCollider</c>: the triangle tree, rebuilt only when
    /// <see cref="GeometryChanges"/> moved on since it was built.</summary>
    public MeshCollider Collider
    {
        get
        {
            if (_collider is null || _colliderValid != GeometryChanges)
            {
                _collider = new MeshCollider(this);
                _colliderValid = GeometryChanges;
                CollidersBuilt++;
            }
            return _collider;
        }
    }

    /// <summary>One model fewer; the last releases every surface (all of them even if one throws).</summary>
    public void Release()
    {
        if (--References > 0) return;
        _collider = null;
        Cleanup.ForEach(_surfaces, s => s.Release());
    }
}
