using System.Numerics;
using Bolt.Scene.Geom;

namespace Bolt.Scene;

/// <summary>One thing to draw: a model's surface, or a part of another entity kind, with what the renderer needs to
/// draw it in its place.</summary>
/// <param name="Entity">The entity it belongs to.</param>
/// <param name="Source">Gives the renderer the engine mesh, the render state and the per-draw extras at draw time.</param>
/// <param name="Part">What of the entity it is, for <paramref name="Source"/>: a model's <see cref="Scene.Surface"/>;
/// for another kind whatever it chooses (a chunk, per-camera data), or null.</param>
/// <param name="Depth">How it uses the depth buffer (blitz3d/world.cpp <c>setZMode</c>: ordered entities
/// <see cref="DepthMode.None"/>, unordered opaque <see cref="DepthMode.TestAndWrite"/>, unordered transparent
/// <see cref="DepthMode.Test"/>).</param>
/// <param name="Transparent">Whether it is in Blitz3D's transparent queue (<see cref="Blend"/> is not
/// <see cref="MaterialBlend.Replace"/>).</param>
/// <param name="Alpha">The entity's alpha for this draw: for a model <see cref="Model.Alpha"/> after render tweening
/// and auto fade (model.cpp <c>render_brush</c>); it multiplies the surface brush's alpha.</param>
/// <param name="Blend">The blend it is drawn with: for a model's surface the surface brush combined with the model's
/// (<see cref="Brush.CombinedBlend"/>).</param>
/// <param name="Transform">Its render transform (tweened), row vectors as <see cref="Entity.WorldMatrix"/>; identity
/// for geometry built in world space.</param>
internal readonly record struct DrawItem(
    Entity Entity, IDrawSource Source, object? Part, DepthMode Depth, bool Transparent, float Alpha,
    MaterialBlend Blend, Matrix4x4 Transform)
{
    /// <summary><see cref="Entity"/> as the model, for an item of a model's surface.</summary>
    public Model Model => (Model)Entity;

    /// <summary><see cref="Part"/> as the surface, for an item of a model's surface.</summary>
    public Surface Surface => (Surface)Part!;
}

/// <summary>
/// What the renderer asks of a draw item at draw time, in this order: <see cref="Combine"/> (the render state),
/// <see cref="GetMesh"/>, <see cref="GetExtras"/>. One instance may serve many items (the item says which part).
/// Internal: an extension point for entity kinds inside the engine assembly, not public API.
/// </summary>
internal interface IDrawSource
{
    /// <summary>The engine mesh to draw for <paramref name="item"/>, made or refreshed here if need be, and how many
    /// of its triangles are drawn (counted in <see cref="World.TrianglesRendered"/>).</summary>
    Mesh GetMesh(in DrawItem item, out int triangles);

    /// <summary>The render state of <paramref name="item"/> (brush.cpp's combined brush: colour, alpha, shininess,
    /// blend, effects, texture layers) into <paramref name="into"/>, which is reused from item to item: set every
    /// field. The renderer turns it into the mesh layer's material and draws with its
    /// <see cref="CombinedBrush.Blend"/>.</summary>
    void Combine(in DrawItem item, CombinedBrush into);

    /// <summary>Per-draw extras for <paramref name="item"/>: bone matrices and a morph factor; none by
    /// default.</summary>
    DrawExtras GetExtras(in DrawItem item) => default;
}

/// <summary>Per-draw extras of a draw item (<see cref="IDrawSource.GetExtras"/>).</summary>
/// <param name="Bones">Bone matrices for a skinned mesh; empty for an ordinary one.</param>
/// <param name="Morph">The blend towards a morphed mesh's second frame, 0..1; 0 for an ordinary one.</param>
internal readonly record struct DrawExtras(ReadOnlyMemory<Matrix4x4> Bones, float Morph)
{
    /// <summary>Whether there is nothing beyond an ordinary draw.</summary>
    public bool IsNone => Bones.IsEmpty && Morph == 0;
}

/// <summary>A draw item that may cast shadows (<see cref="RenderCollector.CollectCasters"/>), with the world-space box
/// around its entity (or chunk), which the shadow pass culls against each shadow map's volume.</summary>
/// <param name="Item">The item, drawn into the maps as the camera pass would draw it, depth only.</param>
/// <param name="Min">The box's minimum corner, world space.</param>
/// <param name="Max">The box's maximum corner, world space.</param>
internal readonly record struct CasterItem(DrawItem Item, Vector3 Min, Vector3 Max);

/// <summary>One camera to render, in order.</summary>
/// <param name="Camera">The camera (its viewport, clear switches, projection and fog apply).</param>
/// <param name="Transform">Its render transform (tweened); the view matrix is its inverse.</param>
/// <param name="Items">What it draws, in drawing order, before <see cref="SceneItems"/>.</param>
/// <param name="Casters">What may cast shadows for this camera, from the same entities as <paramref name="Items"/> but
/// not culled against the camera's view; null when no visible light casts shadows (nothing is collected). The list is the
/// world's and reused by its next render list (<see cref="CasterListPool"/>).</param>
/// <param name="ClipPlane">The world plane beyond which it draws nothing (<see cref="CameraEntity.ClipSurface"/> at its
/// render transform, <see cref="CameraEntity.ClipPlaneOf"/>); null for none. Shadow maps ignore it: a caster beyond
/// the plane still casts.</param>
internal sealed record CameraPass(CameraEntity Camera, Matrix4x4 Transform, IReadOnlyList<DrawItem> Items,
    IReadOnlyList<CasterItem>? Casters = null, Vector4? ClipPlane = null)
{
    /// <summary>What is drawn after a copy of the picture is taken for the world's <see cref="World.SceneTexture"/>:
    /// first the items whose combined brush shows it (far to near by the entity's distance to the eye, entities at one
    /// distance in creation order, an entity's own items as it queued them); then the transparent items that none of
    /// them may stand in front of (the line from the eye to the entity's position does not pass through their world
    /// boxes), far to near; then the ordered entities below 0. Each keeps the depth mode its queue gave it. Empty for
    /// most passes: then <see cref="Items"/> holds everything.</summary>
    public IReadOnlyList<DrawItem> SceneItems { get; init; } = [];
}

/// <summary>A pass drawn for a camera before its own pass (world.cpp draws each mirror's reflected view before the
/// camera's): <paramref name="Pass"/> is what it draws, for <paramref name="Camera"/>, on behalf of
/// <paramref name="Source"/>.</summary>
internal sealed record PrePass(CameraEntity Camera, Entity Source, CameraPass Pass);

/// <summary>One light, with its render transform (tweened): position = translation, direction = third row.</summary>
internal readonly record struct LightItem(LightEntity Light, Matrix4x4 Transform);

/// <summary>
/// What one render of a <see cref="World"/> draws: the cameras in order, each with its draw items in order, the
/// pre-passes, and the lights (all cameras share them). Plain data with no GPU types, built by
/// <see cref="World.BuildRenderList"/>.
/// </summary>
internal sealed class RenderList
{
    public RenderList(IReadOnlyList<CameraPass> cameras, IReadOnlyList<LightItem> lights,
        IReadOnlyList<PrePass>? prePasses = null)
    {
        Cameras = cameras;
        Lights = lights;
        PrePasses = prePasses ?? [];
    }

    /// <summary>The cameras to render, in order.</summary>
    public IReadOnlyList<CameraPass> Cameras { get; }

    /// <summary>Every visible light in entity-tree order (not limited to <see cref="World.MaxLights"/>: the renderer
    /// takes the first ones).</summary>
    public IReadOnlyList<LightItem> Lights { get; }

    /// <summary>The passes drawn before a camera's own, in order, each naming its camera: per camera, one reflected
    /// pass per visible <see cref="Mirror"/> in entity order.</summary>
    public IReadOnlyList<PrePass> PrePasses { get; }

    /// <summary>True when no camera renders: nothing is drawn or cleared.</summary>
    public bool IsEmpty => Cameras.Count == 0;
}

/// <summary>
/// What an entity kind's <c>CollectDrawItems</c> sees: the render (tween, render transforms), the camera being built
/// (its transform, eye and frustum), and <see cref="Add"/> to contribute draw items, which take Blitz3D's queues by
/// their blend (world.cpp <c>render(Model*)</c>, model.cpp <c>enqueue</c>/<c>renderQueue</c>). Internal: an extension
/// point for entity kinds inside the engine assembly, not public API.
/// </summary>
internal sealed class RenderCollector
{
    readonly Dictionary<Entity, BTransform> _renderTforms = [];

    // the camera being built
    List<DrawItem> _items = null!;
    BFrustum _worldFrustum = null!;

    // the entity being asked
    Entity? _entity;
    DepthMode _opaqueDepth, _transparentDepth;

    /// <summary>The transparent items of the entity being asked, then of every queued entity of this camera.</summary>
    readonly List<DrawItem> _transparent = [];

    // items showing the scene texture: taken out of both queues, per entity (TakeSceneItems)
    readonly TextureData? _sceneTexture;
    readonly CombinedBrush _sceneCheck = new();
    readonly List<DrawItem> _scene = [];
    readonly List<(int Start, int End, float Distance, long CreationIndex)> _sceneGroups = [];
    readonly List<BBox> _sceneBoxes = [];
    BBox _sceneBox;                      // the world box of the scene items of the entity being asked
    BBox _partBox;                       // the box of the part last asked about by InView, in the space of _partTform
    BTransform _partTform;
    bool _partInWorld;                   // _partBox is already in world space (a sprite's corners)

    /// <param name="tween">The render's tween.</param>
    /// <param name="sceneTexture">The world's scene texture when something may show it
    /// (<see cref="World.ShownSceneTexture"/>): items whose combined brush shows it are kept apart
    /// (<see cref="TakeSceneItems"/>). Null: no item is looked at.</param>
    internal RenderCollector(float tween, TextureData? sceneTexture = null)
    {
        Tween = tween;
        _sceneTexture = sceneTexture;
    }

    /// <summary>The render's tween: 1 draws the current state, 0 the state at the last <see cref="World.Capture"/>.</summary>
    public float Tween { get; }

    /// <summary>The camera being built.</summary>
    public CameraEntity Camera { get; private set; } = null!;

    /// <summary>The camera's render transform (reflected in a mirror's pre-pass).</summary>
    public BTransform CameraTform { get; private set; }

    /// <summary>The eye: the camera's render position.</summary>
    public BVector Eye => CameraTform.V;

    /// <summary>The camera's view frustum in world space.</summary>
    public BFrustum WorldFrustum => _worldFrustum;

    /// <summary>Whether this pass is seen in a mirror (triangle winding flipped): a mirror's pass of a camera, or the own
    /// pass of a camera marked by <see cref="Entity.MirrorOf"/> (not a mirror's pass of that camera).</summary>
    public bool IsReflected { get; private set; }

    /// <summary>A scratch combined brush for working out a blend before <see cref="Add"/>.</summary>
    public CombinedBrush Combined { get; } = new();

    /// <summary>object.cpp <c>getRenderTform</c>: the world transform at tween 1 or when not captured, otherwise the
    /// parent's render transform times the tweened local transform. Computed once per render.</summary>
    public BTransform RenderTform(Entity e)
    {
        if (_renderTforms.TryGetValue(e, out var t)) return t;
        if (Tween == 1 || !e.IsCaptured)
        {
            t = e.WorldTform;
        }
        else
        {
            t = e.TweenedLocalTform(Tween);
            if (e.Parent is { } parent) t = RenderTform(parent) * t;
        }
        _renderTforms[e] = t;
        return t;
    }

    /// <summary>Whether a part of the entity being asked whose box is <paramref name="localBox"/> in the space of
    /// <paramref name="tform"/> may be in view: for the camera, frustum.cpp's cull of the box against the camera's
    /// frustum moved into that space. While casters are collected (<see cref="CollectCasters"/>) everything is "in
    /// view" (each shadow map culls for itself), and the box, in world space, goes with the items added next.</summary>
    public bool InView(BBox localBox, in BTransform tform)
    {
        (_partBox, _partTform, _partInWorld) = (localBox, tform, false);
        if (_casters is null) return new BFrustum(_worldFrustum, tform.Inverse()).Cull(localBox);
        var world = tform * localBox;
        (_casterMin, _casterMax) = (world.A.ToNumerics(), world.B.ToNumerics());
        return true;
    }

    /// <summary><see cref="InView(BBox, in BTransform)"/> for world-space points around a part (a sprite's
    /// corners).</summary>
    public bool InView(ReadOnlySpan<BVector> worldPoints)
    {
        var box = new BBox(worldPoints[0]);
        for (var k = 1; k < worldPoints.Length; k++) box.Update(worldPoints[k]);
        (_partBox, _partInWorld) = (box, true);
        if (_casters is null) return _worldFrustum.Cull(worldPoints);
        (_casterMin, _casterMax) = (box.A.ToNumerics(), box.B.ToNumerics());
        return true;
    }

    /// <summary>Adds a draw item of the entity being asked: into the opaque queue when <paramref name="blend"/> is
    /// <see cref="MaterialBlend.Replace"/>, otherwise the transparent one. Each queue of an entity is drawn last item
    /// first, as model.cpp <c>renderQueue</c> pops it. While casters are collected, a caster item instead (see
    /// <see cref="CollectCasters"/> for which).</summary>
    /// <param name="source">What the renderer asks at draw time.</param>
    /// <param name="part">What of the entity the item is, for <paramref name="source"/>.</param>
    /// <param name="blend">The blend it is drawn with; decides the queue.</param>
    /// <param name="alpha">The entity's alpha for this draw.</param>
    /// <param name="transform">The item's world matrix (row vectors).</param>
    public void Add(IDrawSource source, object? part, MaterialBlend blend, float alpha, in Matrix4x4 transform)
    {
        var entity = _entity ?? throw new InvalidOperationException("Draw items are added while an entity is asked.");
        if (_casters is { } casters)
        {
            // blended surfaces cast only when the program said this entity casts; a surface showing the scene texture
            // casts as any other (the caster pass draws depth only)
            if (blend == MaterialBlend.Replace || entity.CastsShadowsSet)
                casters.Add(new CasterItem(new DrawItem(entity, source, part, DepthMode.TestAndWrite, false, alpha, blend,
                    transform), _casterMin, _casterMax));
            return;
        }
        var item = blend == MaterialBlend.Replace
            ? new DrawItem(entity, source, part, _opaqueDepth, false, alpha, blend, transform)
            : new DrawItem(entity, source, part, _transparentDepth, true, alpha, blend, transform);
        if (_sceneTexture is not null && ShowsTheSceneTexture(item))
        {
            _scene.Add(item);
            var world = _partInWorld ? _partBox : _partTform * _partBox;
            if (_sceneBox.Empty) _sceneBox = world;
            else
            {
                _sceneBox.Update(world.A);
                _sceneBox.Update(world.B);
            }
        }
        else if (item.Transparent) _transparent.Add(item);
        else _items.Add(item);
    }

    /// <summary>Whether the combined brush of <paramref name="item"/> has the scene texture's picture in a layer.</summary>
    bool ShowsTheSceneTexture(in DrawItem item)
    {
        var c = _sceneCheck;
        item.Source.Combine(item, c);
        var shows = false;
        for (var k = 0; k < c.LayerCount && k < Brush.MaxTextures && !shows; k++)
            shows = Brush.HasPicture(c, k) && ReferenceEquals(c.Textures[k]!.Data, _sceneTexture);
        c.ClearTextures();
        return shows;
    }

    /// <summary>Starts a camera's pass into <paramref name="items"/>.</summary>
    internal void BeginCamera(CameraEntity camera, BTransform cameraTform, bool reflected, List<DrawItem> items)
    {
        Camera = camera;
        CameraTform = cameraTform;
        IsReflected = reflected;
        _worldFrustum = new BFrustum(camera.Frustum, cameraTform);
        _items = items;
        _transparent.Clear();
        _scene.Clear();
        _sceneGroups.Clear();
        _sceneBoxes.Clear();
    }

    /// <summary>world.cpp <c>render(Model*)</c> for <paramref name="entity"/>: its opaque items go to the camera's
    /// list, last first; its transparent items, last first, stay queued from the returned start to the end of
    /// <see cref="Transparent"/>.</summary>
    internal int Collect(Entity entity, DepthMode opaqueDepth, DepthMode transparentDepth)
    {
        (_entity, _opaqueDepth, _transparentDepth) = (entity, opaqueDepth, transparentDepth);
        int opaqueStart = _items.Count, transparentStart = _transparent.Count, sceneStart = _scene.Count;
        _sceneBox = new BBox();
        try
        {
            entity.AddDrawItems(this);
        }
        finally
        {
            _entity = null;
        }
        _items.Reverse(opaqueStart, _items.Count - opaqueStart);
        _transparent.Reverse(transparentStart, _transparent.Count - transparentStart);
        if (_scene.Count > sceneStart)
        {
            _scene.Reverse(sceneStart, _scene.Count - sceneStart);
            _sceneGroups.Add((sceneStart, _scene.Count, Eye.Distance(RenderTform(entity).V), entity.CreationIndex));
            _sceneBoxes.Add(_sceneBox);
        }
        return transparentStart;
    }

    /// <summary>The items of this camera that show the scene texture: far to near by their entity's distance to the
    /// eye, as world.cpp sorts the transparent queue; entities at one distance in creation order; an entity's own items
    /// last added first, as its queues. Empty (no allocation) when there are none.</summary>
    internal List<DrawItem> TakeSceneItems()
    {
        if (_scene.Count == 0) return [];
        _sceneGroups.Sort((a, b) =>
        {
            var d = b.Distance.CompareTo(a.Distance);
            return d != 0 ? d : a.CreationIndex.CompareTo(b.CreationIndex);
        });
        var sorted = new List<DrawItem>(_scene.Count);
        foreach (var g in _sceneGroups)
            for (var i = g.Start; i < g.End; i++) sorted.Add(_scene[i]);
        _scene.Clear();
        _sceneGroups.Clear();
        _sceneBoxes.Clear();
        return sorted;
    }

    /// <summary>Whether something that shows the scene texture may stand between the eye and
    /// <paramref name="point"/>: the line from the eye to it passes through the world box of an entity's items that show
    /// it (or the point is inside one). False when nothing shows it.</summary>
    internal bool SceneTextureBefore(BVector point)
    {
        foreach (var box in _sceneBoxes)
            if (SegmentMeetsBox(Eye, point, box)) return true;
        return false;
    }

    static bool SegmentMeetsBox(BVector from, BVector to, BBox box)
    {
        if (box.Empty) return false;
        float t0 = 0, t1 = 1;
        return Slab(from.X, to.X - from.X, box.A.X, box.B.X) && Slab(from.Y, to.Y - from.Y, box.A.Y, box.B.Y)
            && Slab(from.Z, to.Z - from.Z, box.A.Z, box.B.Z);

        bool Slab(float start, float delta, float min, float max)
        {
            if (MathF.Abs(delta) < 1e-12f) return start >= min && start <= max;
            float a = (min - start) / delta, b = (max - start) / delta;
            if (a > b) (a, b) = (b, a);
            t0 = MathF.Max(t0, a);
            t1 = MathF.Min(t1, b);
            return t0 <= t1;
        }
    }

    /// <summary>Whether an item of this camera so far shows the scene texture.</summary>
    internal bool HasSceneItems => _scene.Count > 0;

    /// <summary>The queued transparent items of this camera.</summary>
    internal List<DrawItem> Transparent => _transparent;

    /// <summary>
    /// The items of <paramref name="entity"/> that may cast shadows for the camera being built, into
    /// <paramref name="into"/>, each with its world box: what the entity would draw for this camera (its fade by distance
    /// from the eye applies) but without culling against the camera's view. Of them, the items drawn without blending,
    /// or all when the program set <see cref="Entity.CastsShadows"/> on the entity (<see cref="Entity.CastsShadowsSet"/>).
    /// The caller picks the entities that may cast.
    /// </summary>
    internal void CollectCasters(Entity entity, List<CasterItem> into)
    {
        (_entity, _casters) = (entity, into);
        try
        {
            entity.AddDrawItems(this);
        }
        finally
        {
            (_entity, _casters) = (null, null);
        }
    }

    /// <summary>Whether casters are being collected (<see cref="CollectCasters"/>): nothing is culled against the
    /// camera.</summary>
    public bool CollectingCasters => _casters is not null;

    List<CasterItem>? _casters;   // set while casters are collected
    Vector3 _casterMin, _casterMax;
}

/// <summary>blitz3d/world.cpp <c>World::render</c> without the drawing: which entities, items, cameras and lights,
/// in which order, with the render transforms of object.cpp <c>beginRender</c>/<c>getRenderTform</c>. Each entity
/// that may draw contributes its own items (<see cref="Entity"/>'s <c>CollectDrawItems</c>).</summary>
internal sealed class RenderListBuilder
{
    readonly float _tween;
    readonly RenderCollector _collector;

    RenderListBuilder(World world, float tween)
    {
        _tween = tween;
        _collector = new RenderCollector(tween, world.ShownSceneTexture);
    }

    public static RenderList Build(World world, float tween) => new RenderListBuilder(world, tween).Build(world);

    RenderList Build(World world)
    {
        var (lights, cameras, ordered, unordered, mirrors, _) = Classify(world, hide: null);
        var passes = new List<CameraPass>(cameras.Count);
        var prePasses = new List<PrePass>();
        var casters = AnyCastsShadows(lights, world.MaxLights);
        world.CasterLists.Reset();
        foreach (var camera in cameras)
        {
            AddMirrorPasses(camera, mirrors, ordered, unordered, prePasses);
            passes.Add(RenderCamera(camera, _collector.RenderTform(camera), reflected: false, ordered, unordered,
                casters ? world.CasterLists.Rent() : null));
        }
        return new RenderList(passes, lights, prePasses);
    }

    /// <summary>Whether one of the lights in use (the first <paramref name="maxLights"/>, as the renderer takes them)
    /// casts shadows: only then are casters collected.</summary>
    static bool AnyCastsShadows(List<LightItem> lights, int maxLights)
    {
        for (var i = 0; i < lights.Count && i < maxLights; i++)
            if (lights[i].Light.Shadows) return true;
        return false;
    }

    /// <summary>Whether <paramref name="e"/> (an unordered entity that may draw) may cast shadows: a model, MD2 model or
    /// terrain whose <see cref="Entity.CastsShadows"/> is on; a sprite only when the program set it; never a plane
    /// (mirrors and ordered entities never get here).</summary>
    static bool MayCast(Entity e) =>
        e is Model and not Plane && e.CastsShadows && (e is not Sprite || e.CastsShadowsSet);

    /// <summary>The passes of <paramref name="camera"/> seen from each of <paramref name="views"/> in turn (the faces
    /// of <see cref="World.RenderCubeMap(Frame, WorldTexture, Vector3, Entity?)"/>, or the camera's own place for
    /// <see cref="CameraEntity.RenderTo"/>), at the current state (tween 1), leaving out <paramref name="hide"/> and its
    /// descendants (which still cast shadows: they are only left out of the picture); the camera need not be visible,
    /// the world's own cameras are not drawn and there are no mirror pre-passes. The state a
    /// sprite keeps from render to render for tweening (<see cref="Sprite.TweenState"/>) is as it was afterwards, so
    /// the views do not change what the next tweened <see cref="World.Render"/> draws.</summary>
    public static RenderList BuildViews(World world, CameraEntity camera, ReadOnlySpan<BTransform> views, Entity? hide)
    {
        var b = new RenderListBuilder(world, 1);
        List<(Sprite Sprite, (float, float, float) State)>? sprites = null;
        foreach (var root in world.Roots)
            foreach (var e in root.SelfAndDescendants())
                if (e is Sprite s) (sprites ??= []).Add((s, s.TweenState));
        try
        {
            var (lights, _, ordered, unordered, _, hidden) = b.Classify(world, hide);
            var passes = new List<CameraPass>(views.Length);
            // casters for the first view only: every view is seen from the same place, and the shadow maps are made once
            // for all of them (a cube map's faces share them)
            var casters = AnyCastsShadows(lights, world.MaxLights);
            world.CasterLists.Reset();
            for (var v = 0; v < views.Length; v++)
                passes.Add(b.RenderCamera(camera, views[v], reflected: false, ordered, unordered,
                    casters && v == 0 ? world.CasterLists.Rent() : null, casters && v == 0 ? b.Prepared(hidden) : null));
            return new RenderList(passes, lights);
        }
        finally
        {
            if (sprites is not null)
                foreach (var (s, state) in sprites) s.TweenState = state;
        }
    }

    /// <summary>The visible entities by kind: lights, drawing cameras (in order), and the entities that may draw this
    /// render (<see cref="Entity.PrepareRender"/>), ordered (sorted) and unordered; <paramref name="hide"/> and its
    /// descendants are left out; those of them that are visible are given as Hidden, not prepared (they may still cast
    /// shadows: see <see cref="Prepared"/>; null without <paramref name="hide"/>).</summary>
    (List<LightItem> Lights, List<CameraEntity> Cameras, List<Entity> Ordered, List<Entity> Unordered,
        List<Mirror> Mirrors, List<Entity>? Hidden) Classify(World world, Entity? hide)
    {
        var visible = new List<Entity>();
        foreach (var root in world.Roots) root.CollectVisible(visible);
        List<Entity>? hidden = null;
        if (hide is not null)
        {
            var left = hide.SelfAndDescendants().ToHashSet();
            hidden = visible.FindAll(left.Contains);
            visible.RemoveAll(left.Contains);
        }

        var lights = new List<LightItem>();
        var cameras = new List<CameraEntity>();
        var ordered = new List<Entity>();
        var unordered = new List<Entity>();
        var mirrors = new List<Mirror>();
        foreach (var e in visible)
        {
            switch (e)
            {
                case LightEntity light:
                    lights.Add(new LightItem(light, _collector.RenderTform(light).ToNumerics()));
                    break;
                case CameraEntity camera:
                    if (camera.Draws) cameras.Add(camera);
                    break;
                case Mirror mirror:
                    mirrors.Add(mirror);
                    break;
                default:
                    if (!e.PrepareRender(_tween)) continue;
                    (e.Order != 0 ? ordered : unordered).Add(e);
                    break;
            }
        }

        // priority queues on getOrder(), highest first; equal orders in creation order (spec)
        cameras.Sort(ByOrderThenCreation);
        ordered.Sort(ByOrderThenCreation);
        return (lights, cameras, ordered, unordered, mirrors, hidden);
    }

    /// <summary>Of <paramref name="hidden"/> (see <see cref="Classify"/>), the entities that would be unordered and may
    /// draw this render, prepared (<see cref="Entity.PrepareRender"/>): left out of the picture, they still cast
    /// shadows. Only called when a light casts, so a render without shadows prepares nothing it does not draw.</summary>
    List<Entity>? Prepared(List<Entity>? hidden)
    {
        if (hidden is null) return null;
        var prepared = new List<Entity>();
        foreach (var e in hidden)
            if (e is not (LightEntity or CameraEntity or Mirror) && e.Order == 0 && e.PrepareRender(_tween))
                prepared.Add(e);
        return prepared;
    }

    /// <summary>world.cpp <c>render(float)</c>: before a camera's own pass, one reflected pass per mirror, in entity
    /// order (<see cref="Mirror.Reflect"/>).</summary>
    void AddMirrorPasses(CameraEntity camera, List<Mirror> mirrors, List<Entity> ordered, List<Entity> unordered,
        List<PrePass> prePasses)
    {
        foreach (var mirror in mirrors)
        {
            var reflected = Mirror.Reflect(_collector.RenderTform(mirror), _collector.RenderTform(camera));
            prePasses.Add(new PrePass(camera, mirror, RenderCamera(camera, reflected, reflected: true, ordered, unordered)));
        }
    }

    static int ByOrderThenCreation(Entity a, Entity b)
    {
        var c = b.Order.CompareTo(a.Order);
        return c != 0 ? c : a.CreationIndex.CompareTo(b.CreationIndex);
    }

    /// <summary>world.cpp <c>render(Camera*, Mirror*)</c>: the pass of <paramref name="camera"/> seen from
    /// <paramref name="camTform"/> (its own render transform, or reflected in a mirror); with a (cleared)
    /// <paramref name="casters"/> list, also the items of the unordered entities that may cast shadows, into it.</summary>
    CameraPass RenderCamera(CameraEntity camera, BTransform camTform, bool reflected, List<Entity> ordered,
        List<Entity> unordered, List<CasterItem>? casters = null, List<Entity>? castOnly = null)
    {
        var c = _collector;
        var eye = camTform.V;
        var items = new List<DrawItem>();
        // a camera marked by Entity.MirrorOf is a mirror image too, and its mirror's pass a mirror image of one
        c.BeginCamera(camera, camTform, reflected != camera.IsMirrored, items);
        var queued = new List<(int Start, int End, float Distance, long CreationIndex, Entity Entity)>();

        // ordered entities above 0, highest first: depth off, each one's transparent items straight after it
        var ord = 0;
        while (ord < ordered.Count && ordered[ord].Order > 0)
            RenderOrdered(ordered[ord++]);

        // unordered opaque items with depth, transparent ones queued
        foreach (var e in unordered)
        {
            var start = c.Collect(e, DepthMode.TestAndWrite, DepthMode.Test);
            var end = c.Transparent.Count;
            if (end > start) queued.Add((start, end, eye.Distance(c.RenderTform(e).V), e.CreationIndex, e));
        }

        // world.cpp flushTransparent: far to near by the distance of the entity's position to the eye. When something
        // shows the scene texture (drawn after a copy of the picture: World.SceneTexture), what of the queue it may
        // stand in front of is drawn before the copy, to be seen through it; the rest after it, so that a transparent
        // surface in front of water or glass is drawn over it.
        queued.Sort((a, b) =>
        {
            var d = b.Distance.CompareTo(a.Distance);
            return d != 0 ? d : a.CreationIndex.CompareTo(b.CreationIndex);
        });
        List<DrawItem>? after = null;
        foreach (var q in queued)
        {
            var behind = !c.HasSceneItems || c.SceneTextureBefore(c.RenderTform(q.Entity).V);
            var to = behind ? items : after ??= [];
            for (var i = q.Start; i < q.End; i++) to.Add(c.Transparent[i]);
        }
        c.Transparent.Clear();

        // ordered entities below 0, as those above; after what shows the scene texture when there is any
        var lateStart = items.Count;
        while (ord < ordered.Count)
            RenderOrdered(ordered[ord++]);

        if (casters is not null)
        {
            foreach (var e in unordered)
                if (MayCast(e)) c.CollectCasters(e, casters);
            if (castOnly is not null)   // left out of the picture (a cube map's hidden entity), not out of the shadows
                foreach (var e in castOnly)
                    if (MayCast(e)) c.CollectCasters(e, casters);
        }
        // what shows the scene texture was kept out of all of the above: drawn after the copy of the picture, then
        // the rest of the transparent queue and the ordered entities below 0 (CameraPass.SceneItems)
        var sceneItems = c.TakeSceneItems();
        if (sceneItems.Count > 0)
        {
            if (after is not null) sceneItems.AddRange(after);
            sceneItems.AddRange(items.GetRange(lateStart, items.Count - lateStart));
            items.RemoveRange(lateStart, items.Count - lateStart);
        }
        return new CameraPass(camera, camTform.ToNumerics(), items, casters,
            camera.ClipSurface is { } surface ? CameraEntity.ClipPlaneOf(c.RenderTform(surface).ToNumerics()) : null)
            { SceneItems = sceneItems };

        void RenderOrdered(Entity e)
        {
            var start = c.Collect(e, DepthMode.None, DepthMode.None);
            for (var i = start; i < c.Transparent.Count; i++) items.Add(c.Transparent[i]);
            c.Transparent.Clear();
        }
    }
}

/// <summary>The caster lists of a world's render lists (<see cref="CameraPass.Casters"/>), reused from build to build so
/// that collecting casters allocates no list per camera per frame once warm. A list handed out is valid until the next
/// <see cref="Reset"/>, which every render-list build begins with (a world builds one list at a time).</summary>
internal sealed class CasterListPool
{
    readonly List<List<CasterItem>> _lists = [];
    int _used;

    /// <summary>Takes back every list handed out, emptied (so they hold no entity).</summary>
    public void Reset()
    {
        for (var i = 0; i < _used; i++) _lists[i].Clear();
        _used = 0;
    }

    /// <summary>An empty list, the next one free.</summary>
    public List<CasterItem> Rent()
    {
        if (_used == _lists.Count) _lists.Add([]);
        return _lists[_used++];
    }
}
