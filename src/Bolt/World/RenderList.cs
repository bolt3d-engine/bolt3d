using System.Numerics;
using Bolt.World.Geom;

namespace Bolt.World;

/// <summary>How a draw item uses the depth buffer (blitz3d/world.cpp <c>setZMode</c>).</summary>
internal enum RenderDepth
{
    /// <summary>No depth test, no depth write (ordered entities).</summary>
    Off,

    /// <summary>Depth test and write (unordered opaque surfaces).</summary>
    Normal,

    /// <summary>Depth test without write (unordered transparent surfaces).</summary>
    TestOnly
}

/// <summary>One surface of one model to draw.</summary>
/// <param name="Model">The model.</param>
/// <param name="Surface">The surface (it has vertices and triangles).</param>
/// <param name="Depth">How it uses the depth buffer.</param>
/// <param name="Transparent">Whether it is in Blitz3D's transparent queue (<see cref="Blend"/> is not
/// <see cref="MaterialBlend.Replace"/>).</param>
/// <param name="Alpha">The model's alpha for this draw: <see cref="Model.Alpha"/> after render tweening and auto
/// fade (model.cpp <c>render_brush</c>); it multiplies the surface brush's alpha.</param>
/// <param name="Blend">The blend of the surface brush combined with the model's (<see cref="Brush.CombinedBlend"/>).</param>
/// <param name="Transform">The model's render transform (tweened), row vectors as <see cref="Entity.WorldMatrix"/>.</param>
internal readonly record struct DrawItem(
    Model Model, Surface Surface, RenderDepth Depth, bool Transparent, float Alpha, MaterialBlend Blend, Matrix4x4 Transform);

/// <summary>One camera to render, in order.</summary>
/// <param name="Camera">The camera (its viewport, clear switches, projection and fog apply).</param>
/// <param name="Transform">Its render transform (tweened); the view matrix is its inverse.</param>
/// <param name="Items">What it draws, in drawing order.</param>
internal sealed record CameraPass(CameraEntity Camera, Matrix4x4 Transform, IReadOnlyList<DrawItem> Items);

/// <summary>One light, with its render transform (tweened): position = translation, direction = third row.</summary>
internal readonly record struct LightItem(LightEntity Light, Matrix4x4 Transform);

/// <summary>
/// What one render of a <see cref="World"/> draws: the cameras in order, each with its draw items in order, and
/// the lights (all cameras share them). Plain data with no GPU types, built by <see cref="World.BuildRenderList"/>.
/// </summary>
internal sealed class RenderList
{
    public RenderList(IReadOnlyList<CameraPass> cameras, IReadOnlyList<LightItem> lights)
    {
        Cameras = cameras;
        Lights = lights;
    }

    /// <summary>The cameras to render, in order.</summary>
    public IReadOnlyList<CameraPass> Cameras { get; }

    /// <summary>Every visible light in entity-tree order (not limited to <see cref="World.MaxLights"/>: the renderer
    /// takes the first ones).</summary>
    public IReadOnlyList<LightItem> Lights { get; }

    /// <summary>True when no camera renders: nothing is drawn or cleared.</summary>
    public bool IsEmpty => Cameras.Count == 0;
}

/// <summary>blitz3d/world.cpp <c>World::render</c> without the drawing: which models, surfaces, cameras and lights,
/// in which order, with the render transforms of object.cpp <c>beginRender</c>/<c>getRenderTform</c>.</summary>
internal sealed class RenderListBuilder
{
    readonly float _tween;
    readonly Dictionary<Entity, BTransform> _renderTforms = [];
    readonly Dictionary<Model, float> _tweenedAlpha = [];

    RenderListBuilder(float tween) => _tween = tween;

    public static RenderList Build(World world, float tween) => new RenderListBuilder(tween).Build(world);

    RenderList Build(World world)
    {
        var visible = new List<Entity>();
        foreach (var root in world.Roots) root.CollectVisible(visible);

        var lights = new List<LightItem>();
        var cameras = new List<CameraEntity>();
        var ordered = new List<Model>();
        var unordered = new List<Model>();
        foreach (var e in visible)
        {
            switch (e)
            {
                case LightEntity light:
                    lights.Add(new LightItem(light, RenderTform(light).ToNumerics()));
                    break;
                case CameraEntity camera:
                    if (camera.Draws) cameras.Add(camera);
                    break;
                case Model model:
                    if (!BeginRender(model)) continue;
                    (model.Order != 0 ? ordered : unordered).Add(model);
                    break;
            }
        }

        // priority queues on getOrder(), highest first; equal orders in creation order (spec)
        cameras.Sort(ByOrderThenCreation);
        ordered.Sort(ByOrderThenCreation);

        var passes = new List<CameraPass>(cameras.Count);
        foreach (var camera in cameras)
            passes.Add(RenderCamera(camera, ordered, unordered));
        return new RenderList(passes, lights);
    }

    static int ByOrderThenCreation(Entity a, Entity b)
    {
        var c = b.Order.CompareTo(a.Order);
        return c != 0 ? c : a.CreationIndex.CompareTo(b.CreationIndex);
    }

    /// <summary>model.cpp <c>beginRender</c>: the alpha tweened from the captured one; false when it is not above
    /// 0 (the model is skipped for every camera).</summary>
    bool BeginRender(Model model)
    {
        var alpha = model.Alpha;
        if (_tween != 1 && alpha != model.CapturedAlpha)
            alpha = (alpha - model.CapturedAlpha) * _tween + model.CapturedAlpha;
        _tweenedAlpha[model] = alpha;
        return alpha > 0;
    }

    /// <summary>object.cpp <c>getRenderTform</c>: the world transform at tween 1 or when not captured, otherwise the
    /// parent's render transform times the tweened local transform.</summary>
    BTransform RenderTform(Entity e)
    {
        if (_renderTforms.TryGetValue(e, out var t)) return t;
        if (_tween == 1 || !e.IsCaptured)
        {
            t = e.WorldTform;
        }
        else
        {
            t = e.TweenedLocalTform(_tween);
            if (e.Parent is { } parent) t = RenderTform(parent) * t;
        }
        _renderTforms[e] = t;
        return t;
    }

    /// <summary>world.cpp <c>render(Camera*, Mirror*)</c>.</summary>
    CameraPass RenderCamera(CameraEntity camera, List<Model> ordered, List<Model> unordered)
    {
        var camTform = RenderTform(camera);
        var worldFrustum = new BFrustum(camera.Frustum, camTform);
        var eye = camTform.V;
        var items = new List<DrawItem>();
        var transparents = new List<(List<DrawItem> Items, float Distance, long CreationIndex)>();

        // ordered entities above 0, highest first: depth off, each one's transparent surfaces straight after it
        var ord = 0;
        while (ord < ordered.Count && ordered[ord].Order > 0)
            RenderOrdered(ordered[ord++]);

        // unordered opaque surfaces with depth, transparent ones queued
        foreach (var model in unordered)
        {
            if (!AutoFade(model, eye, out var alpha)) continue;
            var queued = RenderModel(model, alpha, worldFrustum, RenderDepth.Normal, RenderDepth.TestOnly, items);
            if (queued.Count > 0) transparents.Add((queued, eye.Distance(RenderTform(model).V), model.CreationIndex));
        }

        // world.cpp flushTransparent: far to near by the distance of the model's position to the eye
        transparents.Sort((a, b) =>
        {
            var c = b.Distance.CompareTo(a.Distance);
            return c != 0 ? c : a.CreationIndex.CompareTo(b.CreationIndex);
        });
        foreach (var t in transparents) items.AddRange(t.Items);

        // ordered entities below 0, as those above
        while (ord < ordered.Count)
            RenderOrdered(ordered[ord++]);

        return new CameraPass(camera, camTform.ToNumerics(), items);

        void RenderOrdered(Model model)
        {
            if (!AutoFade(model, eye, out var alpha)) return;
            var queued = RenderModel(model, alpha, worldFrustum, RenderDepth.Off, RenderDepth.Off, items);
            items.AddRange(queued);
        }
    }

    /// <summary>model.cpp <c>doAutoFade</c>: the model's alpha for this camera, or false when it fades out.</summary>
    bool AutoFade(Model model, BVector eye, out float alpha)
    {
        alpha = _tweenedAlpha[model];
        if (!model.HasAutoFade) return true;
        var d = eye.Distance(RenderTform(model).V);
        if (d >= model.AutoFadeFar) return false;
        if (d >= model.AutoFadeNear)
        {
            var t = 1 - (d - model.AutoFadeNear) / (model.AutoFadeFar - model.AutoFadeNear);
            alpha *= t;
            if (alpha <= 0) return false;
        }
        return true;
    }

    /// <summary>meshmodel.cpp <c>render</c> then model.cpp <c>renderQueue</c>: nothing when the model's cull box
    /// (or mesh box) is empty or outside the view; otherwise its opaque surfaces go to <paramref name="items"/> and
    /// its transparent ones are returned, each queue last surface first (the queues are popped from the back).
    /// Surfaces without vertices or triangles draw nothing and are left out.</summary>
    List<DrawItem> RenderModel(Model model, float alpha, BFrustum worldFrustum, RenderDepth opaqueDepth,
        RenderDepth transparentDepth, List<DrawItem> items)
    {
        var transparent = new List<DrawItem>();
        var mesh = model.Mesh;
        var box = mesh.CullBox.Empty ? mesh.Box : mesh.CullBox;
        if (box.Empty) return transparent;
        var tform = RenderTform(model);
        if (!new BFrustum(worldFrustum, tform.Inverse()).Cull(box)) return transparent;

        var matrix = tform.ToNumerics();
        var entityBrush = model.BrushState;
        var opaqueStart = items.Count;
        foreach (var surface in mesh.Surfaces)
        {
            if (surface.VertexCount == 0 || surface.TriangleCount == 0) continue;
            var blend = surface.BrushState.CombinedBlend(entityBrush, alpha);
            if (blend == MaterialBlend.Replace)
                items.Add(new DrawItem(model, surface, opaqueDepth, false, alpha, blend, matrix));
            else
                transparent.Add(new DrawItem(model, surface, transparentDepth, true, alpha, blend, matrix));
        }
        items.Reverse(opaqueStart, items.Count - opaqueStart);
        transparent.Reverse();
        return transparent;
    }
}
