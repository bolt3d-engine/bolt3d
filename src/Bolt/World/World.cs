using System.Numerics;
using Bolt.World.Geom;

namespace Bolt.World;

/// <summary>
/// A Blitz3D-style scene: a forest of <see cref="Entity"/> trees. Entities are created by the world and belong to
/// it until freed. Headless: nothing here needs a window.
/// </summary>
public sealed partial class World
{
    // Blitz3D's Entity::_orphans list: entities without a parent, in creation (or un-parenting) order.
    internal readonly List<Entity> Roots = [];

    /// <summary>The next <see cref="Entity.CreationIndex"/>.</summary>
    internal long NextCreationIndex;

    (int X, int Y, int Width, int Height) _defaultViewport;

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

    // ------------------------------------------------------------------ world settings

    /// <summary>The viewport, in pixels of the target, that <see cref="CreateCamera"/> gives a new camera; 0,0,0,0
    /// (draws nothing) until set. Blitz3D's <c>CreateCamera</c> takes the current viewport of the graphics buffer,
    /// so a host sets this from its display (and its 2D viewport).</summary>
    public Rect DefaultViewport => new(_defaultViewport.X, _defaultViewport.Y, _defaultViewport.Width, _defaultViewport.Height);

    /// <summary>Sets <see cref="DefaultViewport"/>; cameras already created keep theirs.</summary>
    public void SetDefaultViewport(int x, int y, int width, int height) => _defaultViewport = (x, y, width, height);

    internal (int X, int Y, int Width, int Height) DefaultViewportPixels => _defaultViewport;

    /// <summary>The ambient light, 0..1 per channel; 0.5 grey by default (Blitz3D's <c>AmbientLight</c>).</summary>
    public Vector3 Ambient { get; set; } = new(0.5f, 0.5f, 0.5f);

    /// <summary>Blitz3D's <c>AmbientLight</c>: channels in 0..255 (each times 1/255).</summary>
    public void SetAmbient(float red, float green, float blue) =>
        Ambient = new Vector3(red * Brush.ColorScale, green * Brush.ColorScale, blue * Brush.ColorScale);

    /// <summary>Whether triangles are drawn as outlines (Blitz3D's <c>WireFrame</c>); false by default.</summary>
    public bool Wireframe { get; set; }

    /// <summary>Whether lighting is computed per pixel instead of per vertex; false by default. (The renderer maps it
    /// to the mesh layer's lighting mode.)</summary>
    public bool PixelLighting { get; set; }

    /// <summary>How many lights the renderer uses, the first ones of <see cref="RenderList.Lights"/>; 32 by
    /// default.</summary>
    public int MaxLights { get; set; } = 32;

    /// <summary>The result of the last <see cref="CameraEntity.Project"/> (Blitz3D's <c>ProjectedX</c>): pixels from
    /// the viewport's left edge; 0 when the point was not projected.</summary>
    public float ProjectedX => Projected.X;

    /// <summary>Blitz3D's <c>ProjectedY</c>: pixels from the viewport's top edge.</summary>
    public float ProjectedY => Projected.Y;

    /// <summary>Blitz3D's <c>ProjectedZ</c>: the camera's near distance (0 when not projected).</summary>
    public float ProjectedZ => Projected.Z;

    /// <summary>bbblitz3d.cpp's <c>projected</c>.</summary>
    internal BVector Projected;

    // ------------------------------------------------------------------ update, capture, render

    /// <summary>Blitz3D's <c>UpdateWorld</c>. It moves entities by collisions and animations, which this milestone
    /// does not have yet, so it does nothing.</summary>
    /// <param name="elapsed">The animation time step (1 = one frame).</param>
    public void Update(float elapsed = 1)
    {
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
    /// state, 0 the state at the last <see cref="Capture"/>.</summary>
    internal RenderList BuildRenderList(float tween) => RenderListBuilder.Build(this, tween);

    /// <summary>Frees every entity (Blitz3D's <c>ClearWorld</c> for entities). The world stays usable.</summary>
    public void Clear()
    {
        while (Roots.Count > 0) Roots[0].Free();
    }

    /// <summary>Checks an entity given as the parent of a new entity.</summary>
    internal void CheckNewParent(Entity? parent)
    {
        if (parent is null) return;
        parent.ThrowIfFreed();
        if (parent.World != this) throw new ArgumentException("The parent belongs to another world.", nameof(parent));
    }
}
