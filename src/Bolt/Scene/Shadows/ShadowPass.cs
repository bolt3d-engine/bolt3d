using System.Numerics;

namespace Bolt.Scene.Shadows;

/// <summary>
/// The caster pass: before a camera pass of whatever is rendering (<see cref="World.Render"/>,
/// <see cref="CameraEntity.RenderTo"/>, <see cref="World.RenderCubeMap(Frame, WorldTexture, Vector3, Entity?)"/>), the
/// shadow maps that pass needs, drawn depth only into tiles of one atlas (<see cref="RenderTarget.CreateDepthOnly"/>),
/// and the <see cref="ShadowSet"/> that tells the camera pass where they are. A directional light's three cascades are
/// fitted to the camera being drawn; a spot light has one map, a point light six, and those are reused within a
/// reuse period (see below).
/// </summary>
/// <remarks>
/// <para><b>Which lights.</b> The lights of the scene (<see cref="SceneSettings.Lights"/>, the first
/// <see cref="World.MaxLights"/> visible ones) whose <see cref="LightEntity.Shadows"/> is on. Each pass serves them in
/// this order: directional lights first (they have no position), then spot and point lights by their distance from the
/// camera, nearest first. At most <see cref="ShadowSet.MaxReceivedLights"/> lights get maps, with at most
/// <see cref="ShadowSet.MaxReceivedTiles"/> maps between them, at most <see cref="ShadowSet.MaxReceivedMatrixTiles"/> of
/// those of directional and spot lights (what the receiving shader takes): a light beyond that lights without shadow in
/// that pass and <see cref="World.Warning"/> is raised (once per world). A light whose maps do not all fit in the room
/// left in the atlas gets none in that pass, lights without shadow and raises <see cref="World.Warning"/> (once per
/// world, whichever light it was). A light whose maps cannot be made (a range or direction that is not usable, a camera
/// without a usable view) lights without shadow, silently.</para>
/// <para><b>Reuse period.</b> A period begins with the first render of a displayed frame (<see cref="Frame"/> begun
/// anew), and again when a second <see cref="World.Render"/> begins within one; renders into textures and cube maps
/// begin none of their own. Within a period:</para>
/// <list type="bullet">
/// <item>A light keeps the place in the atlas it was given by the first pass that served it; places are never moved or
/// given back until the period ends, so a reused tile stays where the shader finds it. A light first served by a later
/// pass (a second camera whose nearest lights differ, a render into a texture) takes room still free, or goes without.
/// Which lights get room first is decided by the order in which the passes of the period first serve them.</item>
/// <item>A spot or point light's maps are drawn by the first pass that serves it and reused by every later pass, of any
/// camera, render into a texture or cube-map face: they show the casters as that first pass saw them (an entity moved
/// between two renders of the period casts where it was, and as that pass's camera saw it: faded by distance, a
/// sprite facing that camera). They are drawn again, in the same place, when the light itself has moved or changed
/// its range, or a spot light has turned or changed its cone (a point light's faces follow the world's axes); a light whose shadow size changed takes a new place (its old
/// one stays taken until the period ends).</item>
/// <item>A directional light's cascades are drawn again for every pass, fitted to that pass's camera, in the same place.
/// The six faces of a cube map share one set of cascades, fitted around the cube's centre (each cascade holds the
/// sphere its end depth reaches from any face), drawn once per cube map.</item>
/// <item>Only the tiles being drawn are cleared, each alone; a tile no light of the current set owns is never sampled.</item>
/// </list>
/// <para><b>What is drawn.</b> The camera pass's caster items (<see cref="CameraPass.Casters"/>; an entity a cube map
/// hides is among them, as are surfaces showing the texture being drawn into: the atlas is the target), each into every map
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

    const string AtlasFullText = "A light's shadow maps did not fit in the shadow atlas, so it lights without shadows. " +
        "Use fewer shadow-casting lights or smaller shadow sizes.";

    // made once: the pass drops lights every frame and the world reports the warning once
    static readonly string LightLimitText = $"More lights cast shadows than can be drawn at once (at most " +
        $"{ShadowSet.MaxReceivedLights} lights and {ShadowSet.MaxReceivedTiles} shadow maps between them, at most " +
        $"{ShadowSet.MaxReceivedMatrixTiles} of them of directional and spot lights: a directional light has 3, a point " +
        "light 6, a spot light 1), so some light without shadows. The directional lights and the lights nearest the " +
        "camera come first.";

    /// <summary>What a light was given in the current reuse period.</summary>
    sealed class Placed
    {
        public int FirstTile;                 // in the atlas's Tiles; -1: no place
        public ShadowTileRequest Request;
        public bool Drawn;                    // spot, point: maps made this period (or found impossible: Count 0)
        public int Count;                     // spot, point: how many of Matrices
        public readonly Matrix4x4[] Matrices = new Matrix4x4[6];
        public Vector3 Position, Direction;   // the light as drawn
        public float Range, Cone;
        public float Near, Far;               // spot, point: the depth range of the maps (ShadowMaths.Reach)

        /// <summary>Whether the maps show <paramref name="light"/> as it is: same place and range, and for a spot light
        /// the same direction and cone (a point light's faces follow the world's axes, so turning it changes
        /// nothing).</summary>
        public bool Shows(Light light, bool spot) =>
            Position == light.Position && Range.Equals(light.Range)
            && (!spot || (Direction == light.Direction && Cone.Equals(light.OuterConeDegrees)));
    }

    readonly World _world;
    readonly WorldRenderer _renderer;
    readonly ShadowSet _set = new();
    readonly Camera _tileCamera = new() { View = Matrix4x4.Identity };
    readonly SceneSettings _depthScene = new() { MaxLights = 0 };
    readonly List<(int Index, LightEntity Entity, Light Light, float Order)> _lights = [];
    readonly Dictionary<LightEntity, Placed> _placed = [];
    readonly List<Placed> _spare = [];
    readonly Vector3[] _slice = new Vector3[8];
    readonly float[] _splits = new float[ShadowMaths.CascadeCount];
    RenderTarget? _atlasTarget;
    ShadowAtlas? _atlas;
    int _period = -1;
    Frame? _frame;                            // while a pass draws: the frame, the atlas made its target yet or not
    bool _targetSet;

    public ShadowPass(World world, WorldRenderer renderer)
    {
        _world = world;
        _renderer = renderer;
        // kept by the renderer and raised when the render is done: a World.Warning handler may render the world
        _depthScene.Warning += renderer.Warn;
    }

    void Warn(string key, string text) => _renderer.Warn(key, text);

    /// <summary>The atlas target, or null before the first pass with a shadow-casting light and after
    /// <see cref="Release"/> (for tests).</summary>
    internal RenderTarget? AtlasTarget => _atlasTarget;

    /// <summary>The set the last pass filled (for tests); its lights are those that got maps.</summary>
    internal ShadowSet Set => _set;

    /// <summary>How many caster draws the last pass made (for tests).</summary>
    internal int CasterDraws { get; private set; }

    /// <summary>How many tiles the last pass drew (each cleared, then its casters drawn).</summary>
    internal int TilesDrawn { get; private set; }

    /// <summary>
    /// The shadow maps for one camera pass: <paramref name="sceneLights"/> are the scene's lights
    /// (<see cref="SceneSettings.Lights"/>) and <paramref name="lights"/> the render list's, whose first ones they were
    /// made from (index i of one is index i of the other); <paramref name="camera"/> is the mesh-layer camera
    /// prepared for the pass (its view, projection, zoom, near and far), <paramref name="cameraWorld"/> its world matrix.
    /// <paramref name="period"/> names the reuse period (see <see cref="ShadowPass"/>): a number other than the last
    /// pass's begins a new one. With <paramref name="around"/>, directional cascades are fitted to spheres around that
    /// point (a cube map's centre) instead of the camera's view. Null, with nothing made or drawn, when no light casts
    /// shadows or the pass has no casters list. Otherwise the filled set (possibly without lights); the frame's target,
    /// viewport and scissor are as they were afterwards.
    /// </summary>
    public ShadowSet? Render(Frame frame, CameraPass pass, IReadOnlyList<Light> sceneLights,
        IReadOnlyList<LightItem> lights, Camera camera, in Matrix4x4 cameraWorld, int period, Vector3? around = null)
    {
        CasterDraws = 0;
        TilesDrawn = 0;
        if (pass.Casters is not { } casters) return null;
        GatherLights(sceneLights, lights, cameraWorld.Translation);
        if (_lights.Count == 0) return null;
        KeepWhatTheShaderTakes();

        var atlas = Atlas();
        if (period != _period)
        {
            _period = period;
            ForgetPlaces();
        }
        var depth = _atlasTarget!.DepthTexture;
        if (!depth.Compare) depth.Compare = true;   // receivers read it through sampler2DShadow
        _set.Begin(depth, atlas.Size);

        _depthScene.Time = _world.Time;
        var back = frame.Target;
        var viewport = frame.Viewport;
        var scissor = frame.Scissor;
        (_frame, _targetSet) = (frame, false);
        try
        {
            for (var i = 0; i < _lights.Count; i++)
            {
                var (index, entity, light, _) = _lights[i];
                var placed = PlaceOf(entity, atlas);
                if (placed.FirstTile < 0)
                {
                    // one key for the world, not one per light: keys must not grow with the lights a program makes
                    Warn(AtlasFullKey, AtlasFullText);
                    continue;
                }
                var first = placed.FirstTile;
                if (entity.Kind == LightKind.Directional)
                {
                    Directional(casters, index, entity, light, camera, cameraWorld, pass, first, around);
                    continue;
                }
                var isSpot = entity.Kind == LightKind.Spot;
                if (!placed.Drawn || !placed.Shows(light, isSpot))
                {
                    placed.Drawn = false;   // until every tile is drawn: a draw that throws leaves them to be drawn again
                    (placed.Position, placed.Direction, placed.Range, placed.Cone) =
                        (light.Position, light.Direction, light.Range, light.OuterConeDegrees);
                    placed.Count = 0;
                    if (ShadowMaths.Reach(light, out placed.Near, out placed.Far))
                    {
                        if (isSpot)
                        {
                            if (ShadowMaths.SpotMatrix(light) is { } spot)
                            {
                                placed.Matrices[0] = spot;
                                placed.Count = 1;
                            }
                        }
                        else if (ShadowMaths.PointMatrices(light, placed.Matrices.AsSpan(0, 6)))
                        {
                            placed.Count = 6;
                        }
                    }
                    for (var k = 0; k < placed.Count; k++)
                        DrawTile(casters, placed.Matrices[k], atlas.Tiles[first + k]);
                    placed.Drawn = true;
                }
                if (placed.Count == 0) continue;
                var shadow = _set.AddLight(index, entity.Kind, entity.ShadowSoftness);
                for (var k = 0; k < placed.Count; k++)   // near and far exact: the matrix's translated elements are not
                    shadow.AddTile(placed.Matrices[k], atlas.Tiles[first + k], near: placed.Near, far: placed.Far);
            }
        }
        finally
        {
            if (_targetSet)
            {
                frame.SetTarget(back);
                frame.Viewport = viewport;
                frame.Scissor = scissor;
            }
            _frame = null;
        }
        return _set;
    }

    /// <summary>The place of <paramref name="entity"/> in the atlas this period: the one it was given, or room taken now
    /// (when it has none yet, or its shadow size changed); <see cref="Placed.FirstTile"/> -1 when there is no room.</summary>
    Placed PlaceOf(LightEntity entity, ShadowAtlas atlas)
    {
        var request = ShadowAtlas.RequestFor(entity.Kind, entity.ShadowSize);
        if (!_placed.TryGetValue(entity, out var placed))
        {
            if (_spare.Count > 0)
            {
                placed = _spare[^1];
                _spare.RemoveAt(_spare.Count - 1);
            }
            else
            {
                placed = new Placed();
            }
            placed.FirstTile = -1;
            _placed.Add(entity, placed);
        }
        if (placed.FirstTile >= 0 && placed.Request == request) return placed;
        placed.FirstTile = atlas.Place(request);   // none yet, or a new size: the old place stays taken
        placed.Request = request;
        placed.Drawn = false;
        return placed;
    }

    /// <summary>Begins a reuse period: every place in the atlas free, no light placed.</summary>
    void ForgetPlaces()
    {
        _atlas?.Reset();
        foreach (var placed in _placed.Values) _spare.Add(placed);
        _placed.Clear();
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
        _lights.Sort(static (a, b) =>
        {
            var c = a.Order.CompareTo(b.Order);
            return c != 0 ? c : a.Index.CompareTo(b.Index);
        });
    }

    /// <summary>Drops from the gathered lights, in serving order, those the receiving shader has no room for: beyond
    /// <see cref="ShadowSet.MaxReceivedLights"/> lights, or whose maps would take the total above
    /// <see cref="ShadowSet.MaxReceivedTiles"/>, or a directional or spot light whose maps would take those of directional
    /// and spot lights above <see cref="ShadowSet.MaxReceivedMatrixTiles"/> (a later light with fewer maps, or a point
    /// light, may still fit). They get no place in the atlas, light without shadow, and the world is warned once.</summary>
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
            Warn(LightLimitKey, LightLimitText);
        }
        _lights.RemoveRange(kept, _lights.Count - kept);
    }

    /// <summary>The atlas, made at its first use (a new atlas begins with no place taken).</summary>
    ShadowAtlas Atlas()
    {
        if (_atlasTarget is { IsDisposed: false } && _atlas is not null) return _atlas;
        _atlasTarget?.Dispose();
        var size = ShadowAtlas.SizeFor(Texture.MaxSize);
        _atlasTarget = RenderTarget.CreateDepthOnly(size, size);
        _atlas = new ShadowAtlas(size);
        ForgetPlaces();
        return _atlas;
    }

    /// <summary>A directional light's cascades: for each, the slice of the camera's view it covers (or, with
    /// <paramref name="around"/>, the sphere its end reaches from that point: a 90-degree square view holds nothing
    /// farther than its view depth times the square root of 3), the square fitted to it, then the depth reaching back to
    /// the casters whose box overlaps that square (on the light's side of its far end). All three or none: a cascade that
    /// cannot be made leaves the light without shadow.</summary>
    void Directional(IReadOnlyList<CasterItem> casters, int index, LightEntity entity, Light light,
        Camera camera, in Matrix4x4 cameraWorld, CameraPass pass, int first, Vector3? around)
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
            float radius;
            if (around is { } centre)
            {
                _slice.AsSpan().Fill(centre);
                radius = _splits[k] * MathF.Sqrt(3);
                if (!(radius > 0) || !float.IsFinite(radius)) return;
            }
            else if (!ShadowMaths.FrustumSlice(cameraWorld, camera.Projection, camera.Zoom, camera.Near, vp.Width, vp.Height,
                    start, _splits[k], _slice, out radius))
            {
                return;
            }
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
        {
            DrawTile(casters, matrices[k], _atlas.Tiles[first + k]);
            shadow.AddTile(matrices[k], _atlas.Tiles[first + k], _splits[k]);
        }
    }

    /// <summary>Clears the tile and draws into it every caster whose box may reach its volume. The members of one
    /// instance group (<see cref="Entity.CopyInstance"/>) that reach it are drawn together, one instanced draw per
    /// surface (<see cref="InstanceBatcher"/>, as the camera pass does).</summary>
    void DrawTile(IReadOnlyList<CasterItem> casters, in Matrix4x4 worldToClip, Rect rect)
    {
        var frame = _frame!;
        if (!_targetSet)
        {
            frame.SetTarget(_atlasTarget);
            frame.Scissor = null;
            _targetSet = true;
        }
        frame.Viewport = rect;
        frame.ClearDepth();   // this tile only: the others may hold maps reused this period
        TilesDrawn++;
        _tileCamera.CustomProjection = worldToClip;
        _tileCamera.Viewport = rect;
        _tileItems.Clear();
        for (var i = 0; i < casters.Count; i++)
            if (MayReach(casters[i], worldToClip, ignoreNear: false)) _tileItems.Add(casters[i].Item);
        var together = _world.InstanceGroupCount > 0 && _instances.Begin(_tileItems);
        try
        {
            for (var i = 0; i < _tileItems.Count; i++)
            {
                var copies = together ? _instances.CopiesAt(i) : 1;
                if (copies == 0) continue;   // drawn with the first item of its batch
                var item = _tileItems[i];
                if (copies > 1)
                    _renderer.DrawCasterCopies(frame, item, _instances.Upload(i), _tileCamera, _depthScene, CasterOffset);
                else
                    _renderer.DrawItem(frame, item, _tileCamera, _depthScene, colorWrite: false, CasterOffset,
                        twoSided: item.Entity is Sprite);
                CasterDraws++;
            }
        }
        finally
        {
            _instances.End();
            _tileItems.Clear();   // holds no entity between passes
        }
    }

    readonly List<DrawItem> _tileItems = [];                 // the casters that reach the tile being drawn
    readonly InstanceBatcher _instances = new();             // the caster pass's own: the camera pass's is in use later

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

    /// <summary>Frees the atlas (made again by the next pass that needs it) and forgets every place in it.</summary>
    public void Release()
    {
        _instances.Release();
        _atlasTarget?.Dispose();
        _atlasTarget = null;
        _atlas = null;
        _period = -1;
        foreach (var placed in _placed.Values) _spare.Add(placed);
        _placed.Clear();
        _lights.Clear();   // holds the lights' entities
    }
}
