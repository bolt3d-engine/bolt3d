using System.Numerics;
using Bolt.Graphics.Gpu;

namespace Bolt;

/// <summary>
/// The one shader the mesh layer draws with: Blitz3D's lighting (gxruntime/gxscene.cpp, gxlight.cpp, which hand the
/// work to Direct3D 7's fixed-function lighting) on the GPU. Two programs are compiled from one source: lighting per
/// vertex (the default) and per pixel; both run the same formula text, <see cref="LightingFormula"/>. One instance per
/// graphics device, made on first use. Uniforms are sent only when their value changed since the program last had them.
/// </summary>
internal sealed class ClassicShader
{
    /// <summary>The most lights a draw can use.</summary>
    public const int MaxLights = 32;

    private static ClassicShader? s_instance;
    private static IGpuDevice? s_device;

    private readonly Program _perVertex, _perPixel;

    private ClassicShader()
    {
        _perVertex = new Program(Shader.Create(VertexSource(perPixel: false), FragmentSource(perPixel: false)));
        try
        {
            _perPixel = new Program(Shader.Create(VertexSource(perPixel: true), FragmentSource(perPixel: true)));
        }
        catch
        {
            _perVertex.Shader.Dispose();
            throw;
        }
    }

    /// <summary>The instance for the current graphics device; one made for an earlier device is dropped (its GPU objects went with that device).</summary>
    public static ClassicShader ForCurrentDevice()
    {
        var device = GraphicsDevice.Require();
        if (s_instance != null && ReferenceEquals(s_device, device)) return s_instance;
        if (s_instance != null)
        {
            s_instance._perVertex.Shader.Abandon();
            s_instance._perPixel.Shader.Abandon();
            s_instance = null;
        }
        s_instance = new ClassicShader();
        s_device = device;
        return s_instance;
    }

    /// <summary>
    /// Sends everything a draw needs and returns the program to draw with. Normals go through the inverse transpose of
    /// <paramref name="world"/>; a singular world matrix (a zero scale on some axis) has no inverse, and the world matrix
    /// itself is used instead.
    /// </summary>
    public Shader Prepare(Material material, in Matrix4x4 world, Camera camera, in Matrix4x4 projection, SceneSettings scene)
    {
        var program = scene.Lighting == LightingMode.PerPixel ? _perPixel : _perVertex;
        var effects = material.Effects;
        bool fullBright = (effects & MaterialEffects.FullBright) != 0;

        program.Set("uWorld", ref program.World, world);
        program.Set("uNormalMatrix", ref program.NormalMatrix,
            Matrix4x4.Invert(world, out var inverse) ? Matrix4x4.Transpose(inverse) : world);
        program.Set("uViewProj", ref program.ViewProj, camera.View * projection);
        program.Set("uCameraPos", ref program.CameraPos,
            Matrix4x4.Invert(camera.View, out var cameraWorld) ? cameraWorld.Translation : Vector3.Zero);

        var c = material.Color;
        program.Set("uMaterialColor", ref program.MaterialColor, new Vector4(c.R / 255f, c.G / 255f, c.B / 255f, material.Alpha));
        program.Set("uUseVertexColor", ref program.UseVertexColor, (effects & MaterialEffects.VertexColor) != 0 ? 1f : 0f);
        program.Set("uUseVertexAlpha", ref program.UseVertexAlpha, (effects & MaterialEffects.VertexAlpha) != 0 ? 1f : 0f);
        program.Set("uFlat", ref program.Flat, (effects & MaterialEffects.FlatShaded) != 0 ? 1f : 0f);
        program.Set("uShininess", ref program.Shininess, material.Shininess);
        var a = scene.Ambient;
        program.Set("uAmbient", ref program.Ambient, fullBright ? Vector3.One : new Vector3(a.R / 255f, a.G / 255f, a.B / 255f));

        int count = fullBright ? 0 : Math.Min(Math.Min(scene.MaxLights, MaxLights), scene.Lights.Count);
        count = Math.Max(0, count);
        program.SetLights(scene.Lights, count);
        return program.Shader;
    }

    /// <summary>
    /// The lighting, shared by both programs. Direct3D 7 semantics as Blitz3D sets them up: diffuse and ambient material
    /// colour are the material (or vertex) colour, light ambient is 0, the specular colour is white and its power
    /// <c>shininess * 128</c>, attenuation is <c>1 / (d / range)</c> (gxlight.cpp sets only the linear term) and the cut-off
    /// range is at its maximum, a spot light's cones are full angles with falloff 1, the viewer is local.
    /// Looked up on real Blitz3D 1.98 (task E3): <c>range / distance</c> is not clamped near the light (a light at half
    /// its range gives twice its colour); a point or spot light exactly at the point gives no light; the clamp to 0..1
    /// comes after the material colour is applied (material 0.5 under two full lights is 1, not 0.5).
    /// </summary>
    internal const string LightingFormula = """
        uniform vec3 uAmbient;          // scene ambient, white when full bright
        uniform float uShininess;
        uniform vec3 uCameraPos;        // world space, for the local viewer
        uniform int uLightCount;
        uniform vec4 uLightPos[32];     // xyz world position, w kind: 1 directional, 2 point, 3 spot
        uniform vec4 uLightDir[32];     // xyz unit direction the light shines in, w range
        uniform vec4 uLightColor[32];   // rgb
        uniform vec2 uLightCone[32];    // cosine of half the inner and half the outer cone angle

        // Lit colour of a point P (world space) with unit normal N (or zero) and material colour base: clamped
        // base * (ambient + sum of lightColour * max(0, N.L) * attenuation * spot). The white specular term
        // min(shininess, 1) * max(0, N.H)^(shininess * 128) * attenuation * spot, summed and clamped, goes to spec.
        vec3 classicLight(vec3 P, vec3 N, vec3 base, out vec3 spec) {
            vec3 diffuse = vec3(0.0);
            float specular = 0.0;
            vec3 V = normalize(uCameraPos - P);
            for (int i = 0; i < uLightCount; i++) {
                float kind = uLightPos[i].w;
                vec3 L;
                float factor = 1.0;
                if (kind < 1.5) {
                    L = -uLightDir[i].xyz;
                } else {
                    vec3 toLight = uLightPos[i].xyz - P;
                    float d = length(toLight);
                    if (d <= 0.0) continue;                 // a light exactly at the point gives nothing
                    L = toLight / d;
                    factor = uLightDir[i].w / d;            // range / distance, not clamped
                    if (kind > 2.5) {
                        float rho = dot(-L, uLightDir[i].xyz);
                        vec2 cone = uLightCone[i];
                        factor *= rho > cone.x ? 1.0 : (rho <= cone.y ? 0.0 : (rho - cone.y) / (cone.x - cone.y));
                    }
                }
                float nl = dot(N, L);
                if (nl <= 0.0) continue;                    // facing away: no diffuse and no specular
                diffuse += uLightColor[i].rgb * (nl * factor);
                if (uShininess > 0.0) {
                    vec3 H = normalize(L + V);
                    specular += min(uShininess, 1.0) * pow(max(dot(N, H), 0.0), uShininess * 128.0) * factor;
                }
            }
            spec = vec3(clamp(specular, 0.0, 1.0));
            return clamp(base * (uAmbient + diffuse), 0.0, 1.0);
        }
        """;

    private static string VertexSource(bool perPixel) => $$"""
        #version 330 core
        #define PER_PIXEL {{(perPixel ? 1 : 0)}}
        layout(location = 0) in vec3 aPosition;
        layout(location = 1) in vec3 aNormal;
        layout(location = 2) in vec4 aColor;
        uniform mat4 uWorld;
        uniform mat4 uNormalMatrix;     // inverse transpose of uWorld
        uniform mat4 uViewProj;
        uniform vec4 uMaterialColor;    // rgb, alpha
        uniform float uUseVertexColor;
        uniform float uUseVertexAlpha;
        // Each value is passed twice: interpolated, and flat (OpenGL takes a flat value from a triangle's last vertex;
        // flat shading draws triangles rotated so that is the first one, as in Direct3D).
        #if PER_PIXEL
        out vec3 vPosition; flat out vec3 vPositionFlat;
        out vec3 vNormal; flat out vec3 vNormalFlat;
        out vec3 vBase; flat out vec3 vBaseFlat;
        #else
        {{LightingFormula}}
        out vec3 vLit; flat out vec3 vLitFlat;
        out vec3 vSpecular; flat out vec3 vSpecularFlat;
        #endif
        out float vAlpha; flat out float vAlphaFlat;

        void main() {
            vec4 world = uWorld * vec4(aPosition, 1.0);
            vec3 n = mat3(uNormalMatrix) * aNormal;
            n = dot(n, n) > 0.0 ? normalize(n) : vec3(0.0);
            vec3 base = mix(uMaterialColor.rgb, aColor.rgb, uUseVertexColor);
            vAlpha = vAlphaFlat = uMaterialColor.a * mix(1.0, aColor.a, uUseVertexAlpha);
        #if PER_PIXEL
            vPosition = vPositionFlat = world.xyz;
            vNormal = vNormalFlat = n;
            vBase = vBaseFlat = base;
        #else
            vec3 spec;
            vLit = vLitFlat = classicLight(world.xyz, n, base, spec);
            vSpecular = vSpecularFlat = spec;
        #endif
            gl_Position = uViewProj * world;
        }
        """;

    private static string FragmentSource(bool perPixel) => $$"""
        #version 330 core
        #define PER_PIXEL {{(perPixel ? 1 : 0)}}
        uniform float uFlat;
        #if PER_PIXEL
        {{LightingFormula}}
        in vec3 vPosition; flat in vec3 vPositionFlat;
        in vec3 vNormal; flat in vec3 vNormalFlat;
        in vec3 vBase; flat in vec3 vBaseFlat;
        #else
        in vec3 vLit; flat in vec3 vLitFlat;
        in vec3 vSpecular; flat in vec3 vSpecularFlat;
        #endif
        in float vAlpha; flat in float vAlphaFlat;
        out vec4 fragColor;

        void main() {
            bool flatShaded = uFlat > 0.5;
        #if PER_PIXEL
            vec3 n = flatShaded ? vNormalFlat : vNormal;
            n = dot(n, n) > 0.0 ? normalize(n) : vec3(0.0);
            vec3 spec;
            vec3 lit = classicLight(flatShaded ? vPositionFlat : vPosition, n, flatShaded ? vBaseFlat : vBase, spec);
        #else
            vec3 lit = flatShaded ? vLitFlat : vLit;
            vec3 spec = flatShaded ? vSpecularFlat : vSpecular;
        #endif
            float alpha = flatShaded ? vAlphaFlat : vAlpha;
            // Texture layers combine with lit here; specular is added after texturing.
            fragColor = vec4(clamp(lit + spec, 0.0, 1.0), alpha);
        }
        """;

    /// <summary>One compiled program and the uniform values it was last given (null: not sent yet).</summary>
    private sealed class Program(Shader shader)
    {
        public readonly Shader Shader = shader;
        public Matrix4x4? World, NormalMatrix, ViewProj;
        public Vector3? CameraPos, Ambient;
        public Vector4? MaterialColor;
        public float? UseVertexColor, UseVertexAlpha, Flat, Shininess;
        private int? _lightCount;
        private readonly Vector4[] _pos = new Vector4[MaxLights], _dir = new Vector4[MaxLights], _color = new Vector4[MaxLights];
        private readonly Vector2[] _cone = new Vector2[MaxLights];

        public void Set(string name, ref Matrix4x4? cache, Matrix4x4 value)
        {
            if (cache == value) return;
            Shader.Set(name, value);
            cache = value;
        }

        public void Set(string name, ref Vector3? cache, Vector3 value)
        {
            if (cache == value) return;
            Shader.Set(name, value);
            cache = value;
        }

        public void Set(string name, ref Vector4? cache, Vector4 value)
        {
            if (cache == value) return;
            Shader.Set(name, value);
            cache = value;
        }

        public void Set(string name, ref float? cache, float value)
        {
            if (cache == value) return;
            Shader.Set(name, value);
            cache = value;
        }

        /// <summary>Sends the first <paramref name="count"/> lights; arrays only when some element changed.</summary>
        public void SetLights(List<Light> lights, int count)
        {
            if (_lightCount != count)
            {
                Shader.Set("uLightCount", count);
                _lightCount = count;
            }
            if (count == 0) return;

            Span<Vector4> pos = stackalloc Vector4[count], dir = stackalloc Vector4[count], color = stackalloc Vector4[count];
            Span<Vector2> cone = stackalloc Vector2[count];
            for (int i = 0; i < count; i++)
            {
                var light = lights[i];
                pos[i] = new Vector4(light.Position, (float)light.Kind);
                var d = light.Direction;
                d = d.LengthSquared() > 0 ? Vector3.Normalize(d) : Vector3.UnitZ;
                dir[i] = new Vector4(d, light.Range);
                color[i] = new Vector4(light.Color.R / 255f, light.Color.G / 255f, light.Color.B / 255f, 1);
                // As LightConeAngles: inner within 0..180, outer within inner..180; the shader works with half of each.
                float inner = Math.Clamp(light.InnerConeDegrees, 0, 180);
                float outer = Math.Clamp(light.OuterConeDegrees, inner, 180);
                cone[i] = new Vector2(MathF.Cos(inner * (MathF.PI / 360)), MathF.Cos(outer * (MathF.PI / 360)));
            }
            SendIfChanged("uLightPos", pos, _pos);
            SendIfChanged("uLightDir", dir, _dir);
            SendIfChanged("uLightColor", color, _color);
            SendIfChanged("uLightCone", cone, _cone);
        }

        // The caches start as zeros, as a freshly linked program's uniforms do.
        private void SendIfChanged(string name, ReadOnlySpan<Vector4> values, Vector4[] cache)
        {
            if (values.SequenceEqual(cache.AsSpan(0, values.Length))) return;
            Shader.Set(name, values);
            values.CopyTo(cache);
        }

        private void SendIfChanged(string name, ReadOnlySpan<Vector2> values, Vector2[] cache)
        {
            if (values.SequenceEqual(cache.AsSpan(0, values.Length))) return;
            Shader.Set(name, values);
            values.CopyTo(cache);
        }
    }
}
