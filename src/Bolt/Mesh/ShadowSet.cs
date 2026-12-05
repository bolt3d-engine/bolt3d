using System.Numerics;

namespace Bolt;

/// <summary>
/// The shadow maps in effect for a scene (<see cref="SceneSettings.Shadows"/>): the atlas texture they live in and, for
/// each shadow-casting light, where its maps lie in that atlas and how to look them up. Rebuilt every frame by whoever
/// renders the maps: <see cref="Begin"/>, then <see cref="AddLight"/> and <see cref="ShadowLight.AddTile"/> per light.
/// The lists and tiles are reused, so rebuilding allocates nothing once the set has held as many lights as it holds now.
/// </summary>
/// <remarks>
/// <para><b>Conventions of a tile</b> (<see cref="ShadowTile"/>):</para>
/// <list type="bullet">
/// <item><see cref="ShadowTile.WorldToClip"/> takes a world point (row vector, <c>p * M</c>) into OpenGL clip space as
/// <see cref="Camera.GetProjection"/> does: after the divide by w, x and y run from -1 to 1 across the tile (+y at the
/// top of <see cref="ShadowTile.AtlasRect"/>) and z from -1 nearest the light to +1 farthest. Rendering the casters with
/// it as <c>uViewProj</c> into a viewport of <see cref="ShadowTile.AtlasRect"/> fills the tile.</item>
/// <item><see cref="ShadowTile.AtlasRect"/> is in atlas pixels with a top-left origin, as <see cref="Frame.Viewport"/>
/// takes it.</item>
/// <item><see cref="ShadowTile.WorldToAtlas"/> is <see cref="ShadowTile.WorldToClip"/> followed by the mapping into the
/// atlas texture: <c>a = p * WorldToAtlas</c>, then <c>a.xy / a.w</c> are texture coordinates of the atlas as it is
/// stored, bottom-up (as every depth texture drawn into: v = 0 at the bottom row of the picture), and <c>a.z / a.w</c>
/// is the depth the map holds there, 0 nearest the light to 1 farthest. A receiver is in shadow where its own depth is
/// greater than the stored one (plus a bias).</item>
/// <item>A spot or point light's matrix is a perspective one: its clip z is a linear function of its clip w, which
/// grows with the distance from the light (the shader reads the map's depth from w). A point light's six tiles are 90
/// degree faces along the world axes (see <see cref="ShadowLight"/>).</item>
/// <item>There is no guard border inside a tile: a receiver must clamp every filter tap to
/// <see cref="ShadowTile.UvBounds"/>, half a texel inside the tile, so no tap reads a neighbouring tile. A receiver
/// whose coordinates fall outside the tile, or whose depth is outside 0..1, is not covered by that tile and is lit by
/// it.</item>
/// </list>
/// </remarks>
public sealed class ShadowSet
{
    /// <summary>The most tiles one light can have: six, the faces of a point light.</summary>
    public const int MaxTilesPerLight = 6;

    /// <summary>The largest <see cref="ShadowLight.Softness"/> kept; larger values are clamped to it.</summary>
    public const float MaxSoftness = 16;

    /// <summary>The most lights of a set the mesh layer's shader darkens surfaces by: the first that fit, in the set's
    /// order. A light beyond them lights without shadow, so whoever fills the set gives maps to no more.</summary>
    public const int MaxReceivedLights = 4;

    /// <summary>The most tiles the lights the shader takes can have between them (a directional light's three
    /// cascades, a point light's six faces, a spot light's one): a light whose tiles would take the total above this is
    /// passed over (a later light with fewer tiles may still fit).</summary>
    public const int MaxReceivedTiles = 12;

    /// <summary>Of <see cref="MaxReceivedTiles"/>, the most that may belong to directional and spot lights (two
    /// directional lights' cascades, or one and three spot lights, say): the shader is sent a matrix for each of them,
    /// whereas a point light's faces are worked out from the light's position. A light whose tiles would take that count
    /// above this is passed over like one beyond <see cref="MaxReceivedTiles"/>.</summary>
    public const int MaxReceivedMatrixTiles = 6;

    /// <summary>Counts every change to the set, so what was worked out from it can be kept until it changes.</summary>
    internal int Version { get; private set; }

    /// <summary>What the shader's shadow piece worked out from the set (<see cref="Version"/> says for which state).</summary>
    internal object? ReceiverData { get; set; }

    internal void Changed() => Version++;

    readonly List<ShadowLight> _lights = [];
    readonly List<ShadowLight> _pool = [];

    /// <summary>The atlas texture holding every map of the set (a depth texture, bottom-up), or null when none has
    /// been made yet.</summary>
    public Texture? Atlas { get; private set; }

    /// <summary>The width and height of <see cref="Atlas"/> in pixels; tile rectangles are within 0..AtlasSize.</summary>
    public int AtlasSize { get; private set; }

    /// <summary>The shadow-casting lights that got tiles, in the order they were added. Read it with an index (a
    /// <c>foreach</c> over the interface allocates an enumerator).</summary>
    public IReadOnlyList<ShadowLight> Lights => _lights;

    /// <summary>Empties the set and sets the atlas for what is added next: a <see cref="TextureFormat.Depth24"/>
    /// texture with <see cref="Texture.Compare"/> on, <paramref name="atlasSize"/> pixels square (the shader reads it
    /// through <c>sampler2DShadow</c>), or null while none has been made.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="atlasSize"/> is not positive.</exception>
    /// <exception cref="ArgumentException"><paramref name="atlas"/> is not a Depth24 texture with comparison on, or is
    /// not <paramref name="atlasSize"/> pixels square.</exception>
    public void Begin(Texture? atlas, int atlasSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(atlasSize);
        if (atlas != null && (atlas.Format != TextureFormat.Depth24 || !atlas.Compare))
            throw new ArgumentException("A shadow atlas is a Depth24 texture with Compare on.", nameof(atlas));
        if (atlas != null && (atlas.Width != atlasSize || atlas.Height != atlasSize))
            throw new ArgumentException(
                $"The shadow atlas is {atlas.Width}x{atlas.Height} pixels; it must be {atlasSize}x{atlasSize}.", nameof(atlas));
        Atlas = atlas;
        AtlasSize = atlasSize;
        _lights.Clear();
        Changed();
    }

    /// <summary>
    /// Adds a light that has shadow maps; give its tiles next with <see cref="ShadowLight.AddTile"/>.
    /// <paramref name="softness"/> is kept in 0..<see cref="MaxSoftness"/>: NaN or below 0 becomes 0 (one tap, a hard
    /// edge), above the maximum becomes the maximum.
    /// </summary>
    /// <param name="lightIndex">The light's index in <see cref="SceneSettings.Lights"/>.</param>
    /// <param name="kind">The light's kind: a directional light's tiles are cascades, a point light's are six faces.</param>
    /// <param name="softness">How far apart the receiver's filter taps are spread; 0 for one tap.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="lightIndex"/> is negative or
    /// <paramref name="kind"/> is not a defined <see cref="LightKind"/>.</exception>
    public ShadowLight AddLight(int lightIndex, LightKind kind, float softness)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(lightIndex);
        if (kind is not (LightKind.Directional or LightKind.Point or LightKind.Spot))
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a kind of light.");
        if (_pool.Count == _lights.Count) _pool.Add(new ShadowLight(this));
        var light = _pool[_lights.Count];
        light.Reset(lightIndex, kind, softness > 0 ? MathF.Min(softness, MaxSoftness) : 0);
        _lights.Add(light);
        Changed();
        return light;
    }
}

/// <summary>One light of a <see cref="ShadowSet"/>: which light it is, its kind, its softness and 1 to
/// <see cref="ShadowSet.MaxTilesPerLight"/> tiles.</summary>
/// <remarks>
/// A directional light's tiles are its cascades, nearest first: a receiver uses the first tile whose
/// <see cref="ShadowTile.CascadeEnd"/> is beyond its view depth (its distance along the camera's view direction), and
/// none beyond the last one. A spot light has one tile. A point light has six, facing the world axes +X, -X, +Y, -Y,
/// +Z, -Z in that order: a receiver uses the face of the dominant axis of its direction from the light.
/// </remarks>
public sealed class ShadowLight
{
    readonly ShadowSet _set;
    readonly ShadowTile[] _tiles = new ShadowTile[ShadowSet.MaxTilesPerLight];
    int _count;

    internal ShadowLight(ShadowSet set) => _set = set;

    /// <summary>The light's index in <see cref="SceneSettings.Lights"/>.</summary>
    public int LightIndex { get; private set; }

    /// <summary>The light's kind.</summary>
    public LightKind Kind { get; private set; }

    /// <summary>How far apart the receiver's filter taps are spread, 0..<see cref="ShadowSet.MaxSoftness"/>; 0 is one
    /// tap and a hard edge.</summary>
    public float Softness { get; private set; }

    /// <summary>The tiles given so far.</summary>
    public ReadOnlySpan<ShadowTile> Tiles => _tiles.AsSpan(0, _count);

    internal void Reset(int lightIndex, LightKind kind, float softness)
    {
        LightIndex = lightIndex;
        Kind = kind;
        Softness = softness;
        _count = 0;
    }

    /// <summary>
    /// Adds a tile: the matrix the caster pass draws it with and its rectangle in the atlas (see the conventions on
    /// <see cref="ShadowSet"/>). <paramref name="cascadeEnd"/> is, for a directional light, the view depth at which this
    /// cascade ends; it is kept but not used for other kinds. For a spot or point light's perspective tile,
    /// <paramref name="near"/> and <paramref name="far"/> may give the distances along its view at which the matrix maps
    /// depth -1 and +1 (as a perspective projection's near and far): the receiver's depth numbers are then worked out
    /// from them exactly, rather than from the matrix, whose translated elements lose precision for a light far from the
    /// origin. Left out (NaN, the default), they are worked out from the matrix.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The matrix holds a value that is not finite, or for a directional
    /// light is not orthographic (its fourth column must be 0, 0, 0, 1: the shader reads a cascade's depth without a
    /// divide); the rectangle is not a positive area of whole pixels inside the atlas
    /// (0..<see cref="ShadowSet.AtlasSize"/>); <paramref name="cascadeEnd"/> is
    /// NaN; or only one of <paramref name="near"/> and <paramref name="far"/> is given, or they are not finite with
    /// 0 &lt; near &lt; far.</exception>
    /// <exception cref="InvalidOperationException">The light already has <see cref="ShadowSet.MaxTilesPerLight"/>
    /// tiles.</exception>
    public void AddTile(Matrix4x4 worldToClip, Rect atlasRect, float cascadeEnd = float.PositiveInfinity,
        float near = float.NaN, float far = float.NaN)
    {
        if (!IsFinite(worldToClip))
            throw new ArgumentOutOfRangeException(nameof(worldToClip), "A shadow tile's matrix must be finite.");
        if (Kind == LightKind.Directional
            && !(worldToClip.M14 == 0 && worldToClip.M24 == 0 && worldToClip.M34 == 0 && worldToClip.M44 == 1))
            throw new ArgumentOutOfRangeException(nameof(worldToClip),
                "A directional light's shadow tile needs an orthographic matrix (fourth column 0, 0, 0, 1).");
        float size = _set.AtlasSize;
        if (!(atlasRect.Width > 0 && atlasRect.Height > 0 && atlasRect.X >= 0 && atlasRect.Y >= 0
              && atlasRect.Right <= size && atlasRect.Bottom <= size))
            throw new ArgumentOutOfRangeException(nameof(atlasRect), atlasRect, $"A shadow tile must lie inside the {size}-pixel atlas.");
        if (!(float.IsInteger(atlasRect.X) && float.IsInteger(atlasRect.Y) && float.IsInteger(atlasRect.Width)
              && float.IsInteger(atlasRect.Height)))
            throw new ArgumentOutOfRangeException(nameof(atlasRect), atlasRect, "A shadow tile's rectangle must be whole pixels.");
        if (float.IsNaN(cascadeEnd))
            throw new ArgumentOutOfRangeException(nameof(cascadeEnd), cascadeEnd, "A cascade end must be a number.");
        if ((!float.IsNaN(near) || !float.IsNaN(far)) && !(near > 0 && far > near && float.IsFinite(far)))
            throw new ArgumentOutOfRangeException(nameof(near), near, "A tile's near and far must be finite with 0 < near < far.");
        if (_count == _tiles.Length)
            throw new InvalidOperationException($"A light has at most {ShadowSet.MaxTilesPerLight} shadow tiles.");

        // clip -> atlas texture coordinates: x from -1..1 to the tile's columns; y from -1..1 to its rows, the atlas
        // stored bottom-up (pixel row y from the top is v = 1 - y / size); z from -1..1 to 0..1.
        var sx = atlasRect.Width / (2 * size);
        var sy = atlasRect.Height / (2 * size);
        var ox = (atlasRect.X + atlasRect.Width / 2) / size;
        var oy = (size - atlasRect.Y - atlasRect.Height / 2) / size;
        var toAtlas = new Matrix4x4(
            sx, 0, 0, 0,
            0, sy, 0, 0,
            0, 0, 0.5f, 0,
            ox, oy, 0.5f, 1);
        var half = 0.5f / size;
        var bounds = new Vector4(
            atlasRect.X / size + half,
            (size - atlasRect.Bottom) / size + half,
            atlasRect.Right / size - half,
            (size - atlasRect.Y) / size - half);
        _tiles[_count++] = new ShadowTile(worldToClip, atlasRect, worldToClip * toAtlas, bounds, cascadeEnd, near, far);
        _set.Changed();
    }

    static bool IsFinite(in Matrix4x4 m) =>
        float.IsFinite(m.M11) && float.IsFinite(m.M12) && float.IsFinite(m.M13) && float.IsFinite(m.M14)
        && float.IsFinite(m.M21) && float.IsFinite(m.M22) && float.IsFinite(m.M23) && float.IsFinite(m.M24)
        && float.IsFinite(m.M31) && float.IsFinite(m.M32) && float.IsFinite(m.M33) && float.IsFinite(m.M34)
        && float.IsFinite(m.M41) && float.IsFinite(m.M42) && float.IsFinite(m.M43) && float.IsFinite(m.M44);
}

/// <summary>One shadow map of a light: a square (or rectangle) of the atlas and the matrices that reach it. See the
/// conventions on <see cref="ShadowSet"/>.</summary>
public readonly struct ShadowTile
{
    internal ShadowTile(Matrix4x4 worldToClip, Rect atlasRect, Matrix4x4 worldToAtlas, Vector4 uvBounds, float cascadeEnd,
        float near = float.NaN, float far = float.NaN)
    {
        Near = near;
        Far = far;
        WorldToClip = worldToClip;
        AtlasRect = atlasRect;
        WorldToAtlas = worldToAtlas;
        UvBounds = uvBounds;
        CascadeEnd = cascadeEnd;
    }

    /// <summary>World space to the tile's OpenGL clip space (z -1 nearest the light, +1 farthest): what the caster
    /// pass draws with.</summary>
    public Matrix4x4 WorldToClip { get; }

    /// <summary>The tile in atlas pixels, top-left origin (a <see cref="Frame.Viewport"/>).</summary>
    public Rect AtlasRect { get; }

    /// <summary>World space to the atlas: after the divide by w, xy are texture coordinates of the bottom-up atlas and
    /// z the depth 0..1 the map holds.</summary>
    public Matrix4x4 WorldToAtlas { get; }

    /// <summary>The texture coordinates a filter tap may read: (minU, minV, maxU, maxV), half a texel inside the
    /// tile.</summary>
    public Vector4 UvBounds { get; }

    /// <summary>For a directional light's cascade, the view depth at which it ends (a receiver nearer than this and
    /// beyond the previous cascade's end uses this tile); positive infinity when not given.</summary>
    public float CascadeEnd { get; }

    /// <summary>For a perspective tile, the distance along its view that the matrix maps to depth -1 (its near), as
    /// given to <see cref="ShadowLight.AddTile"/>; NaN when not given.</summary>
    public float Near { get; }

    /// <summary>For a perspective tile, the distance along its view that the matrix maps to depth +1 (its far); NaN when
    /// not given.</summary>
    public float Far { get; }
}
