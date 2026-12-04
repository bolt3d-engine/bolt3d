using System.Numerics;

namespace Bolt;

// The surfaces piece (Milestone 5, track S): texture roles (task S1); coordinate sources (S2), distortion and fresnel
// (S3) and sway (S4) add to it. One piece, ShaderFeatures.Surfaces, which brings lighting per pixel with it (a material
// that only sways is lit per pixel too).
//
// How it is organised, for the tasks that extend it:
// - Turning on: SurfacesOn, one condition per task (S1: a role layer in use; S2: a layer placed by screen or world;
//   S3: a layer in use with fresnel, cube layers included; distortion layers are role layers; S4: a sway amount).
// - Per-layer data: the fragment uniforms surfacesLayer[8] and surfacesFresnel[8], one vec4 each per layer place k
//   (the packed place of DrawContext.LayerPlace, the k of the layer hooks). surfacesLayer: x the role, y the
//   coordinate source (S2), z the distortion strength (S3); w is free. surfacesFresnel: x facing, y power
//   (-1: off); z and w free. SendSurfaces fills them from SurfacesLayerData and SurfacesFresnelData, the one place
//   each that reads a layer's settings for them.
// - Per-draw data: the other surfaces* uniforms, sent by SendSurfaces.
// - GLSL: SurfacesDeclarations holds the uniforms and functions; each hook's text below uses them. A role layer's
//   coordinate is surfacesCoord(k): its own (set, scale, offset, rotation, row order) through every piece's LayerCoord,
//   so a coordinate source or a distortion that changes the coordinate of layer k changes where its map is read too.
//   The LayerCoord text must therefore not call surfacesCoord (it would call itself); it reads layerCoord directly.
// - Distortion (S3): FragmentStart adds up the distortion layers' shifts once per pixel into surfacesShift, reading
//   each at its own coordinate (surfacesSourceCoord with no shift); LayerCoord then moves the screen position of every
//   screen-placed layer that is not itself a distortion layer by it.
// - Sway (S4): the piece's only vertex text. VertexPosition adds the move to the translation of worldMatrix (the
//   instance's with instancing, as the Instanced piece runs first): world = M * p + d exactly, whatever M's rotation
//   or scale, and normalMatrix is unchanged (it has no translation). A piece after this one sees the moved translation.
// - SurfacesPiece is the last field of the file: the GLSL texts are static fields, set in the order they are written.
internal sealed partial class ClassicShader
{
    /// <summary>The key <see cref="SceneSettings.Warning"/> is raised with when a specular map is drawn on a surface
    /// with shininess 0 (it then has nothing to scale).</summary>
    public const string SpecularMapWithoutShininessKey = "SpecularMapWithoutShininess";

    internal const string SpecularMapWithoutShininessText =
        "A specular map has no effect on a surface with shininess 0: give the surface some shininess";

    /// <summary>Whether a draw needs the surfaces piece: a 2D layer in use has a role other than colour (S1; a
    /// distortion layer, S3) or takes its coordinate from the screen or the world (S2), a layer in use, a cube layer
    /// too, has fresnel (S3), or the material sways (S4: an amount other than 0).</summary>
    private static bool SurfacesOn(DrawContext context)
    {
        if (context.Material.Sway.X != 0) return true;
        foreach (var layer in context.Material.Layers)
            if (layer is { Blend: not LayerBlend.None }
                && (layer.Fresnel != null
                    || (layer.Cube == null && (layer.Role != TextureRole.Color || DrawnSource(layer) != TextureCoordSource.Uv0))))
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
    /// coordinate (0 none, 2 screen, 3 world from above), z its distortion strength (a distortion layer; 0 for any
    /// other); w unused yet.</summary>
    private static Vector4 SurfacesLayerData(TextureLayer layer)
    {
        var role = DrawnRole(layer);
        return new((float)role, (float)DrawnSource(layer), role == TextureRole.Distortion ? layer.Distortion : 0, 0);
    }

    /// <summary>What <c>surfacesFresnel[k]</c> holds: x the facing strength, y the power, or (0, -1) for no fresnel.</summary>
    private static Vector4 SurfacesFresnelData(TextureLayer? layer) =>
        layer?.Fresnel is var (facing, power) ? new(facing, power, 0, 0) : NoFresnel;

    private static readonly Vector4 NoFresnel = new(0, -1, 0, 0);

    /// <summary>Sends the per-place layer data and fresnel settings, the place of the normal map that counts (the
    /// first in use; -1 for none), the size of the whole target drawn into (for screen coordinates) and the sway (its
    /// amount and <see cref="SwayAngle"/>), and raises the scene's warning when a specular map is drawn without
    /// shininess. Allocates nothing.</summary>
    private static void SendSurfaces(ShaderUniforms uniforms, DrawContext context)
    {
        var material = context.Material;
        Span<Vector4> places = stackalloc Vector4[Material.MaxLayers];
        Span<Vector4> fresnel = stackalloc Vector4[Material.MaxLayers];
        places.Clear();
        fresnel.Fill(NoFresnel);
        int normalMap = -1;
        bool specularMap = false;
        for (int i = 0; i < Material.MaxLayers; i++)
        {
            if (material.Layers[i] is not { } layer || context.LayerPlace(i) is not (>= 0 and var place)) continue;
            places[place] = SurfacesLayerData(layer);
            fresnel[place] = SurfacesFresnelData(layer);
            var role = DrawnRole(layer);
            if (role == TextureRole.NormalMap && normalMap < 0) normalMap = place;
            if (role == TextureRole.SpecularMap) specularMap = true;
        }
        uniforms.Set("surfacesLayer", (ReadOnlySpan<Vector4>)places);
        uniforms.Set("surfacesFresnel", (ReadOnlySpan<Vector4>)fresnel);
        uniforms.Set("surfacesNormalMap", normalMap);
        uniforms.Set("surfacesTargetSize", new Vector2(context.TargetWidth, context.TargetHeight));
        uniforms.Set("surfacesSway", new Vector2(material.Sway.X, SwayAngle(context.Scene.Time, material.Sway.Y)));
        if (specularMap && !(material.Shininess > 0)) context.Warn(SpecularMapWithoutShininessKey, SpecularMapWithoutShininessText);
    }

    /// <summary>The time part of the sway's angle, <c>time * speed</c>, worked out in double precision and wrapped to
    /// -pi..pi, so a clock that has run for days still sways smoothly in the shader's single precision; 0 for a time
    /// that is not a finite number (the surface is then drawn unmoved rather than lost).</summary>
    internal static float SwayAngle(float time, float speed)
    {
        double angle = Math.IEEERemainder((double)time * speed, 2 * Math.PI);
        return double.IsFinite(angle) ? (float)angle : 0;
    }

    private const string SurfacesVertexDeclarations = """
        uniform vec2 surfacesSway;  // x the amount (0: none), y time * speed wrapped to -pi..pi
        """;

    // Sway: the vertex's height above the origin of the world matrix, in world units along world Y (0 below it), and
    // the phase from that origin's world X and Z, so neighbouring plants differ. The move, amount * h * (sin a, 0,
    // sin a * cos a), is in world space: added to the matrix's translation, so world = M * position + move exactly for
    // any M. Both parts are 0 at a = 0: at time 0 a mesh at the world's origin is as modelled.
    private const string SurfacesVertexPosition = """
        if (surfacesSway.x != 0.0) {
            vec3 origin = worldMatrix[3].xyz;
            float h = max((worldMatrix * vec4(position, 1.0)).y - origin.y, 0.0);
            float a = surfacesSway.y + origin.x * 0.7 + origin.z * 1.3;
            float s = sin(a);
            worldMatrix[3].xyz += surfacesSway.x * h * vec3(s, 0.0, s * cos(a));
        }
        """;

    private static readonly string SurfacesDeclarations = $$"""
        uniform vec4 surfacesLayer[8];  // per layer place k: x the role ({{(int)TextureRole.NormalMap}} normal map, {{(int)TextureRole.SpecularMap}} specular map, {{(int)TextureRole.Distortion}} distortion, 0 colour),
                                        // y the source replacing its coordinate ({{(int)TextureCoordSource.Screen}} screen, {{(int)TextureCoordSource.WorldTop}} world from above, 0 none),
                                        // z the distortion strength (distortion layers; 0 for others)
        uniform vec4 surfacesFresnel[8];  // per layer place k: x facing, y power (-1: no fresnel)
        uniform int surfacesNormalMap;  // the place of the normal map that counts, -1 for none
        uniform vec2 surfacesTargetSize;  // the whole target drawn into, in pixels (not the viewport)
        vec2 surfacesShift = vec2(0.0);   // the distortion layers' shift of screen positions, summed by FragmentStart

        vec2 hookLayerCoord(int k, vec2 uv);

        // Layer k's final coordinate: its own, then every piece's LayerCoord.
        vec2 surfacesCoord(int k) { return hookLayerCoord(k, layerCoord(uLayerInfo[k], uLayerMatrix[k], uLayerOffset[k])); }

        int surfacesRole(int k) { return int(surfacesLayer[k].x + 0.5); }

        // The pixel's place on the whole target, (0, 0) top-left: gl_FragCoord.y counts from the bottom row of what is
        // seen, in the window and in a render target alike (the engine draws both the same way up).
        vec2 surfacesScreen() {
            vec2 size = max(surfacesTargetSize, vec2(1.0));
            return vec2(gl_FragCoord.x / size.x, 1.0 - gl_FragCoord.y / size.y);
        }

        // Layer k's coordinate from the source that replaces it, or uv (its own) when none does: the screen position
        // moved by shift (in target sizes), or the world seen from above as (X, -Z), then the layer's scale, rotation,
        // offset and row order. -Z so that, seen from above with +Z away from the viewer, the texture reads upright,
        // its top row towards +Z, as Blitz terrain's own (x, size - z) coordinates do.
        vec2 surfacesSourceCoord(int k, vec2 uv, vec2 shift) {
            int source = int(surfacesLayer[k].y + 0.5);
            if (source == {{(int)TextureCoordSource.Screen}}) return layerTransform(surfacesScreen() + shift, uLayerMatrix[k], uLayerOffset[k]);
            if (source == {{(int)TextureCoordSource.WorldTop}}) return layerTransform(vec2(vWorldPosition.x, -vWorldPosition.z), uLayerMatrix[k], uLayerOffset[k]);
            return uv;
        }

        // The fresnel factor of a layer: facing + (1 - facing) * pow(1 - abs(dot(N, V)), power), N the normal the
        // pixel is lit with (surfaceNormal, after any normal map), V the unit direction to the camera. abs: the back
        // of a two-sided surface (N away from the camera) follows the viewing angle as its front does. N zero gives a
        // cosine of 0 (factor 1); power 0 gives 1 (pow(0, 0) is undefined in GLSL).
        float surfacesFresnelFactor(float facing, float power) {
            if (power <= 0.0) return 1.0;
            vec3 v = uCameraPos - vWorldPosition;
            float c = dot(v, v) > 0.0 ? min(abs(dot(surfaceNormal, normalize(v))), 1.0) : 0.0;
            float g = clamp(1.0 - c, 0.0, 1.0);
            return facing + (1.0 - facing) * (g > 0.0 ? pow(g, power) : 0.0);
        }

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

    // A screen or world layer's coordinate (surfacesSourceCoord). Screen: layerTransform turns V over for a texture
    // stored bottom-up, as for any layer, so a texture of the target's size shows each texel at the pixel a
    // full-target 2D draw of it would. A screen-placed layer is moved by the distortion layers' shift, unless it is a
    // distortion layer itself (it is read undistorted, as in FragmentStart).
    private static readonly string SurfacesLayerCoord = $$"""
        uv = surfacesSourceCoord(k, uv, surfacesRole(k) == {{(int)TextureRole.Distortion}} ? vec2(0.0) : surfacesShift);
        """;

    // The distortion layers' shift, once per pixel: each one's texel at its own coordinate (red and green decoded as a
    // normal map's, 128 is 0) times its strength. The loop's conditions are uniform, so the lookups' derivatives hold.
    private static readonly string SurfacesFragmentStart = $$"""
        for (int k = 0; k < 8; k++) {
            if (k >= uLayerCount) break;
            if (surfacesRole(k) == {{(int)TextureRole.Distortion}}) {
                vec2 uv = surfacesSourceCoord(k, layerCoord(uLayerInfo[k], uLayerMatrix[k], uLayerOffset[k]), vec2(0.0));
                surfacesShift += surfacesDecode(layerTexel(k, uv).rgb).xy * surfacesLayer[k].z;
            }
        }
        """;

    // A role layer adds no colour; a colour layer with fresnel is scaled by its factor (strength multiplied, never
    // assigned: another piece may have scaled it). Cube layers are colour layers here.
    private const string SurfacesLayerStrength = """
        if (surfacesRole(k) != 0) strength *= 0.0;
        else if (surfacesFresnel[k].y >= 0.0) strength *= surfacesFresnelFactor(surfacesFresnel[k].x, surfacesFresnel[k].y);
        """;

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
    internal static readonly ShaderPiece SurfacesPiece = new(ShaderFeatures.Surfaces, SurfacesOn,
        VertexDeclarations: SurfacesVertexDeclarations,
        VertexPosition: SurfacesVertexPosition,
        FragmentDeclarations: SurfacesDeclarations,
        FragmentStart: SurfacesFragmentStart,
        LayerCoord: SurfacesLayerCoord,
        LayerStrength: SurfacesLayerStrength,
        SurfaceNormal: SurfacesNormal,
        SpecularScale: SurfacesSpecularScale,
        Send: SendSurfaces);
}
