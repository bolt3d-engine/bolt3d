using System.Globalization;
using System.Numerics;

namespace Bolt;

// The Shadows piece (ShaderFeatures.Shadows): a surface that receives shadows has each shadow-casting light's
// contribution multiplied by how much of that light reaches the pixel, looked up in the scene's shadow atlas.
internal sealed partial class ClassicShader
{
    /// <summary>Along the surface's normal, the receiver is moved towards the light by this many map texels (times the
    /// sine of the angle between normal and light: nothing for a surface facing the light, all of it at grazing
    /// angles) before the lookup; see <see cref="ShadowsPiece"/>.</summary>
    internal const float ShadowNormalBias = 1.0f;

    /// <summary>Added to <see cref="ShadowNormalBias"/> for each unit of softness: the filter taps reach that much
    /// further over the map.</summary>
    internal const float ShadowNormalBiasPerSoftness = 1.5f;

    /// <summary>Along the direction to the light, the receiver is moved by this many map texels before the lookup.</summary>
    internal const float ShadowLightBias = 0.5f;

    /// <summary>The part of a cascade's end depth over which it is blended into the next cascade, and of the shadow
    /// distance (the last cascade's end) over which the shadow fades out: the last tenth.</summary>
    internal const float ShadowBlendFraction = 0.1f;

    // Before the piece: static fields are set in the order they are written, and the piece takes this text.
    private static string Glsl(float value) => value.ToString("0.0#####", CultureInfo.InvariantCulture);

    private static readonly string ShadowDeclarations = $$"""
        uniform sampler2DShadow uShadowAtlas;
        uniform vec4 uShadowSlot[{{ShadowSet.MaxReceivedLights}}];     // x light index (-1: none), y first tile, z softness in texels, w one atlas texel in uv
        uniform vec4 uShadowParam[{{ShadowSet.MaxReceivedLights}}];    // w kind (1 directional, 2 point, 3 spot); directional: xyz cascade ends in view
                                        // depth; point, spot: depth = x + y / w, z world size of a texel at w = 1
        uniform vec4 uShadowRect[{{ShadowSet.MaxReceivedTiles}}];    // per tile: the uv a tap may read (min u, min v, max u, max v)
        uniform vec4 uShadowRow[{{3 * ShadowSet.MaxReceivedMatrixTiles}}];     // per directional or spot tile (the first tiles) three rows:
                                        // atlas u, atlas v (times w for spot), depth or w

        // The pixel's world position moved off its surface towards the light (L, unit): by texel (the world size of a
        // map texel here) along L, and along the mesh's normal by more the more the light grazes and the softer the edge.
        vec3 shadowReceiver(vec3 L, float texel, float softness) {
            vec3 p = vWorldPosition + L * (texel * {{Glsl(ShadowLightBias)}});
            vec3 n = vWorldNormal;
            float len = dot(n, n);
            if (len > 0.0) {
                n *= inversesqrt(len);
                float nl = dot(n, L);
                if (nl < 0.0) { n = -n; nl = -nl; }     // the side the light is on
                p += n * (texel * ({{Glsl(ShadowNormalBias)}} + {{Glsl(ShadowNormalBiasPerSoftness)}} * softness) * sqrt(max(1.0 - nl * nl, 0.0)));
            }
            return p;
        }

        // How much of the light reaches atlas point uv at depth by one tile's map: 1 lit, 0 shadowed; one tap, or 3 x 3
        // taps softness texels apart, each held inside the tile. -1 when (asked only with mustHold) uv is outside the
        // tile's square.
        float shadowLookup(int tile, vec2 uv, float depth, vec4 slot, bool mustHold) {
            vec4 rect = uShadowRect[tile];
            float edge = 0.5 * slot.w;
            if (mustHold && (uv.x < rect.x - edge || uv.y < rect.y - edge || uv.x > rect.z + edge || uv.y > rect.w + edge)) return -1.0;
            float spread = slot.z * slot.w;
            if (spread <= 0.0) return textureLod(uShadowAtlas, vec3(clamp(uv, rect.xy, rect.zw), depth), 0.0);
            float sum = 0.0;
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                    sum += textureLod(uShadowAtlas, vec3(clamp(uv + vec2(float(x), float(y)) * spread, rect.xy, rect.zw), depth), 0.0);
            return sum / 9.0;
        }

        // A directional or spot tile at p, through its three rows; -1 behind a spot light or (with mustHold) outside it.
        float shadowTile(int tile, vec3 p, vec4 slot, vec4 param, bool mustHold) {
            vec4 q = vec4(p, 1.0);
            vec3 a = vec3(dot(q, uShadowRow[3 * tile]), dot(q, uShadowRow[3 * tile + 1]), dot(q, uShadowRow[3 * tile + 2]));
            if (param.w < 1.5) return shadowLookup(tile, a.xy, a.z, slot, mustHold);
            if (a.z <= 0.0) return -1.0;
            return shadowLookup(tile, a.xy / a.z, param.x + param.y / a.z, slot, mustHold);
        }

        // A point light's face at v = p - light, the face of v's dominant axis, in the order +X, -X, +Y, -Y, +Z, -Z, each
        // a 90-degree view along its axis whose right and up are those of ShadowMaths.PointMatrices: a = (right, up,
        // axis) coordinates of v, clip xy = a.xy, w = a.z. The tile's rectangle gives its place in the atlas.
        float shadowFace(int first, vec3 v, vec4 slot, vec4 param) {
            vec3 m = abs(v);
            int face;
            vec3 a;
            if (m.x >= m.y && m.x >= m.z) {
                if (v.x > 0.0) { face = 0; a = vec3(-v.z, v.y, v.x); } else { face = 1; a = vec3(v.z, v.y, -v.x); }
            } else if (m.y >= m.z) {
                if (v.y > 0.0) { face = 2; a = vec3(-v.x, v.z, v.y); } else { face = 3; a = vec3(v.x, v.z, -v.y); }
            } else {
                if (v.z > 0.0) { face = 4; a = v; } else { face = 5; a = vec3(-v.x, v.y, -v.z); }
            }
            if (a.z <= 0.0) return -1.0;
            vec4 rect = uShadowRect[first + face];
            vec2 centre = 0.5 * (rect.xy + rect.zw);
            vec2 extent = 0.5 * (rect.zw - rect.xy) + 0.5 * slot.w;   // the rectangle is half a texel inside the tile
            return shadowLookup(first + face, centre + extent * (a.xy / a.z), param.x + param.y / a.z, slot, false);
        }

        // A directional light's cascade k at the pixel.
        float shadowCascade(int tile, vec3 L, vec4 slot, vec4 param) {
            float texel = slot.w / max(length(uShadowRow[3 * tile].xyz), 1e-20);   // uv per world unit -> world units per texel
            return shadowTile(tile, shadowReceiver(L, texel, slot.z), slot, param, true);
        }

        // How much of light i reaches the pixel: 1 for a light without shadow maps.
        float shadowVisibility(int i) {
            for (int s = 0; s < {{ShadowSet.MaxReceivedLights}}; s++) {
                vec4 slot = uShadowSlot[s];
                if (slot.x != float(i)) continue;
                vec4 param = uShadowParam[s];
                int first = int(slot.y + 0.5);
                if (param.w < 1.5) {
                    float depth = vViewDepth;
                    if (!(depth < param.z)) return 1.0;             // beyond the shadow distance
                    int k = depth < param.x ? 0 : (depth < param.y ? 1 : 2);
                    float end = param[k];
                    vec3 L = -uLightDir[i].xyz;
                    float lit = shadowCascade(first + k, L, slot, param);
                    if (lit < 0.0) {
                        // the moved receiver left cascade k's square (near its end, at a high softness): the next
                        // cascade, larger, may still hold it
                        if (k < 2 && param[k + 1] > end) lit = shadowCascade(first + k + 1, L, slot, param);
                        return lit < 0.0 ? 1.0 : lit;
                    }
                    float t = clamp((depth - end * {{Glsl(1 - ShadowBlendFraction)}}) / (end * {{Glsl(ShadowBlendFraction)}}), 0.0, 1.0);
                    if (t > 0.0) {
                        float next = 1.0;                           // after the last cascade: no shadow
                        if (k < 2 && param[k + 1] > end) {
                            next = shadowCascade(first + k + 1, L, slot, param);
                            if (next < 0.0) next = lit;
                        }
                        lit = mix(lit, next, t);
                    }
                    return lit;
                }
                vec3 toLight = uLightPos[i].xyz - vWorldPosition;
                float dist = length(toLight);
                if (dist <= 0.0) return 1.0;
                vec3 p = shadowReceiver(toLight / dist, param.z * dist, slot.z);
                float lit = param.w > 2.5 ? shadowTile(first, p, slot, param, true) : shadowFace(first, p - uLightPos[i].xyz, slot, param);
                return lit < 0.0 ? 1.0 : lit;
            }
            return 1.0;
        }
        """;

    /// <summary>
    /// The piece that makes a surface receive shadows. On for a draw when the scene has a shadow set
    /// (<see cref="SceneSettings.Shadows"/>) with an atlas and at least one light the shader can take
    /// (<see cref="ShadowUniforms"/>), the material receives (<see cref="Material.ReceivesShadows"/>) and is lit at all
    /// (not full bright, <see cref="SceneSettings.MaxLights"/> above 0). The draw is then lit per pixel
    /// (<see cref="ShaderFeatures.Shadows"/> brings <see cref="ShaderFeatures.PerPixel"/>), and each light of the set
    /// is multiplied by its visibility at the pixel; a light that is not in the set keeps factor 1. The shadow maps
    /// themselves are drawn with no set in the scene, so the piece is off while the atlas is the target.
    /// </summary>
    /// <remarks>
    /// <para><b>Limits.</b> The shader takes <see cref="ShadowSet.MaxReceivedLights"/> lights with
    /// <see cref="ShadowSet.MaxReceivedTiles"/> tiles between them, at most <see cref="ShadowSet.MaxReceivedMatrixTiles"/>
    /// of them directional or spot tiles; lights of the set beyond that light without shadow. Fragment uniform vectors:
    /// <c>uShadowSlot[4]</c>, <c>uShadowParam[4]</c>, <c>uShadowRect[12]</c> and <c>uShadowRow[18]</c> (rows only for
    /// directional and spot tiles: a point light's faces are worked out from its position), 38 in all, beside the 163 of
    /// the per-pixel program without pieces (the lights take 128): 201 of the 224 OpenGL ES 3.0 guarantees.</para>
    /// <para><b>Lookup.</b> The pixel's interpolated world position (never the flat one of a flat-shaded triangle) is
    /// moved towards the light: along the mesh's interpolated normal by (<see cref="ShadowNormalBias"/> +
    /// <see cref="ShadowNormalBiasPerSoftness"/> x softness) texels times sin(angle between normal and light), and
    /// along the direction to the light by <see cref="ShadowLightBias"/> texels, a texel being the world size of one
    /// map texel at the pixel (for a spot or point light it grows with the distance from the light). The caster pass
    /// adds its polygon offset. The map is compared there with hardware 2 x 2 filtering: one tap for softness 0,
    /// otherwise 3 x 3 taps <c>softness</c> texels apart, averaged; every tap is held inside the tile
    /// (<see cref="ShadowTile.UvBounds"/>).</para>
    /// <para><b>Which tile.</b> Directional: the first cascade whose end is beyond the pixel's view depth
    /// (<c>vViewDepth</c>); over the last tenth of its end depth it is blended into the next cascade, and the last
    /// cascade into "no shadow" (so shadows fade out over the last tenth of the shadow distance). When the cascade
    /// does not hold the (moved) pixel, the next cascade is used alone; when that does not either (or there is none),
    /// the pixel counts as lit. A next cascade of a blend that does not hold the pixel is left out of the blend. Spot: its one
    /// tile; outside it, or behind the light, lit. Point: the face of the dominant axis of the direction from the light
    /// (<c>uLightPos</c>) to the (moved) pixel, in the order +X, -X, +Y, -Y, +Z, -Z; the face's matrix is not sent but
    /// rebuilt in the shader with the face orientations of the scene layer's <c>ShadowMaths.PointMatrices</c> (the
    /// depth from w as for a spot light, the place in the atlas from the tile's rectangle), so a point light's tiles must
    /// be made with those matrices from the scene light's own position.</para>
    /// </remarks>
    internal static readonly ShaderPiece ShadowsPiece = new(ShaderFeatures.Shadows,
        IsOn: static context => ShadowsOn(context),
        FragmentDeclarations: ShadowDeclarations,
        LightFactor: "factor *= shadowVisibility(i);",
        Send: static (uniforms, context) => SendShadows(uniforms, context));

    private static bool ShadowsOn(in DrawContext context)
    {
        if (context.Scene.Shadows is not { Atlas: { IsDisposed: false } } set) return false;
        var material = context.Material;
        if (!material.ReceivesShadows || (material.Effects & MaterialEffects.FullBright) != 0) return false;
        return context.Scene.MaxLights > 0 && ShadowUniforms.Of(set).Lights > 0;
    }

    private static void SendShadows(ShaderUniforms uniforms, in DrawContext context)
    {
        if (context.Scene.Shadows is not { } set) return;
        var numbers = ShadowUniforms.Of(set);
        uniforms.Set("uShadowSlot", numbers.Slots);
        uniforms.Set("uShadowParam", numbers.Params);
        if (numbers.Tiles > 0) uniforms.Set("uShadowRect", numbers.Rects.AsSpan(0, numbers.Tiles));
        if (numbers.MatrixTiles > 0) uniforms.Set("uShadowRow", numbers.Rows.AsSpan(0, 3 * numbers.MatrixTiles));
        uniforms.ShadowAtlas = set.Atlas;
    }

    /// <summary>
    /// What the Shadows piece sends for a <see cref="ShadowSet"/>: worked out once for each state of the set (it is
    /// kept on the set until the set changes) and sent with every receiving draw.
    /// </summary>
    /// <remarks>
    /// The lights taken are the first of the set, in its order, that fit: at most
    /// <see cref="ShadowSet.MaxReceivedLights"/>, and a light is passed over when its tiles would take the total above
    /// <see cref="ShadowSet.MaxReceivedTiles"/>, or a directional or spot light's would take the directional and spot
    /// tiles above <see cref="ShadowSet.MaxReceivedMatrixTiles"/> (a later, smaller one may still fit). A directional light uses up to
    /// its first three tiles, a spot light its first, a point light needs six. A spot or point light whose matrix is
    /// not a perspective one (clip z a linear function of clip w, w growing with the distance) is passed over.
    /// </remarks>
    internal sealed class ShadowUniforms
    {
        /// <summary>Per light taken: x its index in the scene's lights (-1 for an unused slot), y its first tile, z its
        /// softness (the distance between filter taps, in map texels), w the size of one atlas texel in texture
        /// coordinates.</summary>
        public readonly Vector4[] Slots = new Vector4[ShadowSet.MaxReceivedLights];

        /// <summary>Per light taken: w its kind (1 directional, 2 point, 3 spot). Directional: xyz the view depths its
        /// cascades end at (a missing cascade repeats the last end). Spot and point: the map's depth of a point is
        /// <c>x + y / w</c> (w: the tile's clip w, its third row), and z is the world size of one map texel at w = 1.</summary>
        public readonly Vector4[] Params = new Vector4[ShadowSet.MaxReceivedLights];

        /// <summary>Per tile: the texture coordinates a tap may read (<see cref="ShadowTile.UvBounds"/>).</summary>
        public readonly Vector4[] Rects = new Vector4[ShadowSet.MaxReceivedTiles];

        /// <summary>Per directional or spot tile (tiles 0 to <see cref="MatrixTiles"/> - 1), three rows to dot with
        /// (world position, 1): atlas u and v (times w for a spot light), then the map's depth 0..1 (directional) or w
        /// (spot). A point light's faces have none: the shader works them out from the light's position.</summary>
        public readonly Vector4[] Rows = new Vector4[3 * ShadowSet.MaxReceivedMatrixTiles];

        /// <summary>How many lights were taken.</summary>
        public int Lights { get; private set; }

        /// <summary>How many tiles they have between them: first the directional and spot lights' tiles, then the
        /// point lights' faces.</summary>
        public int Tiles { get; private set; }

        /// <summary>How many of <see cref="Tiles"/> are directional or spot tiles, which have <see cref="Rows"/>.</summary>
        public int MatrixTiles { get; private set; }

        private readonly int[] _taken = new int[ShadowSet.MaxReceivedLights];    // per slot: the light's index in the set
        private readonly int[] _counts = new int[ShadowSet.MaxReceivedLights];   // per slot: its tiles
        private int _version = -1;

        /// <summary>The numbers for the set as it is now.</summary>
        public static ShadowUniforms Of(ShadowSet set)
        {
            var numbers = set.ReceiverData as ShadowUniforms;
            if (numbers == null) set.ReceiverData = numbers = new ShadowUniforms();
            if (numbers._version != set.Version)
            {
                numbers.Fill(set);
                numbers._version = set.Version;
            }
            return numbers;
        }

        private void Fill(ShadowSet set)
        {
            Lights = Tiles = MatrixTiles = 0;
            float texel = 1f / set.AtlasSize;
            var lights = set.Lights;
            // which lights: the first that fit, in the set's order
            int pointTiles = 0;
            for (int i = 0; i < lights.Count && Lights < ShadowSet.MaxReceivedLights; i++)
            {
                var light = lights[i];
                var tiles = light.Tiles;
                bool point = light.Kind == LightKind.Point;
                int count = light.Kind switch
                {
                    LightKind.Directional => Math.Min(tiles.Length, 3),
                    LightKind.Point => tiles.Length >= 6 ? 6 : 0,
                    _ => Math.Min(tiles.Length, 1),
                };
                if (count == 0 || MatrixTiles + pointTiles + count > ShadowSet.MaxReceivedTiles) continue;
                if (!point && MatrixTiles + count > ShadowSet.MaxReceivedMatrixTiles) continue;
                Vector4 param;
                if (light.Kind == LightKind.Directional)
                {
                    // an end that was not given (infinity) is kept finite for the shader's arithmetic
                    float e0 = MathF.Min(tiles[0].CascadeEnd, 1e30f);
                    float e1 = count > 1 ? MathF.Min(tiles[1].CascadeEnd, 1e30f) : e0;
                    float e2 = count > 2 ? MathF.Min(tiles[2].CascadeEnd, 1e30f) : e1;
                    param = new Vector4(e0, e1, e2, 1);
                }
                else
                {
                    if (!Perspective(tiles[0], out float c, out float d, out float texelAtOne)) continue;
                    param = new Vector4(c, d, texelAtOne, point ? 2 : 3);
                }
                _taken[Lights] = i;
                _counts[Lights] = count;
                Params[Lights] = param;
                Lights++;
                if (point) pointTiles += count;
                else MatrixTiles += count;
            }
            // where their tiles go: directional and spot tiles first (rows at 3 x tile), then the point lights' faces
            int matrixNext = 0, pointNext = MatrixTiles;
            for (int s = 0; s < Lights; s++)
            {
                var light = lights[_taken[s]];
                var tiles = light.Tiles;
                bool point = light.Kind == LightKind.Point;
                int first = point ? pointNext : matrixNext;
                Slots[s] = new Vector4(light.LightIndex, first, light.Softness, texel);
                for (int k = 0; k < _counts[s]; k++)
                {
                    int t = first + k;
                    Rects[t] = tiles[k].UvBounds;
                    if (point) continue;
                    var m = tiles[k].WorldToAtlas;
                    Rows[3 * t] = new Vector4(m.M11, m.M21, m.M31, m.M41);
                    Rows[3 * t + 1] = new Vector4(m.M12, m.M22, m.M32, m.M42);
                    Rows[3 * t + 2] = light.Kind == LightKind.Directional
                        ? new Vector4(m.M13, m.M23, m.M33, m.M43) : new Vector4(m.M14, m.M24, m.M34, m.M44);
                }
                if (point) pointNext += _counts[s];
                else matrixNext += _counts[s];
            }
            Tiles = pointNext;
            for (int s = Lights; s < Slots.Length; s++)
            {
                Slots[s] = new Vector4(-1, 0, 0, texel);
                Params[s] = default;
            }
        }

        /// <summary>
        /// For a perspective tile: the map's depth as a function of clip w, <c>depth = c + d / w</c>, and the world size
        /// of one map texel at w = 1. A perspective projection makes clip z a linear function of clip w
        /// (<c>z = A w + B</c>), so the z column of the matrix is A times its w column plus (0, 0, 0, B); the map holds
        /// <c>z / w / 2 + 1 / 2</c>. When the tile carries its near and far (<see cref="ShadowTile.Near"/>), A and B
        /// are those of a projection from near to far, exact for a light far from the origin; otherwise they are worked
        /// out from the matrix. False when the matrix has no perspective (its w does not depend on the position) or the
        /// numbers are not finite.
        /// </summary>
        private static bool Perspective(in ShadowTile tile, out float c, out float d, out float texelAtOne)
        {
            var m = tile.WorldToClip;
            c = d = texelAtOne = 0;
            // the axis along which w is strongest gives A with the least rounding
            double wx = m.M14, wy = m.M24, wz = m.M34;
            double ax = Math.Abs(wx), ay = Math.Abs(wy), az = Math.Abs(wz);
            if (!(Math.Max(ax, Math.Max(ay, az)) > 1e-12)) return false;
            double a, b;
            if (float.IsNaN(tile.Near))
            {
                a = ax >= ay && ax >= az ? m.M13 / wx : ay >= az ? m.M23 / wy : m.M33 / wz;
                b = m.M43 - a * m.M44;
            }
            else
            {
                double n = tile.Near, f = tile.Far;
                a = (f + n) / (f - n);
                b = -2 * f * n / (f - n);
            }
            double scale = Math.Sqrt((double)m.M11 * m.M11 + (double)m.M21 * m.M21 + (double)m.M31 * m.M31);   // clip x per unit across, at w = 1
            double texel = 2 / (scale * tile.AtlasRect.Width);
            if (!double.IsFinite(a) || !double.IsFinite(b) || !(texel > 0) || !double.IsFinite(texel)) return false;
            (c, d, texelAtOne) = ((float)(0.5 * a + 0.5), (float)(0.5 * b), (float)texel);
            return true;
        }
    }
}
