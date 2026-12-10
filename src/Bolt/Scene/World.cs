using System.Numerics;
using Bolt.Scene.Collision;
using Bolt.Scene.Geom;

namespace Bolt.Scene;

/// <summary>
/// A Blitz3D-style scene: a forest of <see cref="Entity"/> trees. Entities are created by the world and belong to
/// it until freed. Headless: nothing here needs a window.
/// </summary>
public sealed partial class World : IDisposable
{
    // Blitz3D's Entity::_orphans list: entities without a parent, in creation (or un-parenting) order.
    internal readonly List<Entity> Roots = [];

    /// <summary>The next <see cref="Entity.CreationIndex"/>.</summary>
    internal long NextCreationIndex;

    (int X, int Y, int Width, int Height)? _defaultViewport;

    /// <summary>An empty world.</summary>
    public World() => Collider = new CollideLoop(this);

    /// <summary>A snapshot of every live entity in tree order: each root in turn (oldest first), followed by its
    /// descendants depth first, children in order. Creating, freeing or re-parenting entities while enumerating it
    /// is safe; it does not follow those changes (an entity freed meanwhile is still listed, with
    /// <see cref="Entity.IsFreed"/> true).</summary>
    public IReadOnlyList<Entity> Entities
    {
        get
        {
            var all = new List<Entity>();
            foreach (var root in Roots) all.AddRange(root.SelfAndDescendants());
            return all;
        }
    }

    /// <summary>Creates a pivot (an entity with no shape) under <paramref name="parent"/>, or at the root.</summary>
    /// <exception cref="ObjectDisposedException"><paramref name="parent"/> has been freed.</exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    public Pivot CreatePivot(Entity? parent = null)
    {
        CheckNewParent(parent);
        var pivot = new Pivot(this);
        pivot.AttachTo(parent);
        return pivot;
    }

    /// <summary>Creates a model with an empty mesh (Blitz3D's <c>CreateMesh</c>) under <paramref name="parent"/>,
    /// or at the root.</summary>
    /// <exception cref="ObjectDisposedException"><paramref name="parent"/> has been freed.</exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    public Model CreateModel(Entity? parent = null)
    {
        CheckNewParent(parent);
        var model = new Model(this);
        model.AttachTo(parent);
        return model;
    }

    /// <summary>Creates a camera (Blitz3D's <c>CreateCamera</c>) under <paramref name="parent"/>, or at the root,
    /// with <see cref="DefaultViewport"/> as its viewport.</summary>
    /// <exception cref="ObjectDisposedException"><paramref name="parent"/> has been freed.</exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    public CameraEntity CreateCamera(Entity? parent = null)
    {
        CheckNewParent(parent);
        var camera = new CameraEntity(this);
        camera.AttachTo(parent);
        return camera;
    }

    /// <summary>Creates a light of <paramref name="kind"/> (Blitz3D's <c>CreateLight</c>) under
    /// <paramref name="parent"/>, or at the root. Values other than point and spot make a directional light.</summary>
    /// <exception cref="ObjectDisposedException"><paramref name="parent"/> has been freed.</exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    public LightEntity CreateLight(LightKind kind = LightKind.Directional, Entity? parent = null)
    {
        CheckNewParent(parent);
        var light = new LightEntity(this, kind);
        light.AttachTo(parent);
        return light;
    }

    readonly List<ListenerEntity> _listeners = [];

    /// <summary>The live <see cref="ListenerEntity"/> objects (created or copied, not yet freed) in tree order: each root
    /// in turn, then its descendants depth first, as <see cref="Entities"/> lists them. Kept as they come and go, so
    /// finding them does not walk the world.</summary>
    public IReadOnlyList<ListenerEntity> Listeners
    {
        get
        {
            if (_listeners.Count < 2) return _listeners.ToArray();
            var keyed = _listeners.Select(l =>
            {
                var path = new List<int>();
                l.AppendTreePath(path);
                return (Listener: l, Path: path);
            }).ToList();
            keyed.Sort((a, b) =>
            {
                for (var i = 0; i < Math.Min(a.Path.Count, b.Path.Count); i++)
                    if (a.Path[i] != b.Path[i]) return a.Path[i].CompareTo(b.Path[i]);
                return a.Path.Count.CompareTo(b.Path.Count);
            });
            return keyed.Select(k => k.Listener).ToArray();
        }
    }

    internal void AddListener(ListenerEntity listener) => _listeners.Add(listener);

    internal void RemoveListener(ListenerEntity listener) => _listeners.Remove(listener);

    /// <summary>Raised as each entity is freed, before anything of it is let go, so it can still be read (its world
    /// transform, <see cref="Entity.Velocity"/>): a parent before its children, as Blitz3D destroys them (its object
    /// part before its entity part deletes the children). Handlers must not throw and must not change the tree.</summary>
    public event Action<Entity>? EntityFreeing;

    internal void RaiseEntityFreeing(Entity entity) => EntityFreeing?.Invoke(entity);

    /// <summary>Creates a listener entity (Blitz3D's <c>CreateListener</c>, without the sound: see
    /// <see cref="ListenerEntity"/>) under <paramref name="parent"/>, or at the root.</summary>
    /// <exception cref="ObjectDisposedException"><paramref name="parent"/> has been freed.</exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    public ListenerEntity CreateListener(Entity? parent = null)
    {
        CheckNewParent(parent);
        var listener = new ListenerEntity(this);
        listener.AttachTo(parent);
        return listener;
    }

    // ------------------------------------------------------------------ world settings

    /// <summary>The viewport, in pixels of the target, that <see cref="CreateCamera"/> gives a new camera; 0,0,0,0
    /// until set. Blitz3D's <c>CreateCamera</c> takes the current viewport of the graphics buffer, so a host sets
    /// this from its display (and its 2D viewport). While it was never set, new cameras follow the target instead
    /// (<see cref="CameraEntity.FollowsTarget"/>): they draw into the whole target of each render.</summary>
    public Rect DefaultViewport => _defaultViewport is { } v ? new(v.X, v.Y, v.Width, v.Height) : default;

    /// <summary>Sets <see cref="DefaultViewport"/>; cameras already created keep theirs.</summary>
    public void SetDefaultViewport(int x, int y, int width, int height) => _defaultViewport = (x, y, width, height);

    /// <summary>The default viewport, or null while it was never set.</summary>
    internal (int X, int Y, int Width, int Height)? DefaultViewportPixels => _defaultViewport;

    /// <summary>Loads textures from files with this world's texture filters and cache (Blitz3D's <c>LoadTexture</c>,
    /// <c>TextureFilter</c>; a new world starts with the default filter, as <c>Graphics3D</c> does).</summary>
    public TextureLoader Textures { get; } = new();

    // bbblitz3d.cpp loader_mat_map, as blitz3d_open sets it up: "x" none, "3ds" swaps Y and Z; Bolt adds "obj" (Z mirrored).
    readonly Dictionary<string, BTransform> _loaderMatrices = new(StringComparer.Ordinal)
    {
        ["x"] = new BTransform(),
        ["3ds"] = new BTransform(new BMatrix(new BVector(1, 0, 0), new BVector(0, 0, 1), new BVector(0, 1, 0))),
        ["obj"] = new BTransform(new BMatrix(new BVector(1, 0, 0), new BVector(0, 1, 0), new BVector(0, 0, -1))),
    };

    /// <summary>The matrix models loaded from files with this extension (lower case, without the dot) are converted
    /// by (Blitz3D's <c>LoaderMatrix</c>): identity for "x" and for extensions never set, Y and Z swapped for "3ds", Z mirrored for "obj".
    /// Rows 1 to 3 are the images of the X, Y and Z axes; there is no translation.</summary>
    public Matrix4x4 GetLoaderMatrix(string extension)
    {
        ArgumentNullException.ThrowIfNull(extension);
        return LoaderTransform(extension).ToNumerics();
    }

    /// <summary>Blitz3D's <c>LoaderMatrix</c>: sets <see cref="GetLoaderMatrix"/> for <paramref name="extension"/>, taken
    /// exactly as given (Blitz3D matches it against the lower-case extension of the file, so "X" never applies). Only
    /// the 3x3 part of <paramref name="matrix"/> is used.</summary>
    public void SetLoaderMatrix(string extension, Matrix4x4 matrix)
    {
        ArgumentNullException.ThrowIfNull(extension);
        _loaderMatrices[extension] = new BTransform(BMatrix.FromNumerics(matrix));
    }

    /// <summary>The loader matrix of an extension as Blitz3D's transform (identity when never set).</summary>
    internal BTransform LoaderTransform(string extension) =>
        _loaderMatrices.TryGetValue(extension, out var t) ? t : new BTransform();

    /// <summary>The ambient light, 1 = full in each channel (Blitz3D's <c>AmbientLight</c> divided by 255); any value
    /// is kept, above 1 or negative. 0.5 grey by default.</summary>
    public Vector3 AmbientRgb { get; set; } = new(0.5f, 0.5f, 0.5f);

    /// <summary><see cref="AmbientRgb"/> as an 8-bit colour: setting it sets <see cref="AmbientRgb"/> to each channel
    /// times 1/255, as Blitz3D's <c>AmbientLight</c> (alpha ignored); reading it clamps to 0..1 and rounds.</summary>
    public Color Ambient
    {
        get => Color.FromRgb(AmbientRgb);
        set => AmbientRgb = Brush.ToVector(value);
    }

    /// <summary>Whether triangles are drawn as outlines (Blitz3D's <c>WireFrame</c>); false by default.</summary>
    public bool Wireframe { get; set; }

    /// <summary>Whether lighting is computed per vertex (the default) or per pixel, with the same formulas.</summary>
    public LightingMode Lighting { get; set; }

    /// <summary>How many lights the renderer uses, the first ones of <see cref="RenderList.Lights"/>; 32 by
    /// default.</summary>
    public int MaxLights { get; set; } = 32;

    /// <summary>The world's clock, in seconds: what everything that moves by itself while being drawn goes by (a
    /// swaying surface, a camera effect that changes with time). The world never reads the system's clock: the
    /// program sets this before it renders, from whatever clock it runs by, and a paused program leaves it alone.
    /// 0 until set.</summary>
    public float Time { get; set; }

    /// <summary>
    /// Raised when the engine could not do all that the program asked and went on with what it could: the first
    /// argument is a short key naming the kind of warning (for example <c>CubeLayerLimit</c>: a surface with eight
    /// cube-map layers, of which the eighth is not drawn), the second a sentence for the user. Each key is raised
    /// at most once per world, however often its cause recurs. Handlers must not throw and must not change the world.
    /// </summary>
    public event Action<string, string>? Warning;

    readonly HashSet<string> _warned = new(StringComparer.Ordinal);

    /// <summary>Raises <see cref="Warning"/> unless this key was raised before in this world.</summary>
    internal void Warn(string key, string text)
    {
        if (_warned.Add(key)) Warning?.Invoke(key, text);
    }

    /// <summary>The lists render-list builds collect casters into (see <see cref="CasterListPool"/>).</summary>
    internal CasterListPool CasterLists { get; } = new();

    // ------------------------------------------------------------------ update, capture, render

    readonly List<Entity> _enabled = [];
    bool _updating;

    /// <summary>Raised once at the end of every <see cref="Update"/> with its <c>elapsed</c>, after the entities
    /// have had their turns and the collide step has finished. A handler may move entities; calling
    /// <see cref="Update"/> from it still throws, as the update is not over until the handlers return.</summary>
    public event Action<float>? Updated;

    /// <summary>The collide step of <see cref="Update"/>; the world's own <see cref="CollideLoop"/> by default.
    /// Internal: an extension point inside the engine assembly (tests put a recording one here).</summary>
    internal ICollider Collider { get; set; }

    /// <summary>
    /// Blitz3D's <c>UpdateWorld</c> (blitz3d/world.cpp <c>World::update</c>): goes through the enabled entities
    /// (neither they nor an ancestor <see cref="Entity.Hidden"/>) in tree order, and for each in turn advances it
    /// (animation), runs its collisions, then sets its <see cref="Entity.Velocity"/> from the world distance it moved
    /// since its last update or reset. The collisions follow the rules of <see cref="Collisions"/>; see
    /// <see cref="Entity.Collisions"/>.
    /// </summary>
    /// <param name="elapsed">The time step (1 = one frame). Velocities are divided by it, with no guard: 0 gives
    /// infinities and NaN as in Blitz3D.</param>
    /// <exception cref="InvalidOperationException">Called again during an update.</exception>
    public void Update(float elapsed = 1)
    {
        if (_updating) throw new InvalidOperationException("World.Update cannot be called during an update.");
        _updating = true;
        var collider = Collider;
        try
        {
            _enabled.Clear();
            foreach (var root in Roots) root.CollectVisible(_enabled);
            collider.Begin(_enabled);
            try
            {
                foreach (var e in _enabled)
                    if (!e.IsFreed) e.Update(elapsed, collider);
            }
            finally
            {
                collider.End();
            }
            Updated?.Invoke(elapsed);
        }
        finally
        {
            _enabled.Clear();
            _updating = false;
        }
    }

    /// <summary>Blitz3D's <c>CaptureWorld</c>: every visible entity remembers its local transform (and a model its
    /// alpha), so that a render with a tween below 1 draws between the captured and the current state.</summary>
    public void Capture()
    {
        var visible = new List<Entity>();
        foreach (var root in Roots) root.CollectVisible(visible);
        foreach (var e in visible) e.Capture();
    }

    /// <summary>What a render with <paramref name="tween"/> draws (blitz3d/world.cpp <c>render</c>): the cameras in
    /// order, per camera its draw items in order, and the lights. <paramref name="tween"/> 1 draws the current
    /// state, 0 the state at the last <see cref="Capture"/>. Cameras that <see cref="CameraEntity.FollowsTarget"/>
    /// first take a viewport of <paramref name="targetWidth"/> x <paramref name="targetHeight"/>.</summary>
    internal RenderList BuildRenderList(float tween, int targetWidth, int targetHeight)
    {
        foreach (var root in Roots)
            foreach (var e in root.SelfAndDescendants())
                if (e is CameraEntity { FollowsTarget: true } camera) camera.FollowTarget(targetWidth, targetHeight);
        return RenderListBuilder.Build(this, tween);
    }

    // ------------------------------------------------------------------ rendering (the only part needing a device)

    WorldRenderer? _renderer;

    /// <summary>The renderer, made by the first <see cref="Render"/>; null before.</summary>
    internal WorldRenderer? Renderer => _renderer;

    /// <summary>The renderer, made now if no render made it yet.</summary>
    internal WorldRenderer EnsureRenderer() => _renderer ??= new WorldRenderer(this);

    /// <summary>Whether each camera is drawn with 4x multisampling (Blitz3D's <c>AntiAlias</c>, here real
    /// multisampling); false by default. See <see cref="Render"/> for where it cannot apply.</summary>
    public bool Antialias { get; set; }

    /// <summary>The number of triangles the last <see cref="Render"/> drew (Blitz3D's <c>TrisRendered</c>): the
    /// triangle count of every surface drawn, once per camera that drew it.</summary>
    public int TrianglesRendered => _renderer?.TrianglesRendered ?? 0;

    /// <summary>
    /// How many shadow maps (tiles of the shadow atlas, see <see cref="LightEntity.Shadows"/>) have been drawn in the
    /// current reuse period: by every <see cref="Render"/>, <see cref="CameraEntity.RenderTo"/> and
    /// <see cref="RenderCubeMap(Frame, WorldTexture, Vector3, Entity?)"/> since the first render of the current frame, or
    /// since the second <see cref="Render"/> began when a frame has several. A directional light counts its three
    /// cascades for every camera drawn (once for all six faces of a cube map), a spot light 1 and a point light 6 once
    /// per period while the light stays as it was. 0 before any render with a shadow-casting light.
    /// </summary>
    public int ShadowMapsRendered => _renderer?.ShadowMapsRendered ?? 0;

    /// <summary>
    /// Blitz3D's <c>RenderWorld</c>: draws the world into the frame's current target (the window or a render target,
    /// which needs depth). Cameras go in <see cref="Entity.Order"/>, highest first; each clears the part of its
    /// viewport on the target as its <see cref="CameraEntity.ClearColorEnabled"/> and
    /// <see cref="CameraEntity.ClearDepthEnabled"/> say, then draws the models in Blitz3D's order (ordered entities,
    /// opaque, transparent far to near) lit by the first <see cref="MaxLights"/> visible lights. A camera whose
    /// viewport lies off the target draws nothing; a camera that <see cref="CameraEntity.FollowsTarget"/> draws into
    /// the whole target. 2D drawn on the frame before stays where a camera does not clear it; 2D drawn after lands on
    /// top. The frame's target, viewport, scissor and blend are as they were afterwards.
    /// </summary>
    /// <param name="frame">The frame to draw into.</param>
    /// <param name="tween">1 draws the current state, 0 the state at the last <see cref="Capture"/>, values between
    /// interpolate (Blitz3D's render tweening).</param>
    /// <exception cref="InvalidOperationException">Called from inside a camera effect of this world (<see cref="Effect"/>).</exception>
    /// <remarks>
    /// With <see cref="Antialias"/> the whole render goes into one 4-sample target the size of the frame's target,
    /// so cameras share depth exactly as without antialiasing. A render target's current pixels are first drawn into
    /// it and the whole of it is copied back at the end (<see cref="Frame.Blit"/>). The window has no texture to take
    /// its pixels from: there, a render whose cameras all clear colour copies back each camera's visible rectangle,
    /// and a render with a camera that keeps colour is drawn without antialiasing. A multisampled render target is
    /// always drawn into without it. The depth left in the frame's target before the render is not seen by an
    /// antialiased render (its depth starts cleared). While a light in use casts shadows
    /// (<see cref="LightEntity.Shadows"/>), each camera first draws the shadow maps it needs into the shadow atlas
    /// (directional cascades fitted to it; spot and point maps only when no render of the current frame has drawn them
    /// yet, see <see cref="ShadowMapsRendered"/>), and the entities that receive (<see cref="Entity.ReceivesShadows"/>)
    /// are drawn lit per pixel and darkened by them.
    /// GPU objects (surface meshes, the antialiasing target, the mirror target of <see cref="Mirror"/>s, the copy of the
    /// target that surfaces showing <see cref="SceneTexture"/> sample, the shadow atlas) are made on the first render
    /// that needs them; <see cref="ReleaseGraphics"/>, <see cref="Clear"/> and <see cref="Dispose"/> free them.
    /// </remarks>
    public void Render(Frame frame, float tween = 1)
    {
        ArgumentNullException.ThrowIfNull(frame);
        _renderer?.ThrowIfRunningAfterPass();
        (_renderer ??= new WorldRenderer(this)).Render(frame, tween);
    }

    /// <summary>Frees the GPU objects rendering made: the engine mesh of every surface (made again by the next
    /// <see cref="Render"/>), the antialiasing target, the mirror target, the shadow atlas, the copies made for <see cref="SceneTexture"/> and for camera effects, and the shader programs of the effects on this world's cameras (<see cref="CameraEntity.Effects"/>; compiled again when next used). Call it before the window (graphics device) goes, for
    /// example before changing graphics mode; freeing models frees their meshes anyway. Everything is released even
    /// if one release throws; the first exception is rethrown after.</summary>
    public void ReleaseGraphics()
    {
        Cleanup.All(
            () => _renderer?.Release(),
            () => Cleanup.ForEach(Entities, e =>
            {
                if (!e.IsFreed) e.ReleaseGpuObjects();
            }));
    }

    /// <summary>Frees every entity (Blitz3D's <c>ClearWorld</c> for entities) and the GPU objects rendering made (the
    /// meshes go with their models; the antialiasing and mirror targets too). The world stays usable.</summary>
    public void Clear()
    {
        try
        {
            Entity.FreeAll(Roots);
        }
        finally
        {
            _renderer?.Release();
        }
    }

    /// <summary>Frees everything the world holds, as <see cref="Clear"/>: call it before the window (graphics
    /// device) closes, so no GPU object is left to be reported as a leak. Textures the program loaded itself are
    /// its own to free. The world can still be used afterwards, like after <see cref="Clear"/>.</summary>
    public void Dispose() => Clear();

    /// <summary>Checks an entity given as the parent of a new entity.</summary>
    internal void CheckNewParent(Entity? parent)
    {
        if (parent is null) return;
        parent.ThrowIfFreed();
        if (parent.World != this) throw new ArgumentException("The parent belongs to another world.", nameof(parent));
    }
}
