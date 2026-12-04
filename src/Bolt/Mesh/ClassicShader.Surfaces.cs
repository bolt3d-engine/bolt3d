using System.Numerics;

namespace Bolt;

// The surfaces piece (Milestone 5, track S): texture roles (task S1); coordinate sources (S2), distortion and fresnel
// (S3) and sway (S4) add to it. One piece, ShaderFeatures.Surfaces, which brings lighting per pixel with it.
//
// How it is organised, for the tasks that extend it:
// - Turning on: SurfacesOn, one condition per task (S1: a role layer in use; S2: a layer placed by screen or world).
// - Per-layer data: the fragment uniform surfacesLayer[8], one vec4 per layer place k (the packed place of
//   DrawContext.LayerPlace, the k of the layer hooks): x is the role, y the coordinate source (S2); z and w are free
//   for S3-S4. SendSurfaces
//   fills it from SurfacesLayerData, the one place that reads a layer's settings for it.
// - Per-draw data: the other surfaces* uniforms, sent by SendSurfaces.
// - GLSL: SurfacesDeclarations holds the uniforms and functions; each hook's text below uses them. A role layer's
//   coordinate is surfacesCoord(k): its own (set, scale, offset, rotation, row order) through every piece's LayerCoord,
//   so a coordinate source or a distortion that changes the coordinate of layer k changes where its map is read too.
//   The LayerCoord text must therefore not call surfacesCoord (it would call itself); it reads layerCoord directly.
// - SurfacesPiece is the last field of the file: the GLSL texts are static fields, set in the order they are written.
internal sealed partial class ClassicShader
{
    /// <summary>The key <see cref="SceneSettings.Warning"/> is raised with when a specular map is drawn on a surface
    /// with shininess 0 (it then has nothing to scale).</summary>
    public const string SpecularMapWithoutShininessKey = "SpecularMapWithoutShininess";

    internal const string SpecularMapWithoutShininessText =
        "A specular map has no effect on a surface with shininess 0: give the surface some shininess";

    /// <summary>Whether a draw needs the surfaces piece: a 2D layer in use has a role other than colour (S1) or takes
    /// its coordinate from the screen or the world (S2).</summary>
    private static bool SurfacesOn(DrawContext context)
    {
        foreach (var layer in context.Material.Layers)
            if (layer is { Blend: not LayerBlend.None, Cube: null }
                && (layer.Role != TextureRole.Color || DrawnSource(layer) != TextureCoordSource.Uv0))
                return true;
        return false;
    }

    /// <summary>A layer's role as drawn: a cube layer is always a colour layer.</summary>
    private static TextureRole DrawnRole(TextureLayer layer) => layer.Cube == null ? layer.Role : TextureRole.Color;

    /// <summary>The coordinate source the piece replaces a layer's coordinate with: <see cref="TextureCoordSource.Screen"/>
    /// or <see cref="TextureCoordSource.WorldTop"/> for a 2D layer that is not sphere-mapped, otherwise
    /// <see cref="TextureCoordSource.Uv0"/> (the layer keeps its own coordinate, a vertex set or the sphere map's).</summary>
    private static TextureCoordSource DrawnSource(TextureLayer layer) =>
        layer is { Cube: null, SphereMap: false, CoordSource: TextureCoordSource.Screen or TextureCoordSource.WorldTop }
            ? layer.CoordSource : TextureCoordSource.Uv0;

    /// <summary>What <c>surfacesLayer[k]</c> holds for a layer in use: x its role, y the source that replaces its
    /// coordinate (0 none, 2 screen, 3 world from above); z and w unused yet.</summary>
    private static Vector4 SurfacesLayerData(TextureLayer layer) => new((float)DrawnRole(layer), (float)DrawnSource(layer), 0, 0);

    /// <summary>Sends the per-place layer data, the place of the normal map that counts (the first in use; -1 for
    /// none) and the size of the whole target drawn into (for screen coordinates), and raises the scene's warning when
    /// a specular map is drawn without shininess. Allocates nothing.</summary>
    private static void SendSurfaces(ShaderUniforms uniforms, DrawContext context)
    {
        var material = context.Material;
        Span<Vector4> places = stackalloc Vector4[Material.MaxLayers];
        places.Clear();
        int normalMap = -1;
        bool specularMap = false;
        for (int i = 0; i < Material.MaxLayers; i++)
        {
            if (material.Layers[i] is not { } layer || context.LayerPlace(i) is not (>= 0 and var place)) continue;
            places[place] = SurfacesLayerData(layer);
            var role = DrawnRole(layer);
            if (role == TextureRole.NormalMap && normalMap < 0) normalMap = place;
            if (role == TextureRole.SpecularMap) specularMap = true;
        }
        uniforms.Set("surfacesLayer", (ReadOnlySpan<Vector4>)places);
        uniforms.Set("surfacesNormalMap", normalMap);
        uniforms.Set("surfacesTargetSize", new Vector2(context.TargetWidth, context.TargetHeight));
        if (specularMap && !(material.Shininess > 0)) context.Warn(SpecularMapWithoutShininessKey, SpecularMapWithoutShininessText);
    }

    private static readonly string SurfacesDeclarations = $$"""
        uniform vec4 surfacesLayer[8];  // per layer place k: x the role ({{(int)TextureRole.NormalMap}} normal map, {{(int)TextureRole.SpecularMap}} specular map, {{(int)TextureRole.Distortion}} distortion, 0 colour),
                                        // y the source replacing its coordinate ({{(int)TextureCoordSource.Screen}} screen, {{(int)TextureCoordSource.WorldTop}} world from above, 0 none)
        uniform int surfacesNormalMap;  // the place of the normal map that counts, -1 for none
        uniform vec2 surfacesTargetSize;  // the whole target drawn into, in pixels (not the viewport)

        vec2 hookLayerCoord(int k, vec2 uv);

        // Layer k's final coordinate: its own, then every piece's LayerCoord.
        vec2 surfacesCoord(int k) { return hookLayerCoord(k, layerCoord(uLayerInfo[k], uLayerMatrix[k], uLayerOffset[k])); }

        int surfacesRole(int k) { return int(surfacesLayer[k].x + 0.5); }

        // A texel's channels (0..1, as read) as a signed vector, the one decoding of normal and distortion maps: 128 of
        // 255 is exactly 0, 255 is 1, 1 is -1 (and 0 too, clamped): (c * 255 - 128) / 127 per channel.
        vec3 surfacesDecode(vec3 c) { return clamp((c * 255.0 - 128.0) / 127.0, -1.0, 1.0); }

        // N bent by a normal-map texel (decoded by surfacesDecode): the texel in the frame of the surface at the pixel, +X the way U
        // grows, +Y up as the picture is seen, +Z along N. uv is the layer's final coordinate; bottomUp is true when the
        // texture's rows are stored bottom-up (layerCoord turned V over, so up in the picture is +V of uv, not -V).
        // The frame is the cotangent frame: the gradients of U and V along the surface, from the screen derivatives of
        // the world position and of uv (taken first, before any branch). Where it does not exist, N is kept.
        vec3 surfacesBend(vec3 N, vec3 texel, vec2 uv, bool bottomUp) {
            vec3 dpx = dFdx(vWorldPosition), dpy = dFdy(vWorldPosition);
            vec2 duvx = dFdx(uv), duvy = dFdy(uv);
            if (dot(N, N) == 0.0) return N;
            vec3 rx = cross(dpy, N), ry = cross(N, dpx);
            float det = dot(dpx, rx);                   // dot(N, cross(dpx, dpy)): 0 when seen edge-on
            if (det == 0.0) return N;
            float s = det > 0.0 ? 1.0 : -1.0;
            vec3 gu = s * (rx * duvx.x + ry * duvy.x);  // the gradients of U and V along the surface, times |det|
            vec3 gv = s * (rx * duvx.y + ry * duvy.y);
            float lu = dot(gu, gu), lv = dot(gv, gv);
            if (!(lu > 0.0) || !(lv > 0.0)) return N;   // U or V does not change across the surface
            vec3 t = gu * inversesqrt(lu), b = gv * inversesqrt(lv);
            if (abs(dot(cross(t, b), N)) < 0.001) return N;   // U and V change together: no frame
            vec3 bent = t * texel.x + (bottomUp ? b : -b) * texel.y + N * texel.z;
            if (!(dot(bent, bent) > 0.0) || any(isnan(bent)) || any(isinf(bent))) return N;
            return normalize(bent);
        }
        """;

    // A screen or world layer's coordinate, before the layer's scale, rotation, offset and row order (layerTransform).
    // Screen: the pixel's place on the target, (0, 0) top-left. gl_FragCoord.y counts from the bottom row of what is
    // seen, in the window and in a render target alike (the engine draws both the same way up), so the picture's top
    // is 1 - y / height. layerTransform then turns V over for a texture stored bottom-up, as for any layer, so a
    // texture of the target's size shows each texel at the pixel a full-target 2D draw of it would.
    // World from above: (X, -Z), so seen from above with +Z up the picture (away from the viewer) the texture reads
    // upright, its top row towards +Z, as Blitz terrain's own (x, size - z) coordinates do.
    private static readonly string SurfacesLayerCoord = $$"""
        int source = int(surfacesLayer[k].y + 0.5);
        if (source == {{(int)TextureCoordSource.Screen}}) {
            vec2 size = max(surfacesTargetSize, vec2(1.0));
            uv = layerTransform(vec2(gl_FragCoord.x / size.x, 1.0 - gl_FragCoord.y / size.y), uLayerMatrix[k], uLayerOffset[k]);
        } else if (source == {{(int)TextureCoordSource.WorldTop}}) {
            uv = layerTransform(vec2(vWorldPosition.x, -vWorldPosition.z), uLayerMatrix[k], uLayerOffset[k]);
        }
        """;

    // A role layer adds no colour (strength multiplied, never assigned: another piece may have scaled it).
    private const string SurfacesLayerStrength = "if (surfacesRole(k) != 0) strength *= 0.0;";

    private const string SurfacesNormal = """
        if (surfacesNormalMap >= 0) {
            int k = surfacesNormalMap;
            vec2 uv = surfacesCoord(k);
            N = surfacesBend(N, surfacesDecode(layerTexel(k, uv).rgb), uv, uLayerOffset[k].z > 0.5);
        }
        """;

    private static readonly string SurfacesSpecularScale = $$"""
        for (int k = 0; k < 8; k++) {
            if (k >= uLayerCount) break;
            if (surfacesRole(k) == {{(int)TextureRole.SpecularMap}}) scale *= layerTexel(k, surfacesCoord(k)).r;
        }
        """;

    // Last in the file: the texts above are static fields, set in the order they are written.
    private static readonly ShaderPiece SurfacesPiece = new(ShaderFeatures.Surfaces, SurfacesOn,
        FragmentDeclarations: SurfacesDeclarations,
        LayerCoord: SurfacesLayerCoord,
        LayerStrength: SurfacesLayerStrength,
        SurfaceNormal: SurfacesNormal,
        SpecularScale: SurfacesSpecularScale,
        Send: SendSurfaces);
}
