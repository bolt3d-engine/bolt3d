using System.Numerics;

namespace Bolt.Scene.Shadows;

/// <summary>
/// The caster pass: before a camera's own pass, the shadow maps of the lights that cast shadows, drawn depth only into
/// tiles of one atlas (<see cref="RenderTarget.CreateDepthOnly"/>), and the <see cref="ShadowSet"/> that tells the
/// camera pass where they are. A directional light's three cascades are fitted to the camera's view; a spot light has
/// one map, a point light six.
/// </summary>
/// <remarks>
/// <para><b>Which lights.</b> The lights of the scene (<see cref="SceneSettings.Lights"/>, the first
/// <see cref="World.MaxLights"/> visible ones) whose <see cref="LightEntity.Shadows"/> is on. They are served in
/// this order: directional lights first (they have no position), then spot and point lights by their distance from the
/// camera, nearest first. At most <see cref="ShadowSet.MaxReceivedLights"/> lights get maps, with at most
/// <see cref="ShadowSet.MaxReceivedTiles"/> maps between them, at most <see cref="ShadowSet.MaxReceivedMatrixTiles"/> of
/// those of directional and spot lights (what the receiving shader takes): a light beyond that
/// lights without shadow and <see cref="World.Warning"/> is raised (once per world). A light whose maps do not all
/// fit in the atlas gets none, lights without shadow and raises <see cref="World.Warning"/> (once per world,
/// whichever light it was). A light whose maps cannot be made (a range or direction that is not usable, a camera
/// without a usable view) lights without shadow, silently.</para>
/// <para><b>What is drawn.</b> The camera pass's caster items (<see cref="CameraPass.Casters"/>), each into every map
/// whose volume its world box may reach, through the same draw as the camera pass
/// (<see cref="WorldRenderer.DrawItem"/>): depth only, with <see cref="CasterOffset"/>, culled as the surface is (a
/// sprite, which casts only when the program said so, two-sided: its quad faces the camera, not the light), masked
/// textures with their holes, skinned and MD2 models in the pose drawn. No lights, no shadows
/// (<see cref="SceneSettings.Shadows"/> is null while the atlas is the target), no fog, no clip plane.</para>
/// <para><b>Depth.</b> A directional cascade reaches back towards the light to the casters that may shadow it (the box
/// of those whose square overlaps the cascade's), so a caster outside the camera's view still casts into it. Spot and
/// point maps reach from <see cref="Light.Range"/> / 100 (at most 1 unit) to ten times the range
/// (<see cref="ShadowMaths"/>).</para>
/// <para>The atlas is <see cref="ShadowAtlas.LargeSize"/> square, <see cref="ShadowAtlas.SmallSize"/> where textures
/// cannot be that large; it is made by the first pass with a shadow-casting light and freed by
/// <see cref="Release"/>.</para>
/// </remarks>
internal sealed class ShadowPass
{
    /// <summary>The depth offset of every caster draw: pushes the stored depth away from the light by a slope-scaled part
    /// and a few depth steps, against shadow acne on lit surfaces.</summary>
    internal static readonly PolygonOffset CasterOffset = new(Factor: 1.5f, Units: 4f);

    /// <summary>The key of the <see cref="World.Warning"/> raised (once per world) when a light's maps did not fit in
    /// the atlas.</summary>
    internal const string AtlasFullKey = "ShadowAtlasFull";

    /// <summary>The key of the <see cref="World.Warning"/> raised (once per world) when more lights cast shadows than
    /// the receiving shader takes (<see cref="ShadowSet.MaxReceivedLights"/>, <see cref="ShadowSet.MaxReceivedTiles"/>).</summary>
    internal const string LightLimitKey = "ShadowLightLimit";

    readonly World _world;
    readonly WorldRenderer _renderer;
    readonly ShadowSet _set = new();
    readonly Camera _tileCamera = new() { View = Matrix4x4.Identity };
    readonly SceneSettings _depthScene = new() { MaxLights = 0 };
    readonly List<(int Index, LightEntity Entity, Light Light, float Order)> _lights = [];
    ShadowTileRequest[] _requests = [];
    int[] _firstTile = [];
    readonly Vector3[] _slice = new Vector3[8];
    readonly float[] _splits = new float[ShadowMaths.CascadeCount];
    readonly Matrix4x4[] _faces = new Matrix4x4[6];
    RenderTarget? _atlasTarget;
    ShadowAtlas? _atlas;

    public ShadowPass(World world, WorldRenderer renderer)
    {
        _world = world;
        _renderer = renderer;
        _depthScene.Warning += world.Warn;
    }

    /// <summary>The atlas target, or null before the first pass with a shadow-casting light and after
    /// <see cref="Release"/> (for tests).</summary>
    internal RenderTarget? AtlasTarget => _atlasTarget;

    /// <summary>The set the last pass filled (for tests); its lights are those that got maps.</summary>
    internal ShadowSet Set => _set;

    /// <summary>How many caster draws the last pass made (for tests).</summary>
    internal int CasterDraws { get; private set; }

    /// <summary>
    /// The shadow maps for one camera pass: <paramref name="sceneLights"/> are the scene's lights
    /// (<see cref="SceneSettings.Lights"/>) and <paramref name="lights"/> the render list's, whose first ones they were
    /// made from (index i of one is index i of the other); <paramref name="camera"/> is the mesh-layer camera
    /// prepared for the pass (its view, projection, zoom, near and far), <paramref name="cameraWorld"/> its world matrix.
    /// Null, with nothing made or drawn, when no light casts shadows or the pass has no casters list. Otherwise the
    /// filled set (possibly without lights); the frame's target, viewport and scissor are as they were afterwards.
    /// </summary>
    public ShadowSet? Render(Frame frame, CameraPass pass, IReadOnlyList<Light> sceneLights,
        IReadOnlyList<LightItem> lights, Camera camera, in Matrix4x4 cameraWorld)
    {
        CasterDraws = 0;
        if (pass.Casters is not { } casters) return null;
        GatherLights(sceneLights, lights, cameraWorld.Translation);
        if (_lights.Count == 0) return null;
        KeepWhatTheShaderTakes();

        var atlas = Atlas();
        var target = _atlasTarget!;
        if (_requests.Length < _lights.Count)
        {
            _requests = new ShadowTileRequest[_lights.Count];
            _firstTile = new int[_lights.Count];
        }
        for (var i = 0; i < _lights.Count; i++)
            _requests[i] = ShadowAtlas.RequestFor(_lights[i].Entity.Kind, _lights[i].Entity.ShadowSize);
        atlas.Pack(_requests.AsSpan(0, _lights.Count), _firstTile);
        var depth = target.DepthTexture;
        if (!depth.Compare) depth.Compare = true;   // receivers read it through sampler2DShadow
        _set.Begin(depth, atlas.Size);

        _depthScene.Time = _world.Time;
        var back = frame.Target;
        var viewport = frame.Viewport;
        var scissor = frame.Scissor;
        try
        {
            frame.SetTarget(target);
            frame.Scissor = null;
            frame.ClearDepth();   // the whole atlas: every map starts at the far plane
            for (var i = 0; i < _lights.Count; i++)
            {
                var (index, entity, light, _) = _lights[i];
                if (_firstTile[i] < 0)
                {
                    // one key for the world, not one per light: keys must not grow with the lights a program makes
                    _world.Warn(AtlasFullKey, "A light's shadow maps did not fit in the shadow atlas, so it lights " +
                        "without shadows. Use fewer shadow-casting lights or smaller shadow sizes.");
                    continue;
                }
                var first = _firstTile[i];
                switch (entity.Kind)
                {
                    case LightKind.Directional:
                        Directional(frame, casters, index, entity, light, camera, cameraWorld, pass, first);
                        break;
                    case LightKind.Spot:
                        if (ShadowMaths.SpotMatrix(light) is { } spot)
                        {
                            var shadow = _set.AddLight(index, LightKind.Spot, entity.ShadowSoftness);
                            DrawTile(frame, casters, shadow, spot, atlas.Tiles[first], float.PositiveInfinity);
                        }
                        break;
                    default:
                        if (ShadowMaths.PointMatrices(light, _faces))
                        {
                            var shadow = _set.AddLight(index, LightKind.Point, entity.ShadowSoftness);
                            for (var f = 0; f < 6; f++)
                                DrawTile(frame, casters, shadow, _faces[f], atlas.Tiles[first + f], float.PositiveInfinity);
                        }
                        break;
                }
            }
        }
        finally
        {
            frame.SetTarget(back);
            frame.Viewport = viewport;
            frame.Scissor = scissor;
        }
        return _set;
    }

    /// <summary>The scene's lights that cast shadows, in serving order: directional first (in scene order), then by
    /// distance from <paramref name="eye"/> (ties in scene order).</summary>
    void GatherLights(IReadOnlyList<Light> sceneLights, IReadOnlyList<LightItem> lights, Vector3 eye)
    {
        _lights.Clear();
        for (var i = 0; i < sceneLights.Count && i < lights.Count; i++)
        {
            var entity = lights[i].Light;
            if (!entity.Shadows) continue;
            var light = sceneLights[i];
            var order = entity.Kind == LightKind.Directional ? -1 : Vector3.Distance(eye, light.Position);
            _lights.Add((i, entity, light, float.IsNaN(order) ? float.MaxValue : order));
        }
        _lights.Sort((a, b) =>
        {
            var c = a.Order.CompareTo(b.Order);
            return c != 0 ? c : a.Index.CompareTo(b.Index);
        });
    }

    /// <summary>Drops from the gathered lights, in serving order, those the receiving shader has no room for: beyond
    /// <see cref="ShadowSet.MaxReceivedLights"/> lights, or whose maps would take the total above
    /// <see cref="ShadowSet.MaxReceivedTiles"/>, or a directional or spot light whose maps would take those of directional
    /// and spot lights above <see cref="ShadowSet.MaxReceivedMatrixTiles"/> (a later light with fewer maps, or a point
    /// light, may still fit). They get no place in the
    /// atlas, light without shadow, and the world is warned once.</summary>
    void KeepWhatTheShaderTakes()
    {
        int kept = 0, tiles = 0, matrixTiles = 0;
        for (var i = 0; i < _lights.Count; i++)
        {
            var kind = _lights[i].Entity.Kind;
            var count = ShadowAtlas.RequestFor(kind, _lights[i].Entity.ShadowSize).TileCount;
            var matrix = kind == LightKind.Point ? 0 : count;
            if (kept < ShadowSet.MaxReceivedLights && tiles + count <= ShadowSet.MaxReceivedTiles
                && matrixTiles + matrix <= ShadowSet.MaxReceivedMatrixTiles)
            {
                _lights[kept++] = _lights[i];
                tiles += count;
                matrixTiles += matrix;
                continue;
            }
            _world.Warn(LightLimitKey, $"More lights cast shadows than can be drawn at once (at most {ShadowSet.MaxReceivedLights} " +
                $"lights and {ShadowSet.MaxReceivedTiles} shadow maps between them, at most {ShadowSet.MaxReceivedMatrixTiles} of " +
                "them of directional and spot lights: a directional light has 3, a point light 6, a spot light 1), so some light " +
                "without shadows. The directional lights and the lights nearest the camera come first.");
        }
        _lights.RemoveRange(kept, _lights.Count - kept);
    }

    /// <summary>The atlas, made at its first use.</summary>
    ShadowAtlas Atlas()
    {
        if (_atlasTarget is { IsDisposed: false } && _atlas is not null) return _atlas;
        _atlasTarget?.Dispose();
        var size = ShadowAtlas.SizeFor(Texture.MaxSize);
        _atlasTarget = RenderTarget.CreateDepthOnly(size, size);
        return _atlas = new ShadowAtlas(size);
    }

    /// <summary>A directional light's cascades: for each, the slice of the camera's view it covers, the square fitted
    /// to it, then the depth reaching back to the casters whose box overlaps that square (on the light's side of its far
    /// end). All three or none: a cascade that cannot be made leaves the light without shadow.</summary>
    void Directional(Frame frame, IReadOnlyList<CasterItem> casters, int index, LightEntity entity, Light light,
        Camera camera, in Matrix4x4 cameraWorld, CameraPass pass, int first)
    {
        var near = camera.Near;
        var distance = MathF.Min(entity.ShadowDistance, camera.Far);
        if (!(near > 0) || !float.IsFinite(near) || !float.IsFinite(distance)) return;
        ShadowMaths.CascadeSplits(near, distance, _splits);
        var vp = pass.Camera.Viewport;
        var size = (int)_atlas!.Tiles[first].Width;
        Span<Matrix4x4> matrices = stackalloc Matrix4x4[ShadowMaths.CascadeCount];
        var start = near;
        for (var k = 0; k < ShadowMaths.CascadeCount; k++)
        {
            if (!ShadowMaths.FrustumSlice(cameraWorld, camera.Projection, camera.Zoom, camera.Near, vp.Width, vp.Height,
                    start, _splits[k], _slice, out var radius)) return;
            if (ShadowMaths.DirectionalMatrix(light.Direction, _slice, radius, size) is not { } fitted) return;
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);
            for (var i = 0; i < casters.Count; i++)   // indexed: no enumerator allocated per cascade
            {
                var c = casters[i];
                if (!IsFinite(c.Min) || !IsFinite(c.Max)) continue;   // it would make the whole bound unusable
                if (!MayReach(c, fitted, ignoreNear: true)) continue;
                min = Vector3.Min(min, c.Min);
                max = Vector3.Max(max, c.Max);
            }
            if (ShadowMaths.DirectionalMatrix(light.Direction, _slice, radius, size, min, max) is not { } m) return;
            matrices[k] = m;
            start = _splits[k];
        }
        var shadow = _set.AddLight(index, LightKind.Directional, entity.ShadowSoftness);
        for (var k = 0; k < ShadowMaths.CascadeCount; k++)
            DrawTile(frame, casters, shadow, matrices[k], _atlas.Tiles[first + k], _splits[k]);
    }

    /// <summary>Adds the tile to <paramref name="shadow"/> and draws into it every caster whose box may reach its
    /// volume.</summary>
    void DrawTile(Frame frame, IReadOnlyList<CasterItem> casters, ShadowLight shadow, in Matrix4x4 worldToClip, Rect rect,
        float cascadeEnd)
    {
        shadow.AddTile(worldToClip, rect, cascadeEnd);
        _tileCamera.CustomProjection = worldToClip;
        _tileCamera.Viewport = rect;
        for (var i = 0; i < casters.Count; i++)
        {
            var c = casters[i];
            if (!MayReach(c, worldToClip, ignoreNear: false)) continue;
            _renderer.DrawItem(frame, c.Item, _tileCamera, _depthScene, colorWrite: false, CasterOffset,
                twoSided: c.Item.Entity is Sprite);
            CasterDraws++;
        }
    }

    /// <summary>False when the caster's box lies wholly outside one side of the clip volume of
    /// <paramref name="worldToClip"/> (the near side left out with <paramref name="ignoreNear"/>: for a directional
    /// light, a caster between the light and the cascade still casts); true otherwise ("may reach"). A box that is not
    /// finite may reach.</summary>
    static bool MayReach(in CasterItem c, in Matrix4x4 worldToClip, bool ignoreNear)
    {
        Span<Vector4> p = stackalloc Vector4[8];
        for (var k = 0; k < 8; k++)
        {
            var corner = new Vector3((k & 1) == 0 ? c.Min.X : c.Max.X, (k & 2) == 0 ? c.Min.Y : c.Max.Y,
                (k & 4) == 0 ? c.Min.Z : c.Max.Z);
            p[k] = Vector4.Transform(new Vector4(corner, 1), worldToClip);
        }
        return !AllOutside(p, static v => v.X < -v.W) && !AllOutside(p, static v => v.X > v.W)
            && !AllOutside(p, static v => v.Y < -v.W) && !AllOutside(p, static v => v.Y > v.W)
            && !AllOutside(p, static v => v.Z > v.W) && (ignoreNear || !AllOutside(p, static v => v.Z < -v.W));
    }

    static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    static bool AllOutside(ReadOnlySpan<Vector4> points, Func<Vector4, bool> outside)
    {
        foreach (var v in points)
            if (!outside(v)) return false;
        return true;
    }

    /// <summary>Frees the atlas (made again by the next pass that needs it).</summary>
    public void Release()
    {
        _atlasTarget?.Dispose();
        _atlasTarget = null;
        _atlas = null;
    }
}
