using System.Buffers;
using System.Numerics;
using Bolt.Scene.Shadows;

namespace Bolt.Scene;

/// <summary>
/// Draws a <see cref="World"/>'s render list (<see cref="World.BuildRenderList"/>) with the mesh layer: one
/// <see cref="Frame.DrawMesh"/> per draw item, in the list's order, with the engine <see cref="Mesh"/> and render
/// state its <see cref="IDrawSource"/> gives (for a model's surface, one engine mesh per surface); the opaque
/// surfaces of instances are drawn together (<see cref="InstanceBatcher"/>). The world
/// keeps one renderer, made on its first <see cref="World.Render"/>, and reuses its material, camera, lights and
/// antialiasing target from render to render.
/// </summary>
internal sealed partial class WorldRenderer
{
    /// <summary>The effects the mesh layer knows (Blitz3D's <c>EntityFX</c> 1..32, and the two a level's draw source
    /// adds, <see cref="Brush.PrivateEffects"/>, which the brushes keep from programs); other bits are dropped.</summary>
    const MaterialEffects KnownEffects = MaterialEffects.FullBright | MaterialEffects.VertexColor |
        MaterialEffects.FlatShaded | MaterialEffects.NoFog | MaterialEffects.TwoSided | MaterialEffects.VertexAlpha |
        Brush.PrivateEffects;

    /// <summary>Samples of the antialiasing target (clamped by the engine to what the GPU has).</summary>
    const int AntialiasSamples = 4;

    readonly World _world;
    readonly CombinedBrush _combined = new();
    readonly Material _material = new();
    readonly TextureLayer?[] _layers = new TextureLayer?[Material.MaxLayers];
    readonly Camera _camera = new();
    readonly SceneSettings _scene = new();
    readonly List<Light> _lights = [];
    readonly InstanceBatcher _instances = new();
    RenderTarget? _antialiasTarget;
    bool _noMultisampling;   // the device gave a 1-sample target: render plainly until Release

    public WorldRenderer(World world)
    {
        _world = world;
        _scene.Warning += Warn;   // what the mesh layer could not draw as asked becomes the world's warning
        _effects = new EffectChain(_camera);
        AddAfterPass(_effects.Run);     // camera effects: WorldRenderer.ScenePicture.cs
    }

    readonly List<(string Key, string Text)> _warnings = [];

    /// <summary>Keeps a warning of the render (the mesh layer's, or the shadow pass's) until the render is done
    /// (<see cref="RaiseWarnings"/>): a <see cref="World.Warning"/> handler may render the world, which must not happen
    /// in the middle of a draw. Each key is kept once, so the list does not grow from render to render.</summary>
    internal void Warn(string key, string text)
    {
        foreach (var (k, _) in _warnings)
            if (k == key) return;
        _warnings.Add((key, text));
    }

    /// <summary>Raises the kept warnings on the world (<see cref="World.Warning"/>, once per key per world), at the end
    /// of <see cref="Render"/>, <see cref="RenderCubeMap"/> and <see cref="RenderCamera"/>.</summary>
    void RaiseWarnings()
    {
        // each taken out before it is raised: a handler may render again, and that render raises its own
        while (_warnings.Count > 0)
        {
            var (key, text) = _warnings[0];
            _warnings.RemoveAt(0);
            _world.Warn(key, text);
        }
    }

    /// <summary>The combined brush and the material reused for each draw (for tests).</summary>
    internal CombinedBrush Combined => _combined;
    internal Material Material => _material;

    /// <summary>Triangles drawn by the last <see cref="Render"/> (Blitz3D's <c>TrisRendered</c>): the triangles of
    /// each drawn surface's engine mesh, so a triangle naming a missing vertex is not counted.</summary>
    public int TrianglesRendered { get; private set; }

    /// <summary>Mesh draw calls made by the last <see cref="Render"/> (<see cref="World.DrawCallsLastRender"/>).</summary>
    public int DrawCalls { get; private set; }

    /// <summary>Whether the last <see cref="Render"/> was drawn into a multisampled target (for tests).</summary>
    internal bool LastRenderAntialiased { get; private set; }

    /// <summary>Whether the device gave no multisampled target, so <see cref="World.Antialias"/> has no effect until
    /// <see cref="Release"/> (for tests).</summary>
    internal bool MultisamplingUnavailable => _noMultisampling;

    /// <summary>world.cpp <c>render</c>: every camera of the list in order, each cleared as its switches say, then
    /// its items. The frame's target, viewport, scissor and blend are as they were afterwards, and the renderer
    /// holds no texture of the world afterwards. Its warnings (the mesh layer's and the shadow pass's) are raised at
    /// the end, when the render is done, so a <see cref="World.Warning"/> handler that renders again does not run in the
    /// middle of this one; the same holds for <see cref="RenderCubeMap"/> and <see cref="RenderCamera"/>.</summary>
    public void Render(Frame frame, float tween)
    {
        TrianglesRendered = 0;
        DrawCalls = 0;
        LastRenderAntialiased = false;
        BeginShadowPeriod(frame, worldRender: true);
        int width = frame.Width, height = frame.Height;
        var list = _world.BuildRenderList(tween, width, height);
        if (list.IsEmpty || width <= 0 || height <= 0) return;
        PrepareScene(list);
        PrepareMirrors(list, width, height);

        var target = frame.Target;
        var viewport = frame.Viewport;
        var scissor = frame.Scissor;
        var blend = frame.Blend;
        try
        {
            if (UsesAntialiasing(list, target) && AntialiasTarget(width, height) is { } ms)
            {
                LastRenderAntialiased = true;
                RenderAntialiased(frame, list, target, ms, width, height);
            }
            else
            {
                foreach (var pass in list.Cameras)
                    if (VisiblePart(pass.Camera, width, height) is { } visible) RenderPass(frame, pass, visible);
            }
        }
        finally
        {
            if (frame.Target != target) frame.SetTarget(target);
            frame.Viewport = viewport;
            frame.Scissor = scissor;
            frame.Blend = blend;
            ForgetTextures();
        }
        RaiseWarnings();
    }

    // ------------------------------------------------------------------ shadows (Shadows/ShadowPass.cs)

    ShadowPass? _shadowPass;
    IReadOnlyList<LightItem> _lightItems = [];       // the list's lights, index i giving scene light i
    long _periodFrame = -1;                          // the frame (Frame.Number) the current reuse period began in
    bool _worldRenderInPeriod;                       // a World.Render has begun in the current period
    bool _cubeShadows;                               // within RenderCubeMap: cascades fitted around the cube's centre
    bool _keepShadows;                               // within RenderCubeMap: the faces after the first keep its set

    /// <summary>The shadow pass, made by the first render with a shadow-casting light; null before (for tests).</summary>
    internal ShadowPass? ShadowPass => _shadowPass;

    /// <summary>The current reuse period of the shadow maps (see <see cref="Shadows.ShadowPass"/>), counted from 0.</summary>
    internal int ShadowPeriod { get; private set; }

    /// <summary><see cref="World.ShadowMapsRendered"/>: tiles drawn in the current reuse period.</summary>
    public int ShadowMapsRendered { get; private set; }

    /// <summary>Begins a new reuse period of the shadow maps when <paramref name="frame"/> is a new displayed frame, or
    /// when this is a <see cref="World.Render"/> and one has already begun in the current period.</summary>
    void BeginShadowPeriod(Frame frame, bool worldRender)
    {
        if (frame.Number != _periodFrame || (worldRender && _worldRenderInPeriod))
        {
            ShadowPeriod++;
            _periodFrame = frame.Number;
            _worldRenderInPeriod = false;
            ShadowMapsRendered = 0;
        }
        if (worldRender) _worldRenderInPeriod = true;
    }

    /// <summary>The shadow maps for <paramref name="pass"/> (prepared in the renderer's camera), or null when it has no
    /// casters list (no light in use casts shadows).</summary>
    ShadowSet? MakeShadows(Frame frame, CameraPass pass)
    {
        if (pass.Casters is null) return null;
        var shadows = _shadowPass ??= new ShadowPass(_world, this);
        var set = shadows.Render(frame, pass, _scene.Lights, _lightItems, _camera, pass.Transform, ShadowPeriod,
            _cubeShadows ? pass.Transform.Translation : null);
        ShadowMapsRendered += shadows.TilesDrawn;
        return set;
    }

    /// <summary>The scene settings of the camera passes (for tests: <see cref="SceneSettings.Shadows"/>).</summary>
    internal SceneSettings Scene => _scene;

    /// <summary>
    /// Whether this render is antialiased: <see cref="World.Antialias"/> is on and the destination can take it. A
    /// multisampled render target cannot. The window cannot when a camera keeps colour, because keeping it needs
    /// the destination's pixels as a texture to seed from; then the whole render is drawn without antialiasing.
    /// </summary>
    bool UsesAntialiasing(RenderList list, RenderTarget? destination)
    {
        if (!_world.Antialias || _noMultisampling || destination is { Samples: > 1 }) return false;
        if (destination != null) return true;
        foreach (var pass in list.Cameras)
            if (!pass.Camera.ClearColorEnabled) return false;
        return true;
    }

    /// <summary>
    /// The whole render into one multisampled target the size of the destination, so depth carries from camera to
    /// camera exactly as without antialiasing. A render-target destination is first copied in (drawn as a quad,
    /// portable to OpenGL ES) and resolved back whole at the end; into the window, where every camera clears colour,
    /// each camera's visible rectangle is resolved at its own position. The multisampled depth starts cleared.
    /// </summary>
    void RenderAntialiased(Frame frame, RenderList list, RenderTarget? destination, RenderTarget ms, int width, int height)
    {
        var all = new Rect(0, 0, width, height);
        frame.SetTarget(ms);
        if (destination != null)
        {
            frame.Scissor = null;
            frame.Blend = BlendMode.None;
            frame.DrawTexture(destination.Texture, all, all);
        }
        frame.ClearDepth();
        List<Rect>? drawn = destination == null ? [] : null;
        foreach (var pass in list.Cameras)
        {
            if (VisiblePart(pass.Camera, width, height) is not { } visible || !RenderPass(frame, pass, visible)) continue;
            drawn?.Add(visible);
        }
        frame.SetTarget(destination);
        if (drawn == null)
        {
            frame.Blit(ms, all, destination, all);
        }
        else
        {
            foreach (var r in drawn) frame.Blit(ms, r, null, r);
        }
    }

    /// <summary>The part of the camera's viewport on a target of <paramref name="width"/> x
    /// <paramref name="height"/>, or null when none of it is.</summary>
    static Rect? VisiblePart(CameraEntity cam, int width, int height)
    {
        var vp = cam.Viewport;
        int left = Math.Max(0, (int)vp.X), top = Math.Max(0, (int)vp.Y);
        int right = (int)Math.Min(width, (long)vp.X + (long)vp.Width), bottom = (int)Math.Min(height, (long)vp.Y + (long)vp.Height);
        return right <= left || bottom <= top ? null : new Rect(left, top, right - left, bottom - top);
    }

    /// <summary>Drops the renderer's hold on the textures last drawn (in the reused combined brush and material),
    /// so a texture the program freed is not kept reachable by the renderer.</summary>
    void ForgetTextures()
    {
        _prePasses = [];
        _combined.ClearTextures();
        for (var k = 0; k < Material.MaxLayers; k++)
        {
            _material.Layers[k] = null;
            _layers[k] = null;
        }
    }

    /// <summary>Ambient, lighting mode, wireframe, the world's time and the first <see cref="World.MaxLights"/>
    /// lights of the list (gxScene takes the first 8; the Blitz layer sets 8 in compatibility mode).</summary>
    void PrepareScene(RenderList list)
    {
        _scene.AmbientRgb = TruncatedSteps(_world.AmbientRgb);
        _scene.Lighting = _world.Lighting;
        _scene.Wireframe = _world.Wireframe;
        _scene.Time = _world.Time;
        var count = Math.Clamp(_world.MaxLights, 0, list.Lights.Count);
        _lightItems = list.Lights;
        _scene.MaxLights = count;
        _scene.Lights.Clear();
        for (var i = 0; i < count; i++)
        {
            if (_lights.Count == i) _lights.Add(new Light());
            var light = _lights[i];
            var (entity, t) = list.Lights[i];
            light.Kind = entity.Kind;
            light.Position = t.Translation;
            light.Direction = new Vector3(t.M31, t.M32, t.M33);   // the entity's +Z axis
            light.Rgb = entity.Rgb;   // as given: above 1 brightens, negative darkens (Direct3D keeps floats)
            light.Range = entity.Range;
            light.InnerConeDegrees = entity.InnerConeDegrees;
            light.OuterConeDegrees = entity.OuterConeDegrees;
            _scene.Lights.Add(light);
        }
    }

    /// <summary>One camera (camera.cpp <c>beginRenderFrame</c>, world.cpp <c>render(Camera*)</c>): the
    /// <paramref name="visible"/> part of its viewport (the part on the target) cleared as its switches say, then
    /// its items; then, only for a pass that <see cref="CameraEntity.NeedsScenePicture"/>, what shows the scene texture
    /// and the camera's effects (<see cref="FinishThroughScenePicture"/>). A camera whose transform cannot be inverted
    /// (a scale of 0) or holds NaN sees nothing: its pass is skipped, clear included, and false returned.</summary>
    bool RenderPass(Frame frame, CameraPass pass, Rect visible)
    {
        if (!PrepareCamera(pass)) return false;
        // the caster pass: the maps for this camera (made or reused), then the set the camera pass and its mirror
        // pre-passes see; a cube map's later faces keep the first face's set
        if (!_keepShadows) _scene.Shadows = MakeShadows(frame, pass);
        var reflection = RenderReflections(frame, pass, visible);   // mirrors: WorldRenderer.Mirrors.cs
        Clear(frame, visible, pass.Camera, depth: pass.Camera.ClearDepthEnabled);
        if (reflection is { } picture) DrawReflection(frame, pass.Camera, picture, visible);
        DrawItems(frame, pass);
        if (pass.Camera.NeedsScenePicture(pass)) FinishThroughScenePicture(frame, pass, visible);   // WorldRenderer.ScenePicture.cs
        return true;
    }

    static void Clear(Frame frame, Rect visible, CameraEntity cam, bool depth)
    {
        frame.Viewport = visible;
        if (cam.ClearColorEnabled) frame.ClearColor(Truncated(cam.ClearRgb));   // alpha 1, as gxScene::clear
        if (depth) frame.ClearDepth();
    }

    /// <summary>The ordinary items of a pass: one <see cref="Frame.DrawMesh"/> per item, in the pass's order; in a
    /// world with instances (<see cref="Entity.CopyInstance"/>), the opaque surfaces of the members of one group are
    /// drawn together instead, with one <see cref="Frame.DrawMeshInstanced"/> in the place of the first of them (which
    /// items, and why that place is right: <see cref="InstanceBatcher"/>).</summary>
    void DrawItems(Frame frame, CameraPass pass) => DrawItems(frame, pass.Items, batch: true);

    /// <summary>Draws <paramref name="items"/> in order. Without <paramref name="batch"/> each item is drawn by itself:
    /// so are the items that show the scene texture (<see cref="CameraPass.SceneItems"/>), which are a group of their
    /// own after the pass's items and read the copy of the scene.</summary>
    void DrawItems(Frame frame, IReadOnlyList<DrawItem> items, bool batch = false)
    {
        var together = batch && _world.InstanceGroupCount > 0 && _instances.Begin(items);
        try
        {
            for (var i = 0; i < items.Count; i++)
            {
                var copies = together ? _instances.CopiesAt(i) : 1;
                if (copies == 0) continue;   // drawn with the first item of its batch
                var item = items[i];
                var source = item.Source;
                source.Combine(item, _combined);
                if (SamplesTheTextureDrawnInto()) continue;
                PrepareMaterial();
                _material.ReceivesShadows = item.Entity is not Sprite && item.Entity.ReceivesShadows;   // sprites never receive
                var mesh = source.GetMesh(item, out var triangles);
                // The world layer's blend (brush.cpp getBlend), which also queued the item: the mesh layer's own rule sees
                // only the layers with a picture, so it could disagree.
                if (copies > 1)
                {
                    frame.DrawMeshInstanced(mesh, _material, _instances.Upload(i), _camera, _scene, item.Depth, _combined.Blend);
                }
                else
                {
                    var extras = source.GetExtras(item);
                    frame.DrawMesh(mesh, _material, item.Transform, _camera, _scene, item.Depth, _combined.Blend,
                        extras.Bones.Span, extras.Morph);
                }
                TrianglesRendered += triangles * copies;
                DrawCalls++;
            }
        }
        finally
        {
            _instances.End();
        }
    }

    /// <summary>
    /// One caster item drawn depth only into a shadow map (<see cref="Shadows.ShadowPass"/>) as the camera pass would
    /// draw it (<see cref="Frame.DrawMesh"/>, same material, bones and morph), through <paramref name="camera"/> with
    /// <paramref name="scene"/>, with an <paramref name="offset"/>, and <paramref name="twoSided"/> for an item that
    /// casts whichever way it faces (a sprite). Sampling the texture being drawn into does not leave it out: the atlas
    /// is the target, so there is no feedback loop. The triangles drawn.
    /// </summary>
    internal int DrawItem(Frame frame, in DrawItem item, Camera camera, SceneSettings scene, bool colorWrite = true,
        PolygonOffset offset = default, bool twoSided = false)
    {
        var source = item.Source;
        source.Combine(item, _combined);
        if (colorWrite && SamplesTheTextureDrawnInto()) return 0;
        PrepareMaterial();
        if (twoSided) _material.Effects |= MaterialEffects.TwoSided;
        _material.ReceivesShadows = item.Entity is not Sprite && item.Entity.ReceivesShadows;   // sprites never receive
        var mesh = source.GetMesh(item, out var triangles);
        var extras = source.GetExtras(item);
        frame.DrawMesh(mesh, _material, item.Transform, camera, scene, item.Depth, _combined.Blend,
            extras.Bones.Span, extras.Morph, colorWrite, offset);
        return triangles;
    }

    /// <summary>The members of one instance group that reach a shadow map, drawn depth only with one
    /// <see cref="Frame.DrawMeshInstanced"/> of <paramref name="item"/>'s surface at each of
    /// <paramref name="worlds"/> (<see cref="Shadows.ShadowPass"/>); as <see cref="DrawItem"/> otherwise.</summary>
    internal void DrawCasterCopies(Frame frame, in DrawItem item, InstanceBuffer worlds, Camera camera, SceneSettings scene,
        PolygonOffset offset)
    {
        item.Source.Combine(item, _combined);
        PrepareMaterial();
        var mesh = item.Source.GetMesh(item, out _);
        frame.DrawMeshInstanced(mesh, _material, worlds, camera, scene, item.Depth, _combined.Blend, colorWrite: false, offset);
    }

    bool PrepareCamera(CameraPass pass)
    {
        var cam = pass.Camera;
        // a camera placed at a mirror image (Entity.MirrorOf) culls the other way round
        _camera.Mirrored = cam.IsMirrored;
        if (!Matrix4x4.Invert(pass.Transform, out var view) || !IsFinite(view)) return false;
        _camera.View = view;
        // CameraProjMode: values other than 2 project as perspective (None never reaches the list)
        _camera.Projection = cam.Projection == CameraProjection.Orthographic
            ? CameraProjection.Orthographic : CameraProjection.Perspective;
        _camera.Zoom = cam.Zoom;
        _camera.Near = cam.Near;
        _camera.Far = cam.Far;
        _camera.Viewport = cam.Viewport;
        _camera.Fog = cam.Fog == FogMode.Linear ? FogMode.Linear : FogMode.None;
        _camera.FogColor = Truncated(cam.FogRgb);
        _camera.FogNear = cam.FogNear;
        _camera.FogFar = cam.FogFar;
        _camera.ClipPlane = pass.ClipPlane;   // a world plane: the same in the camera's mirror passes
        return true;
    }

    static bool IsFinite(in Matrix4x4 m) =>
        float.IsFinite(m.M11) && float.IsFinite(m.M12) && float.IsFinite(m.M13) && float.IsFinite(m.M14) &&
        float.IsFinite(m.M21) && float.IsFinite(m.M22) && float.IsFinite(m.M23) && float.IsFinite(m.M24) &&
        float.IsFinite(m.M31) && float.IsFinite(m.M32) && float.IsFinite(m.M33) && float.IsFinite(m.M34) &&
        float.IsFinite(m.M41) && float.IsFinite(m.M42) && float.IsFinite(m.M43) && float.IsFinite(m.M44);

    /// <summary>The material of one item from its render state in <see cref="Combined"/> (for a model's surface the
    /// surface brush combined with the entity's render brush, <see cref="Brush.Combine"/>, brush.cpp:58-80), each
    /// layer's texture settings from its <see cref="WorldTexture"/> (brush.cpp <c>getRenderState</c>: matrix, blend
    /// and flags come from the texture).</summary>
    void PrepareMaterial()
    {
        var c = _combined;
        var m = _material;
        m.Rgb = c.Rgb;   // as combined, unclamped: Direct3D keeps the material as floats
        m.Alpha = c.Alpha;
        m.Shininess = c.Shininess;
        m.Blend = c.Blend;   // drawn with c.Blend itself (see DrawItems)
        m.Effects = c.Effects & KnownEffects;
        m.Sway = c.Sway;   // checked by the brushes; zero for the kinds that do not sway
        m.Ambient = c.Ambient;   // null, the scene's, unless the draw source set its own after combining
        for (var k = 0; k < Material.MaxLayers; k++)
        {
            var t = k < c.LayerCount && Brush.HasPicture(c, k) ? c.Textures[k]! : null;
            if (t is null || PictureLayer(k, t, c.Frames[k]) is not { } layer)
            {
                m.Layers[k] = null;
                continue;
            }
            layer.Blend = t.Blend;
            layer.CoordSource = t.CoordSource;   // a TextureCoords number drawn by its lowest bit (gxscene.cpp:136, TEX_COORDS2)
            layer.Scale = t.Scale;
            layer.Offset = t.Position;
            layer.RotationDegrees = t.RotationDegrees;
            layer.HasAlpha = (t.Flags & TextureFlags.Alpha) != 0;
            layer.Masked = (t.Flags & TextureFlags.Masked) != 0;
            layer.SphereMap = (t.Flags & TextureFlags.SphereMap) != 0;   // a cube layer ignores it
            layer.Role = t.Role;   // likewise
            layer.Distortion = t.Distortion;
            layer.Fresnel = t.Fresnel;   // a cube layer too
            m.Layers[k] = layer;
        }
    }

    /// <summary>Layer <paramref name="k"/>'s reused <see cref="TextureLayer"/> holding frame <paramref name="frame"/> of
    /// <paramref name="t"/>: its engine texture, or for a cube map its engine cube and the mode it is drawn with
    /// (<see cref="WorldTexture.DrawnCubeMode"/>); null when there is no engine picture (made headless).</summary>
    TextureLayer? PictureLayer(int k, WorldTexture t, int frame)
    {
        if (t.IsCube)
        {
            if (t.GetCubeFrame(frame) is not { } cube) return null;
            var cubeLayer = _layers[k] ??= new TextureLayer();
            cubeLayer.Cube = cube;
            cubeLayer.CubeMode = t.DrawnCubeMode(frame);
            return cubeLayer;
        }
        if (t.GetFrame(frame) is not { } texture) return null;
        var layer = _layers[k] ??= new TextureLayer();
        layer.Texture = texture;
        return layer;
    }

    // ------------------------------------------------------------------ cube maps (World.RenderCubeMap)

    /// <summary>The frames being drawn into by <see cref="RenderCubeMap"/> or <see cref="RenderCamera"/>, and which of
    /// them; null otherwise.</summary>
    TextureFrames? _drawnInto;
    int _drawnIntoFrame;

    /// <summary>
    /// <see cref="World.RenderCubeMap(Frame, WorldTexture, Vector3, Entity?)"/>: pass f of <paramref name="list"/> (one
    /// per face, <see cref="World.BuildCubeMapList"/>) drawn into face f of frame 0 of <paramref name="cube"/>, through
    /// its kept face targets, with no scissor. Items whose brush samples that frame are left out. Afterwards the frame's
    /// target, viewport, scissor and blend are as they were, <see cref="TrianglesRendered"/> is unchanged, and the
    /// texture's pixel copy is read back from the faces at its next use.
    /// </summary>
    public void RenderCubeMap(Frame frame, RenderList list, WorldTexture cube)
    {
        var frames = cube.CubeFrames;
        frames.Engine(0);   // pending pixel changes first: a camera that keeps colour keeps them
        var target = frame.Target;
        var viewport = frame.Viewport;
        var scissor = frame.Scissor;
        var blend = frame.Blend;
        var (triangles, drawCalls) = (TrianglesRendered, DrawCalls);
        PrepareScene(list);
        BeginShadowPeriod(frame, worldRender: false);
        (_drawnInto, _drawnIntoFrame) = (cube.Data.Frames, 0);
        _cubeShadows = true;
        _drawingCubeFaces = true;
        try
        {
            frame.Scissor = null;
            var face = new Rect(0, 0, frames.Size, frames.Size);
            for (var f = 0; f < list.Cameras.Count; f++)
            {
                frame.SetTarget(frames.FaceTarget(f));
                frames.MarkDrawn(0);
                // the first face drawn makes the maps (cascades around the centre); the others keep its set
                if (RenderPass(frame, list.Cameras[f], face)) _keepShadows = true;
            }
        }
        finally
        {
            (_cubeShadows, _keepShadows) = (false, false);
            _drawnInto = null;
            _drawingCubeFaces = false;
            if (frame.Target != target) frame.SetTarget(target);
            frame.Viewport = viewport;
            frame.Scissor = scissor;
            frame.Blend = blend;
            (TrianglesRendered, DrawCalls) = (triangles, drawCalls);
            ForgetTextures();
        }
        RaiseWarnings();
    }

    /// <summary>Whether the item just combined samples the frame being drawn into (frame 0 of a cube map in
    /// <see cref="RenderCubeMap"/>, a 2D frame in <see cref="RenderCamera"/>; a draw cannot sample what it draws into):
    /// such items are left out.</summary>
    bool SamplesTheTextureDrawnInto()
    {
        if (_drawnInto is not { } drawnInto) return false;
        var c = _combined;
        for (var k = 0; k < c.LayerCount && k < Material.MaxLayers; k++)
            if (Brush.HasPicture(c, k) && c.Frames[k] == _drawnIntoFrame && ReferenceEquals(c.Textures[k]!.Data.Frames, drawnInto))
                return true;
        return false;
    }

    // ------------------------------------------------------------------ a camera into a texture (CameraEntity.RenderTo)

    /// <summary>The depth textures of the targets over texture frames, one per size.</summary>
    readonly SharedDepthTextures _depths = new();

    /// <summary>How many shared depth textures are kept (for tests).</summary>
    internal int SharedDepthTextureCount => _depths.Count;

    /// <summary>
    /// <see cref="CameraEntity.RenderTo"/>: the one pass of <paramref name="list"/> (<see cref="World.BuildRenderCameraList"/>)
    /// drawn into frame <paramref name="textureFrame"/> of <paramref name="texture"/> through its kept target, with no
    /// scissor and the shared depth cleared first. Items whose brush samples that frame are left out, and mirrors are not
    /// drawn (no pre-passes outside <see cref="Render"/>). A texture without an alpha channel is made opaque where the
    /// camera drew. Afterwards the frame's target, viewport, scissor and blend are as they were and
    /// <see cref="TrianglesRendered"/> is unchanged.
    /// </summary>
    public void RenderCamera(Frame frame, RenderList list, WorldTexture texture, int textureFrame)
    {
        if (list.IsEmpty) return;
        var pass = list.Cameras[0];
        if (VisiblePart(pass.Camera, texture.Width, texture.Height) is not { } visible) return;
        var target = frame.Target;
        var viewport = frame.Viewport;
        var scissor = frame.Scissor;
        var blend = frame.Blend;
        var (triangles, drawCalls) = (TrianglesRendered, DrawCalls);
        PrepareScene(list);
        BeginShadowPeriod(frame, worldRender: false);
        (_drawnInto, _drawnIntoFrame) = (texture.Data.Frames, textureFrame);
        try
        {
            frame.Scissor = null;
            frame.SetTarget(texture.FrameTarget(textureFrame, _depths));
            frame.ClearDepth();   // the whole of it: the depth texture is shared by every frame of this size
            if (RenderPass(frame, pass, visible) && !texture.HasAlphaChannel) MakeOpaque(frame, visible);
        }
        finally
        {
            _drawnInto = null;
            if (frame.Target != target) frame.SetTarget(target);
            frame.Viewport = viewport;
            frame.Scissor = scissor;
            frame.Blend = blend;
            (TrianglesRendered, DrawCalls) = (triangles, drawCalls);
            ForgetTextures();
        }
        RaiseWarnings();
    }

    /// <summary>Sets the alpha of <paramref name="area"/> of the current target to 1, leaving its colour: an opaque black
    /// rectangle added (colour + 0; alpha + 1, clamped). What a texture without an alpha channel holds, as
    /// <see cref="WorldTexture.SetPixels"/> makes it.</summary>
    static void MakeOpaque(Frame frame, Rect area)
    {
        frame.Viewport = null;
        frame.Blend = BlendMode.Additive;
        frame.DrawRectangle(area, Color.Black);
    }

    /// <summary>The multisampled target, made or remade at this size; null when the device cannot multisample (the
    /// engine then gives a 1-sample target): the render is drawn plainly, and is until <see cref="Release"/>.</summary>
    RenderTarget? AntialiasTarget(int width, int height)
    {
        if (_antialiasTarget is { IsDisposed: false } t && t.Width == width && t.Height == height) return t;
        _antialiasTarget?.Dispose();
        _antialiasTarget = null;
        var made = RenderTarget.Create(width, height, true, AntialiasSamples);
        if (made.Samples > 1) return _antialiasTarget = made;
        made.Dispose();
        _noMultisampling = true;
        return null;
    }

    /// <summary>Frees the antialiasing target (a new device may multisample again), the mirror target, the shadow atlas,
    /// the scene pictures, the instance buffer and the shared depth textures of <see cref="RenderCamera"/> (the targets
    /// over texture frames are remade at their next use).</summary>
    public void Release()
    {
        // after World.Clear nothing here may keep a freed entity reachable until the next render
        _lightItems = [];
        _world.CasterLists.Reset();
        _scene.Shadows = null;
        _shadowPass?.Release();
        ReleaseMirrorTarget();
        ReleaseScenePictures();
        _depths.Release();
        _instances.Release();
        _antialiasTarget?.Dispose();
        _antialiasTarget = null;
        _noMultisampling = false;
    }

    /// <summary>
    /// The engine mesh of <paramref name="surface"/>, made on first use and rebuilt in place when the surface's
    /// <see cref="Surface.Version"/> changed since. It hangs on the surface, which belongs to the mesh data shared
    /// by a model and its copies, so they all draw (and update) the same one; it is disposed when the last of them
    /// is freed. Triangles naming a vertex that does not exist are left out.
    /// </summary>
    internal static Mesh GpuMeshOf(Surface surface)
    {
        var mesh = surface.GpuMesh;
        if (mesh is { IsDisposed: false } && surface.GpuMeshVersion == surface.Version) return mesh;

        var source = surface.Vertices;
        var vertices = ArrayPool<Vertex3D>.Shared.Rent(Math.Max(1, source.Length));
        var indices = ArrayPool<uint>.Shared.Rent(Math.Max(3, surface.Triangles.Length * 3));
        try
        {
            for (var i = 0; i < source.Length; i++)
            {
                ref var v = ref source[i];
                var argb = v.Argb;
                vertices[i] = new Vertex3D
                {
                    Position = v.Coords.ToNumerics(),
                    Normal = v.Normal.ToNumerics(),
                    Color = new Color((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb, (byte)(argb >> 24)),
                    TexCoord0 = new Vector2(v.U0, v.V0),
                    TexCoord1 = new Vector2(v.U1, v.V1),
                };
            }
            var n = 0;
            foreach (var t in surface.Triangles)
            {
                if (!surface.IsValidTriangle(t)) continue;
                indices[n++] = (uint)t.V0;   // checked by IsValidTriangle
                indices[n++] = (uint)t.V1;   // checked by IsValidTriangle
                indices[n++] = (uint)t.V2;   // checked by IsValidTriangle
            }
            ReadOnlySpan<Vertex3D> vs = vertices.AsSpan(0, source.Length);
            ReadOnlySpan<uint> ts = indices.AsSpan(0, n);
            if (mesh is { IsDisposed: false }) mesh.Update(vs, ts);
            else surface.GpuMesh = mesh = Mesh.Create(vs, ts);
            surface.GpuMeshVersion = surface.Version;
            surface.GpuMeshTriangles = n / 3;
            return mesh;
        }
        finally
        {
            ArrayPool<Vertex3D>.Shared.Return(vertices);
            ArrayPool<uint>.Shared.Return(indices);
        }
    }

    /// <summary>A 0..1 colour in 8 bits as Blitz3D's gxScene stores ambient, fog and clear colours:
    /// <c>int(c * 255)</c> (clamped here), alpha opaque.</summary>
    static Color Truncated(Vector3 c) => new(Truncate(c.X), Truncate(c.Y), Truncate(c.Z));

    static byte Truncate(float c) => (byte)Math.Clamp((int)(c * 255), 0, 255);

    /// <summary>The ambient light in gxScene::setAmbient's steps of 1/255, <c>int(c * 255) / 255</c> per channel,
    /// but not clamped: a channel above 1 or below 0 is kept (Blitz3D packs it into 8 bits, where it would spill into
    /// the neighbouring channel).</summary>
    static Vector3 TruncatedSteps(Vector3 c) =>
        new(MathF.Truncate(c.X * 255) / 255, MathF.Truncate(c.Y * 255) / 255, MathF.Truncate(c.Z * 255) / 255);
}
