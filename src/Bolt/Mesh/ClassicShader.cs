using System.Numerics;
using Bolt.Graphics.Gpu;

namespace Bolt;

/// <summary>
/// The one shader the mesh layer draws with: Blitz3D's lighting (gxruntime/gxscene.cpp, gxlight.cpp, which hand the
/// work to Direct3D 7's fixed-function lighting) on the GPU. Programs are compiled from one source with
/// <c>#define</c>s: lighting per vertex (the default) or per pixel, each plain, skinned or morphed; all run the same
/// formula text, <see cref="LightingFormula"/>. A program is kept per feature set (<see cref="ShaderFeatures"/>): the
/// engine's own combinations, plus the features of the <see cref="ShaderPiece"/>s that are on for a draw, whose text
/// is pasted at the hook points (see <see cref="BuiltInPieces"/>). The two plain programs are made with the instance,
/// every other on its first draw, so ordinary meshes pay nothing for animation or for a feature they do not use. One
/// instance per graphics device, made on first use.
/// A program made on first draw that fails to compile or link is not tried again on that device: a surface that
/// receives shadows is then drawn with the program of the same features without <see cref="ShaderFeatures.Shadows"/>
/// (lit, no shadows); a skinned or morphed mesh with the unanimated program of the same features (as it was made: the
/// bind pose, the first frame); anything else that needed it is not drawn, and <see cref="Diagnostics"/> is told once.
/// Each program has its own uniform cache: a uniform is sent only when its value changed since that program last had it.
/// </summary>
/// <remarks>
/// Bone matrices travel as uniforms, three vec4 per bone (the first three columns of the row-vector matrix; the fourth
/// is taken as 0, 0, 0, 1). 128 bones take 384 vectors and the rest of the vertex stage up to
/// <see cref="ReservedVertexVectors"/>: 544 in all. Desktop GPUs commonly report 1024 or more (the development machine:
/// 1024), but OpenGL 3.3 (1024 components) and ES 3.0 guarantee only 256, which leaves room for 32 bones. <see cref="BoneCapacity"/> is what the device has room for; a draw with more bones is
/// an <see cref="ArgumentException"/> naming that limit. Uniforms were chosen over a float texture: nothing new is
/// needed in the Draw layer, no texture unit is taken from the material's eight layers, and the device decides the
/// limit at run time rather than the shader failing to link.
/// </remarks>
internal sealed partial class ClassicShader
{
    /// <summary>The most lights a draw can use.</summary>
    public const int MaxLights = 32;

    /// <summary>
    /// Vertex uniform vectors the per-vertex program may use besides the bones: four matrices (16), the lights (4 * 32),
    /// the material, ambient, camera and morph values (7), rounded up for the driver's packing.
    /// </summary>
    // Counted in the per-vertex program: uWorld, uNormalMatrix, uView, uViewProj (4 mat4 = 16 vectors), uLightPos,
    // uLightDir, uLightColor, uLightCone (4 x 32 = 128; a vec2 array takes a whole slot per element), and uMaterialColor,
    // uUseVertexColor, uAmbient, uShininess, uCameraPos, uLightCount, uMorph (7, one slot each): 151, so 160 leaves 9 for
    // a driver that packs less tightly. A driver that counts more than that for the same source fails to link the
    // skinned program: from then on SkinningFailed is true and Mesh.MaxBonesOnThisDevice answers 0.
    public const int ReservedVertexVectors = 160;

    /// <summary>The key <see cref="SceneSettings.Warning"/> is raised with when a cube layer is left out of a draw.</summary>
    public const string CubeLayerLimitKey = "CubeLayerLimit";

    /// <summary>The start of the key <see cref="SceneSettings.Warning"/> is raised with when the program of a feature
    /// set failed to compile or link on this device; the feature set follows (for example <c>ShaderFailed:Cube</c>).</summary>
    public const string ShaderFailedKey = "ShaderFailed:";

    /// <summary>
    /// The place of a material's layer among its layers in use, which is the index the shader knows it by (the
    /// <c>k</c> of the layer hooks, the index into <c>uLayerInfo</c>): layers that are null or have blend None are
    /// skipped, as is a cube in the eighth place when the seven before it are cubes. -1 for a layer that is not drawn.
    /// </summary>
    internal static int LayerPlace(Material material, int layer)
    {
        var layers = material.Layers;
        if ((uint)layer >= (uint)layers.Length || layers[layer] is not { Blend: not LayerBlend.None } asked) return -1;
        int place = 0, cubes = 0;
        for (int k = 0; k < layer; k++)
        {
            if (layers[k] is not { Blend: not LayerBlend.None } before) continue;
            place++;
            if (before.Cube != null) cubes++;
        }
        return asked.Cube != null && place >= CubeTexture.MaxPerDraw && cubes >= CubeTexture.MaxPerDraw ? -1 : place;
    }

    private static readonly string CubeLayerLimitText =
        $"A surface can show at most {CubeTexture.MaxPerDraw} cube-map layers: the eighth is not drawn";

    /// <summary>
    /// The pieces the engine draws with: one line per feature, each naming the piece its own file declares. For each
    /// hook the texts are pasted in this order, and <see cref="ShaderPiece.Send"/> runs in it. One piece per feature bit.
    /// Built on first use, not with the class: by then every static field of every file of the class is set, so a
    /// piece may be an ordinary <c>static readonly</c> field of its own file.
    /// </summary>
    internal static ShaderPiece[] BuiltInPieces => s_builtInPieces ??=
    [
        // Instanced, from ClassicShader.Instancing.cs (task P4). First: it sets the world matrix the others read.
        InstancedPiece,

        // ClipPlane, from ClassicShader.Clip.cs (task F9).
        ClipPlanePiece,

        // Surfaces, from ClassicShader.Surfaces.cs (task S1).
        SurfacesPiece,

        // Shadows, from ClassicShader.Shadows.cs (task H3).
        ShadowsPiece,
    ];

    /// <summary>The pieces in effect, read at each draw: <see cref="BuiltInPieces"/>, except while a test has put
    /// its own table here (for feature bits no engine piece uses, since a device's programs are kept by feature set).</summary>
    internal static ShaderPiece[] Pieces
    {
        get => s_pieces ?? BuiltInPieces;
        set => s_pieces = value;
    }

    private static ShaderPiece[]? s_builtInPieces, s_pieces;

    private static ClassicShader? s_instance;
    private static IGpuDevice? s_device;

    private readonly Dictionary<ShaderFeatures, Program?> _programs = new();   // null: failed to compile or link, not tried again
    private readonly Dictionary<ShaderFeatures, (string Key, string Text)> _failures = new();   // the scene warning of each failed set
    private bool _skinningFailed;
    private Program? _prepared;                                 // by the latest Prepare, until its draw is made
    private readonly Texture _white;   // bound to the texture units no layer uses
    private CubeTexture? _whiteCube;   // bound to the cube units no layer uses; made with the first cube program
    private readonly int _boneCapacity;

    private ClassicShader()
    {
        _boneCapacity = BoneCapacity(Shader.MaxVertexUniformVectors);
        _white = Texture.Create(1, 1, [Color.White]);
        try
        {
            // Without these two nothing can be drawn: their failure is the caller's ShaderException.
            _programs[ShaderFeatures.None] = Make(ShaderFeatures.None);
            _programs[ShaderFeatures.PerPixel] = Make(ShaderFeatures.PerPixel);
        }
        catch
        {
            Release(abandon: false);
            throw;
        }
    }

    /// <summary>True once a skinned program failed to compile or link on the current graphics device: skinned meshes
    /// cannot be drawn skinned there.</summary>
    public static bool SkinningFailed =>
        s_instance is { _skinningFailed: true } && ReferenceEquals(s_device, GraphicsDevice.Current);

    /// <summary>Drops the hold of the program last prepared on the textures and cube textures of its draw (kept only
    /// as the storage the draw's texture list is handed over in). Called once the draw is made, so that a texture freed
    /// later is not kept reachable until that program happens to draw again.</summary>
    public void ForgetTextures()
    {
        _prepared?.ForgetTextures();
        _prepared = null;
    }

    /// <summary>
    /// The most bones a draw can pass with <paramref name="vertexUniformVectors"/> (<see cref="Shader.MaxVertexUniformVectors"/>):
    /// <see cref="Mesh.MaxBones"/>, or fewer when they do not hold three per bone besides <see cref="ReservedVertexVectors"/>.
    /// </summary>
    public static int BoneCapacity(int vertexUniformVectors) =>
        Math.Clamp((vertexUniformVectors - ReservedVertexVectors) / 3, 0, Mesh.MaxBones);

    /// <summary>The instance for the current graphics device; one made for an earlier device is dropped (its GPU objects went with that device).</summary>
    public static ClassicShader ForCurrentDevice()
    {
        var device = GraphicsDevice.Require();
        if (s_instance != null && ReferenceEquals(s_device, device)) return s_instance;
        if (s_instance != null)
        {
            s_instance.Release(abandon: true);
            s_instance = null;
        }
        s_instance = new ClassicShader();
        s_device = device;
        return s_instance;
    }

    private void Release(bool abandon)
    {
        foreach (var program in _programs.Values)
        {
            if (program == null) continue;
            if (abandon) program.Shader.Abandon();
            else program.Shader.Dispose();
        }
        if (abandon) _white.Abandon();
        else _white.Dispose();
        if (abandon) _whiteCube?.Abandon();
        else _whiteCube?.Dispose();
    }

    private const ShaderFeatures EngineFeatures = ShaderFeatures.PerPixel | ShaderFeatures.Cube | ShaderFeatures.Skinned |
        ShaderFeatures.Morphed | ShaderFeatures.VertexGlow;

    /// <summary>The pieces of <paramref name="table"/> a program with these features is built with, in table order.</summary>
    internal static ShaderPiece[] PiecesOf(ShaderFeatures features, ShaderPiece[] table)
    {
        if ((features & ~EngineFeatures) == 0) return [];
        return Array.FindAll(table, piece => (features & piece.Feature) != 0);
    }

    /// <summary>The feature set with what it brings along: lighting per pixel for <see cref="ShaderFeatures.Surfaces"/>,
    /// <see cref="ShaderFeatures.Shadows"/> and any piece of <paramref name="table"/> in the set that has a lighting hook.</summary>
    internal static ShaderFeatures WithImplied(ShaderFeatures features, ShaderPiece[] table)
    {
        if ((features & (ShaderFeatures.Surfaces | ShaderFeatures.Shadows)) != 0) features |= ShaderFeatures.PerPixel;
        foreach (var piece in table)
            if (piece.LitPerPixel && (features & piece.Feature) != 0) features |= ShaderFeatures.PerPixel;
        return features;
    }

    /// <summary>The features of a draw: the engine's own, and those of the pieces that are on for it.</summary>
    private static ShaderFeatures FeaturesFor(in DrawContext context, MeshAnimation animation, bool cube)
    {
        var features = context.Scene.Lighting == LightingMode.PerPixel ? ShaderFeatures.PerPixel : ShaderFeatures.None;
        if (cube) features |= ShaderFeatures.Cube;
        if (animation == MeshAnimation.Skinned) features |= ShaderFeatures.Skinned;
        else if (animation == MeshAnimation.Morphed) features |= ShaderFeatures.Morphed;
        if (Glows(context.Material)) features |= ShaderFeatures.VertexGlow;
        var table = Pieces;
        if (table.Length == 0) return features;
        var own = features;
        foreach (var piece in table)
            if (piece.IsOn(context)) features |= piece.Feature;
        return features == own ? features : WithImplied(features, table);
    }

    private Program Make(ShaderFeatures features)
    {
        var pieces = PiecesOf(features, Pieces);
        return new Program(Shader.Create(VertexSource(features, _boneCapacity, pieces), FragmentSource(features, pieces)),
            (features & ShaderFeatures.Skinned) != 0 ? _boneCapacity : 0, pieces,
            eighthCubeByIndex: (features & ShaderFeatures.Cube) != 0 && pieces.Length > 0);
    }

    /// <summary>The program for a feature set, made on first use; null when it failed to compile or link on this device
    /// (tried once, reported once).</summary>
    private Program? ProgramFor(ShaderFeatures features)
    {
        if (_programs.TryGetValue(features, out var known)) return known;
        try
        {
            var made = Make(features);
            _programs[features] = made;
            return made;
        }
        catch (ShaderException e)
        {
            _programs[features] = null;
            bool skinned = (features & ShaderFeatures.Skinned) != 0, morphed = (features & ShaderFeatures.Morphed) != 0;
            bool shadows = (features & ShaderFeatures.Shadows) != 0;
            var ofPieces = features & ~EngineFeatures;
            _failures[features] = (ShaderFailedKey + features,
                $"The graphics device could not build the mesh shader for {features}: " +
                (shadows ? "surfaces that need it are drawn lit, without shadows"
                    : skinned ? "skinned surfaces that need it are drawn in their bind pose"
                    : morphed ? "morphed surfaces that need it are drawn at their first frame" : "surfaces that need it are not drawn"));
            // Without pieces this is the skinned program itself: the device cannot skin. With pieces only this
            // combination is lost, and its draws fall back to the unanimated program of the same pieces.
            if (skinned && ofPieces == 0) _skinningFailed = true;
            if (Diagnostics.Enabled)
            {
                string kind = skinned ? "skinned" : morphed ? "morphed" : "plain";
                string effect = shadows ? "Surfaces that need it are drawn lit, without shadows, on this device." : (skinned, morphed, ofPieces == 0) switch
                {
                    (true, _, true) => "Skinned meshes are not skinned on the GPU on this device (Mesh.MaxBonesOnThisDevice is now 0).",
                    (true, _, false) => "Skinned meshes drawn with it are drawn in their bind pose on this device.",
                    (_, true, true) => "Morphed meshes are drawn at their first frame on this device.",
                    (_, true, false) => "Morphed meshes drawn with it are drawn at their first frame on this device.",
                    _ => "Meshes that need it are not drawn on this device.",
                };
                bool cube = (features & ShaderFeatures.Cube) != 0, perPixel = (features & ShaderFeatures.PerPixel) != 0;
                Diagnostics.Log($"Bolt: the mesh layer's {kind}{(cube ? " cube" : "")} shader ({(perPixel ? "per-pixel" : "per-vertex")} lighting" +
                    $"{(ofPieces == 0 ? "" : $", with {ofPieces}")}) failed to compile or link. {effect} {e.Message}");
            }
            return null;
        }
    }

    /// <summary>A 1x1 white cube for the cube units no layer uses (the cube programs read all seven).</summary>
    private CubeTexture WhiteCube()
    {
        if (_whiteCube != null) return _whiteCube;
        var cube = CubeTexture.Create(1);
        for (int face = 0; face < 6; face++) cube.SetPixels((CubeFace)face, [Color.White]);
        return _whiteCube = cube;
    }

    /// <summary>True when a layer in use is a cube: the material is drawn with a cube program.</summary>
    private static bool HasCubeLayer(Material material)
    {
        foreach (var layer in material.Layers)
            if (layer is { Blend: not LayerBlend.None, Cube: not null }) return true;
        return false;
    }

    /// <summary>
    /// Sends everything a draw needs and returns the program to draw with. Normals go through the inverse transpose of
    /// <paramref name="world"/>; a singular world matrix (a zero scale on some axis) has no inverse, and the world matrix
    /// itself is used instead. <paramref name="textures"/> gets the textures of the layers in use, in order, to be bound
    /// to units 0, 1, ... for the draw; <paramref name="cubes"/> the cube textures for <c>uCube0..6</c>, empty unless a
    /// layer in use is a cube (then the material is drawn with a cube program, and every slot is filled). There are
    /// seven cube units for the eight layers: a cube in the eighth place in use borrows the unit of a place whose
    /// layer is not a cube (<c>uCube7</c> is pointed at it), and when all eight layers are cubes the eighth is left
    /// out and the scene's <see cref="SceneSettings.Warning"/> is raised with <see cref="CubeLayerLimitKey"/>. <paramref name="shadowAtlas"/> is the texture a piece gave for
    /// <c>uShadowAtlas</c>, or null. The pieces that are on for the draw (<see cref="ShaderPiece.IsOn"/>, asked with
    /// the draw's <see cref="DrawContext"/>: <paramref name="instanced"/> and the size of the target drawn into are
    /// for them) choose the program with the engine's own features and send after the engine has.
    /// <paramref name="bones"/> (skinned) and <paramref name="morph"/> (morphed) were checked by the caller: at most
    /// <see cref="BoneCapacity"/> bones. Null, with nothing sent, when the program the draw needs failed to compile or
    /// link on this device: there is nothing to draw with. A skinned or morphed mesh whose program failed is drawn with
    /// the unanimated program of the same features instead. After the draw, <see cref="ForgetTextures"/> lets the
    /// textures go.
    /// </summary>
    public Shader? Prepare(Material material, in Matrix4x4 world, Camera camera, in Matrix4x4 projection, SceneSettings scene,
        MeshAnimation animation, ReadOnlySpan<Matrix4x4> bones, float morph, out ReadOnlySpan<Texture> textures,
        out ReadOnlySpan<CubeTexture> cubes, out Texture? shadowAtlas, bool opaque = false, bool instanced = false,
        int targetWidth = 0, int targetHeight = 0)
    {
        bool cube = HasCubeLayer(material);
        var context = new DrawContext
        {
            Material = material, Camera = camera, Scene = scene, World = world, Projection = projection,
            Instanced = instanced, TargetWidth = targetWidth, TargetHeight = targetHeight,
        };
        var features = FeaturesFor(context, animation, cube);
        var program = ProgramFor(features);
        // The scene hears of a set that could not be built (once per set), so a program's own log can say why a
        // surface vanished or stopped moving; Diagnostics was told when it failed.
        if (program == null && _failures.TryGetValue(features, out var failure)) scene.Warn(failure.Key, failure.Text);
        if (program == null && (features & ShaderFeatures.Shadows) != 0)
        {
            // Lit as before, without shadows (still per pixel); a set that fails here too is warned of in its turn.
            features &= ~ShaderFeatures.Shadows;
            program = ProgramFor(features);
            if (program == null && _failures.TryGetValue(features, out var fallback)) scene.Warn(fallback.Key, fallback.Text);
        }
        if (program == null && animation != MeshAnimation.None)
        {
            // The unanimated program reads the same first vertex stream and leaves the second alone.
            animation = MeshAnimation.None;
            program = ProgramFor(features & ~(ShaderFeatures.Skinned | ShaderFeatures.Morphed));
        }
        shadowAtlas = null;
        if (program == null)
        {
            textures = default;
            cubes = default;
            return null;
        }
        _prepared = program;
        if (animation == MeshAnimation.Skinned) program.SetBones(bones);
        else if (animation == MeshAnimation.Morphed) program.Set("uMorph", ref program.Morph, morph);
        var effects = material.Effects;
        bool fullBright = (effects & MaterialEffects.FullBright) != 0;

        program.Set("uWorld", ref program.World, world);
        program.Set("uNormalMatrix", ref program.NormalMatrix,
            Matrix4x4.Invert(world, out var inverse) ? Matrix4x4.Transpose(inverse) : world);
        program.Set("uView", ref program.View, camera.View);
        program.Set("uViewProj", ref program.ViewProj, camera.View * projection);
        program.Set("uCameraPos", ref program.CameraPos,
            Matrix4x4.Invert(camera.View, out var cameraWorld) ? cameraWorld.Translation : Vector3.Zero);

        program.Set("uMaterialColor", ref program.MaterialColor, new Vector4(material.Rgb, material.Alpha));
        program.Set("uUseVertexColor", ref program.UseVertexColor, (effects & MaterialEffects.VertexColor) != 0 ? 1f : 0f);
        program.Set("uFlat", ref program.Flat, (effects & MaterialEffects.FlatShaded) != 0 ? 1f : 0f);
        program.Set("uShininess", ref program.Shininess, material.Shininess);
        program.Set("uAmbient", ref program.Ambient, fullBright ? Vector3.One : material.Ambient ?? scene.AmbientRgb);

        int count = fullBright ? 0 : Math.Min(Math.Min(scene.MaxLights, MaxLights), scene.Lights.Count);
        count = Math.Max(0, count);
        program.SetLights(scene.Lights, count, noDirectional: (effects & MaterialEffects.NoDirectionalLights) != 0);

        textures = program.SetLayers(material, _white, cube ? WhiteCube() : null, out cubes, out bool cubeLeftOut);
        if (cubeLeftOut) scene.Warn(CubeLayerLimitKey, CubeLayerLimitText);

        // Alpha test (brush.cpp: only when layer 0's texture is masked; gxscene.cpp: reference 128 * alpha, or 0 with
        // vertex alpha, compared "greater" with the pixel's final alpha). -1 lets every pixel through. A layer 0 with a
        // role other than colour (TextureRole) is no mask.
        float alphaRef = material.Layers[0] is { Masked: true, CountsForAlpha: true }
            ? ((effects & MaterialEffects.VertexAlpha) != 0 ? 0f : 128f / 255f * material.Alpha)
            : -1f;
        program.Set("uAlphaRef", ref program.AlphaRef, alphaRef);

        bool fog = camera.Fog == FogMode.Linear && (effects & MaterialEffects.NoFog) == 0;
        program.Set("uFogRange", ref program.FogRange, new Vector3(camera.FogNear, camera.FogFar, fog ? 1 : 0));
        var fc = camera.FogColor;
        program.Set("uFogColor", ref program.FogColor, new Vector3(fc.R / 255f, fc.G / 255f, fc.B / 255f));
        program.Set("uWireframe", ref program.Wireframe, scene.Wireframe ? 1f : 0f);
        program.Set("uOpaque", ref program.Opaque, opaque ? 1f : 0f);

        foreach (var piece in program.Pieces) piece.Send?.Invoke(program.Uniforms, context);
        shadowAtlas = program.Uniforms.ShadowAtlas;
        return program.Shader;
    }

    /// <summary>
    /// The lighting, shared by both programs. Direct3D 7 semantics as Blitz3D sets them up: diffuse and ambient material
    /// colour are the material (or vertex) colour, light ambient is 0, the specular colour is white and its power
    /// <c>shininess * 128</c>, attenuation is <c>1 / (d / range)</c> (gxlight.cpp sets only the linear term) and the cut-off
    /// range is at its maximum, a spot light's cones are full angles with falloff 1, the viewer is local.
    /// Looked up on real Blitz3D 1.98 (task E3): <c>range / distance</c> is not clamped near the light (a light at half
    /// its range gives twice its colour); a point or spot light exactly at the point gives no light; the clamp to 0..1
    /// comes after the material colour is applied (material 0.5 under two full lights is 1, not 0.5). Material, ambient
    /// and light colours arrive as given, above 1 or negative (Direct3D keeps them as floats): a negative light takes
    /// light away, and only the final lit colour is clamped.
    /// </summary>
    // The arrays are MaxLights long (the text was written with the literal 32; the pinned shader hashes hold it).
    internal static readonly string LightingFormula = $$"""
        uniform vec3 uAmbient;          // scene ambient, white when full bright
        uniform float uShininess;
        uniform vec3 uCameraPos;        // world space, for the local viewer
        uniform int uLightCount;
        uniform vec4 uLightPos[{{MaxLights}}];     // xyz world position, w kind: 1 directional, 2 point, 3 spot
        uniform vec4 uLightDir[{{MaxLights}}];     // xyz unit direction the light shines in, w range
        uniform vec4 uLightColor[{{MaxLights}}];   // rgb
        uniform vec2 uLightCone[{{MaxLights}}];    // cosine of half the inner and half the outer cone angle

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

    /// <summary>
    /// Skinning and morphing, applied to the object-space position and normal before the world transform (and so before
    /// the lighting, the flat values and the wireframe, which all follow from them). Skinned: position
    /// <c>sum of w_k * (p times bone_k)</c>, normal <c>sum of w_k * (n times bone_k's 3x3)</c>, normalised later; slots of
    /// weight 0 are skipped (their index may be anything), and a vertex whose weights add up to 0 is left as given.
    /// Morphed: position and normal <c>mix(first, second, uMorph)</c>.
    /// </summary>
    internal const string AnimationFormula = """
        #if SKINNED
        void animate(inout vec3 position, inout vec3 normal) {
            if (aWeights.x + aWeights.y + aWeights.z + aWeights.w == 0.0) return;
            vec4 p = vec4(position, 1.0);
            vec3 sp = vec3(0.0), sn = vec3(0.0);
            for (int k = 0; k < 4; k++) {
                float w = aWeights[k];
                if (w == 0.0) continue;
                int b = int(aBones[k] + 0.5) * 3;
                vec4 c0 = uBones[b], c1 = uBones[b + 1], c2 = uBones[b + 2];
                sp += w * vec3(dot(p, c0), dot(p, c1), dot(p, c2));
                sn += w * vec3(dot(normal, c0.xyz), dot(normal, c1.xyz), dot(normal, c2.xyz));
            }
            position = sp;
            normal = sn;
        }
        #elif MORPHED
        void animate(inout vec3 position, inout vec3 normal) {
            position = mix(position, aPosition2, uMorph);
            normal = mix(normal, aNormal2, uMorph);
        }
        #else
        void animate(inout vec3 position, inout vec3 normal) { }
        #endif
        """;

    /// <summary>
    /// The vertex shader of a feature set, with the text of <paramref name="pieces"/> (those of the set,
    /// <see cref="PiecesOf"/>) at the hook points. Without pieces the text is byte for byte what it was before pieces
    /// existed: every addition for them is a string that is then empty.
    /// </summary>
    internal static string VertexSource(ShaderFeatures features, int boneCapacity, ShaderPiece[] pieces)
    {
        bool perPixel = (features & ShaderFeatures.PerPixel) != 0, cube = (features & ShaderFeatures.Cube) != 0;
        bool skinned = (features & ShaderFeatures.Skinned) != 0, morphed = (features & ShaderFeatures.Morphed) != 0;
        bool glow = (features & ShaderFeatures.VertexGlow) != 0;
        string declarations = "", beforeTransform = "", atEnd = "", worldMatrix = "uWorld", normalMatrix = "uNormalMatrix";
        string lighting = glow ? WithGlow(LightingFormula) : LightingFormula;
        string glowDeclarations = glow ? GlowVertexDeclarations : "", glowStart = glow ? GlowVertexStart : "";
        if (pieces.Length > 0)
        {
            declarations = "\n// For the pieces (see ShaderPiece), then their own declarations and the hook point.\n" +
                "out vec3 vWorldPosition;\nout vec3 vWorldNormal;\n" + Declarations(pieces, piece => piece.VertexDeclarations) +
                "void hookVertexPosition(inout vec3 position, inout vec3 normal, inout mat4 worldMatrix, inout mat4 normalMatrix) {\n" +
                Paste(pieces, piece => piece.VertexPosition) + "}";
            beforeTransform = "\n    mat4 worldMatrix = uWorld, normalMatrix = uNormalMatrix;\n" +
                "    hookVertexPosition(position, normal, worldMatrix, normalMatrix);";
            (worldMatrix, normalMatrix) = ("worldMatrix", "normalMatrix");
            atEnd = "\n    vWorldPosition = world.xyz;\n    vWorldNormal = n;";
        }
        return ShaderPrelude.Vertex + $$"""
        #define PER_PIXEL {{(perPixel ? 1 : 0)}}
        #define CUBE {{(cube ? 1 : 0)}}
        #define SKINNED {{(skinned ? 1 : 0)}}
        #define MORPHED {{(morphed ? 1 : 0)}}
        layout(location = 0) in vec3 aPosition;
        layout(location = 1) in vec3 aNormal;
        layout(location = 2) in vec4 aColor;
        layout(location = 3) in vec2 aTexCoord0;
        layout(location = 4) in vec2 aTexCoord1;
        layout(location = 5) in vec3 aBarycentric;  // only the wireframe copy of a mesh has it; (0,0,0) otherwise
        #if SKINNED
        layout(location = 6) in vec4 aBones;        // bone indices, 0..255 as floats
        layout(location = 7) in vec4 aWeights;
        uniform vec4 uBones[{{3 * Math.Max(1, boneCapacity)}}];       // three per bone: columns 1, 2, 3 of the row-vector matrix
        #elif MORPHED
        layout(location = 6) in vec3 aPosition2;    // the second frame
        layout(location = 7) in vec3 aNormal2;
        uniform float uMorph;
        #endif
        uniform mat4 uWorld;
        uniform mat4 uNormalMatrix;     // inverse transpose of uWorld
        uniform mat4 uView;
        uniform mat4 uViewProj;
        uniform vec4 uMaterialColor;    // rgb, alpha
        uniform float uUseVertexColor;
        // Each value is passed twice: interpolated, and flat (OpenGL takes a flat value from a triangle's last vertex;
        // flat shading draws triangles rotated so that is the first one, as in Direct3D).
        #if PER_PIXEL
        out vec3 vPosition; flat out vec3 vPositionFlat;
        out vec3 vNormal; flat out vec3 vNormalFlat;
        out vec3 vBase; flat out vec3 vBaseFlat;
        #else
        {{lighting}}
        out vec3 vLit; flat out vec3 vLitFlat;
        out vec3 vSpecular; flat out vec3 vSpecularFlat;
        #if CUBE
        out vec3 vCubePosition;         // world space, for cube layers (per pixel lighting has vPosition and vNormal)
        out vec3 vCubeNormal;
        #endif
        #endif
        out float vAlpha; flat out float vAlphaFlat;
        out vec2 vTexCoord0;
        out vec2 vTexCoord1;
        out vec3 vViewNormal;           // unit camera-space normal (or zero), for sphere maps
        out float vViewDepth;           // camera-space z, for fog
        out vec3 vBarycentric;
        {{AnimationFormula}}{{glowDeclarations}}{{declarations}}

        void main() {
            vec3 position = aPosition, normal = aNormal;
            animate(position, normal);{{beforeTransform}}
            vec4 world = {{worldMatrix}} * vec4(position, 1.0);
            vec3 n = mat3({{normalMatrix}}) * normal;
            n = dot(n, n) > 0.0 ? normalize(n) : vec3(0.0);
            vec3 base = mix(uMaterialColor.rgb, aColor.rgb, uUseVertexColor);{{glowStart}}
            // Blitz3D (gxscene.cpp COLORVERTEX for FX 2 only, confirmed on Blitz3D 1.98): with vertex colour the alpha is
            // the vertex's alone; without it the material's. Vertex alpha (FX 32) only forces blending.
            vAlpha = vAlphaFlat = mix(uMaterialColor.a, aColor.a, uUseVertexColor);
        #if PER_PIXEL
            vPosition = vPositionFlat = world.xyz;
            vNormal = vNormalFlat = n;
            vBase = vBaseFlat = base;
        #else
            vec3 spec;
            vLit = vLitFlat = classicLight(world.xyz, n, base, spec);
            vSpecular = vSpecularFlat = spec;
        #if CUBE
            vCubePosition = world.xyz;
            vCubeNormal = n;
        #endif
        #endif
            vTexCoord0 = aTexCoord0;
            vTexCoord1 = aTexCoord1;
            vec3 vn = mat3(uView) * n;
            vViewNormal = dot(vn, vn) > 0.0 ? normalize(vn) : vec3(0.0);
            vViewDepth = (uView * world).z;
            vBarycentric = aBarycentric;
            gl_Position = uViewProj * world;{{atEnd}}
        }
        """;
    }

    /// <summary>The pieces' texts for a declarations hook, each under a comment naming its feature.</summary>
    private static string Declarations(ShaderPiece[] pieces, Func<ShaderPiece, string> hook)
    {
        var text = new System.Text.StringBuilder();
        foreach (var piece in pieces)
        {
            string part = hook(piece);
            if (part.Length > 0) text.Append("// ").Append(piece.Feature).Append('\n').Append(part).Append('\n');
        }
        return text.ToString();
    }

    /// <summary>The pieces' texts for a hook inside a function, in table order, each in braces of its own.</summary>
    private static string Paste(ShaderPiece[] pieces, Func<ShaderPiece, string> hook)
    {
        var text = new System.Text.StringBuilder();
        foreach (var piece in pieces)
        {
            string part = hook(piece);
            if (part.Length > 0) text.Append("    {   // ").Append(piece.Feature).Append('\n').Append(part).Append("\n    }\n");
        }
        return text.ToString();
    }

    /// <summary>
    /// <see cref="LightingFormula"/> for a fragment shader with pieces: the shininess read is
    /// <c>classicShininess</c> (set in <c>main</c>: <c>uShininess</c> times the pieces' SpecularScale), and each light
    /// that faces the point is scaled by <c>hookLightFactor</c> (the pieces' LightFactor, defined after their
    /// declarations).
    /// </summary>
    private static readonly string HookedLightingFormula = HookLighting();

    private static string HookLighting()
    {
        int declared = EndOfLine(LightingFormula, "uniform float uShininess;");
        string uniforms = LightingFormula[..declared], function = LightingFormula[declared..].Replace("uShininess", "classicShininess");
        int facing = EndOfLine(function, "if (nl <= 0.0) continue;");
        return uniforms +
            "float classicShininess;         // uShininess times the pieces' SpecularScale\n" +
            "float hookLightFactor(int i, vec3 P, vec3 N, vec3 L);\n" +
            function[..facing] + "        factor *= hookLightFactor(i, P, N, L);\n" + function[facing..];
    }

    /// <summary>The index just after the line of <paramref name="text"/> that holds <paramref name="anchor"/>.</summary>
    private static int EndOfLine(string text, string anchor)
    {
        int at = text.IndexOf(anchor, StringComparison.Ordinal);
        int end = at < 0 ? -1 : text.IndexOf('\n', at);
        if (end < 0) throw new InvalidOperationException($"The lighting formula no longer has the line '{anchor}' the hook points are placed by.");
        return end + 1;
    }

    /// <summary>What the fragment stage gives every piece, pasted before the pieces' own declarations.</summary>
    private const string PieceHelpers = """
        // For the pieces (see ShaderPiece), then their own declarations and the hook points.
        #if !PER_PIXEL && !CUBE
        uniform vec3 uCameraPos;
        #endif
        in vec3 vWorldPosition;
        in vec3 vWorldNormal;
        bool dropped = false;           // a piece sets it instead of discard: the pixel goes once the layers are done
        vec3 surfaceNormal;             // unit world normal of the pixel (or zero): interpolated, then what the pixel is lit with

        // A coordinate put through a layer's scale, rotation, offset and row order, as layerCoord does with the mesh's.
        vec2 layerTransform(vec2 source, vec4 m, vec4 o) {
            vec2 uv = vec2(source.x * m.x + source.y * m.z, source.x * m.y + source.y * m.w) + o.xy;
            if (o.z > 0.5) uv.y = 1.0 - uv.y;
            return uv;
        }

        // Layer k's 2D texture at uv. The derivatives are taken before the choice, so every choice filters alike.
        vec4 layerTexel(int k, vec2 uv) {
            vec2 dx = dFdx(uv), dy = dFdy(uv);
            if (k <= 0) return textureGrad(uTexture0, uv, dx, dy);
            if (k == 1) return textureGrad(uTexture1, uv, dx, dy);
            if (k == 2) return textureGrad(uTexture2, uv, dx, dy);
            if (k == 3) return textureGrad(uTexture3, uv, dx, dy);
            if (k == 4) return textureGrad(uTexture4, uv, dx, dy);
            if (k == 5) return textureGrad(uTexture5, uv, dx, dy);
            if (k == 6) return textureGrad(uTexture6, uv, dx, dy);
            return textureGrad(uTexture7, uv, dx, dy);
        }

        """;

    /// <summary>The fragment stage's hook points as functions, each holding the pieces' texts for it.</summary>
    private static string FragmentHooks(ShaderPiece[] pieces) =>
        "void hookFragmentStart() {\n" + Paste(pieces, piece => piece.FragmentStart) + "}\n" +
        "vec2 hookLayerCoord(int k, vec2 uv) {\n" + Paste(pieces, piece => piece.LayerCoord) + "    return uv;\n}\n" +
        "float hookLayerStrength(int k) {\n    float strength = 1.0;\n" + Paste(pieces, piece => piece.LayerStrength) + "    return strength;\n}\n" +
        "void hookSurfaceNormal(inout vec3 N) {\n" + Paste(pieces, piece => piece.SurfaceNormal) + "}\n" +
        "float hookSpecularScale() {\n    float scale = 1.0;\n" + Paste(pieces, piece => piece.SpecularScale) + "    return scale;\n}\n" +
        "float hookLightFactor(int i, vec3 P, vec3 N, vec3 L) {\n    float factor = 1.0;\n" + Paste(pieces, piece => piece.LightFactor) +
        "    return factor;\n}";

    /// <summary>
    /// Texture layers, alpha test, fog and wireframe, the fragment stage of both programs. From gxscene.cpp's texture
    /// stage set-up: one Direct3D 7 stage per layer in use, in layer order, starting from the lit colour and alpha. Each
    /// layer makes <c>current = op(current, texel)</c>, clamped to 0..1: Alpha mixes by the texel's alpha, Multiply,
    /// Add, Dot3 (the dot of the two colours expanded from 0..1 to -1..1, in every channel), Multiply2x. The alpha is
    /// multiplied by the texel's alpha only for a layer with alpha or a mask (D3DTOP_MODULATE); other layers keep it
    /// (D3DTOP_SELECTARG2). Coordinates are the layer's set through texture.cpp's matrix, or for a sphere map
    /// <c>(N.x * 0.5 + 0.5, -N.y * 0.5 + 0.5)</c> from the camera-space normal (gxscene.cpp's sphere_mat, which replaces
    /// the layer's own transform). The alpha test compares the final alpha, after every layer, as Direct3D does.
    /// Cube layers (cube programs only) are looked up per pixel by the world-space direction <see cref="CubeMode"/>
    /// documents, from the interpolated (smooth, also when flat shaded: Blitz3D's flat shading only changes the lighting)
    /// world position and normal.
    /// </summary>
    internal const string TexturingFormula = """
        uniform int uLayerCount;
        uniform vec4 uLayerInfo[8];     // x blend (1 alpha, 2 multiply, 3 add, 4 dot3, 5 multiply 2x), y coordinate set, z has alpha,
                                        // w 0 plain, 1 sphere map, 2 cube reflection, 3 cube normal, 4 cube refraction
        uniform vec4 uLayerMatrix[8];   // u' = u * x + v * z + offset.x, v' = u * y + v * w + offset.y
        uniform vec4 uLayerOffset[8];   // xy offset, z 1 when the texture's rows are stored bottom-up
        uniform float uAlphaRef;        // the pixel is kept when its alpha is greater; -1 for no test
        uniform vec3 uFogRange;         // near, far, 1 when fog is on
        uniform vec3 uFogColor;
        uniform float uWireframe;
        uniform float uOpaque;          // 1: an unblended draw for a mirrored camera writes alpha 1 (the reflection
                                        // is composited by alpha); the alpha test above still uses the pixel's alpha

        vec2 layerCoord(vec4 info, vec4 m, vec4 o) {
            vec2 uv;
            if (info.w > 0.5) {
                uv = vec2(vViewNormal.x * 0.5 + 0.5, -vViewNormal.y * 0.5 + 0.5);
            } else {
                vec2 t = info.y > 0.5 ? vTexCoord1 : vTexCoord0;
                uv = vec2(t.x * m.x + t.y * m.z, t.x * m.y + t.y * m.w) + o.xy;
            }
            if (o.z > 0.5) uv.y = 1.0 - uv.y;
            return uv;
        }

        vec4 applyLayer(vec4 current, vec4 texel, vec4 info) {
            int blend = int(info.x + 0.5);
            vec3 c = current.rgb, t = texel.rgb;
            if (blend == 1) c = mix(c, t, texel.a);
            else if (blend == 2) c = c * t;
            else if (blend == 3) c = c + t;
            else if (blend == 4) c = vec3(dot(c * 2.0 - 1.0, t * 2.0 - 1.0));   // Direct3D 7 also copies this into alpha; Bolt keeps alpha
            else if (blend == 5) c = c * t * 2.0;
            return vec4(clamp(c, 0.0, 1.0), info.z > 0.5 ? current.a * texel.a : current.a);
        }

        // Linear fog by camera-space depth: none up to near, all from far on.
        vec3 applyFog(vec3 color) {
            if (uFogRange.z < 0.5) return color;
            float nearZ = uFogRange.x, farZ = uFogRange.y;
            float f = farZ != nearZ ? clamp((farZ - vViewDepth) / (farZ - nearZ), 0.0, 1.0) : (vViewDepth < farZ ? 1.0 : 0.0);
            return mix(uFogColor, color, f);
        }

        // Wireframe keeps only the pixels next to a triangle's edges: along each row or column, the last pixel inside
        // the triangle (vBarycentric is 0 on the edge opposite each corner and changes by about one step per pixel).
        bool awayFromTheEdges() {
            vec3 perPixel = max(abs(dFdx(vBarycentric)), abs(dFdy(vBarycentric)));
            return uWireframe > 0.5 && all(greaterThanEqual(vBarycentric, perPixel));
        }
        """;

    /// <summary>
    /// The cube directions of a pixel, world space (see <see cref="CubeMode"/>): from the interpolated world position P
    /// and unit normal N and the camera position C, reflection <c>reflect(normalize(P - C), N)</c>, normal <c>N</c>,
    /// refraction <c>P - C</c>. Looked up with <see cref="CubeTexture.GlslLookup"/>.
    /// </summary>
    internal const string CubeFormula = $$"""
        #if !PER_PIXEL
        uniform vec3 uCameraPos;
        in vec3 vCubePosition;
        in vec3 vCubeNormal;
        #endif
        {{CubeTexture.GlslLookup}}
        vec3 cubeReflection, cubeNormal, cubeView;

        void cubeDirections() {
        #if PER_PIXEL
            vec3 P = vPosition, N = vNormal;
        #else
            vec3 P = vCubePosition, N = vCubeNormal;
        #endif
            cubeNormal = dot(N, N) > 0.0 ? normalize(N) : vec3(0.0);
            cubeView = P - uCameraPos;
            cubeReflection = reflect(dot(cubeView, cubeView) > 0.0 ? normalize(cubeView) : vec3(0.0), cubeNormal);
        }

        // kind: uLayerInfo.w, 2 reflection, 3 normal, 4 refraction.
        vec3 cubeDirection(float kind) { return kind < 2.5 ? cubeReflection : (kind < 3.5 ? cubeNormal : cubeView); }
        """;

    /// <summary>The uniform int a cube program with pieces reads its eighth layer's cube by: the slot (0..6) of the
    /// cube sampler it shares, as <c>uCube7</c>'s unit is in a program without pieces.</summary>
    private const string EighthCubeSlot = "uCube7Slot";

    /// <summary>The eighth layer's cube lookup of a cube program with pieces: one of <c>uCube0..6</c>, chosen by
    /// <see cref="EighthCubeSlot"/> (uniform across the draw, so every pixel takes the same branch).</summary>
    private const string EighthCubeFormula = $$"""
        vec4 eighthCube(vec3 direction) {
            if ({{EighthCubeSlot}} <= 0) return sampleCube(uCube0, direction);
            if ({{EighthCubeSlot}} == 1) return sampleCube(uCube1, direction);
            if ({{EighthCubeSlot}} == 2) return sampleCube(uCube2, direction);
            if ({{EighthCubeSlot}} == 3) return sampleCube(uCube3, direction);
            if ({{EighthCubeSlot}} == 4) return sampleCube(uCube4, direction);
            if ({{EighthCubeSlot}} == 5) return sampleCube(uCube5, direction);
            return sampleCube(uCube6, direction);
        }

        """;

    /// <summary>
    /// The fragment shader of a feature set (the same for plain, skinned and morphed), with the text of
    /// <paramref name="pieces"/> (those of the set, <see cref="PiecesOf"/>) at the hook points. Without pieces the
    /// text is byte for byte what it was before pieces existed: every addition for them is a string that is then empty.
    /// </summary>
    internal static string FragmentSource(ShaderFeatures features, ShaderPiece[] pieces)
    {
        bool perPixel = (features & ShaderFeatures.PerPixel) != 0, cube = (features & ShaderFeatures.Cube) != 0;
        bool hooked = pieces.Length > 0, glow = (features & ShaderFeatures.VertexGlow) != 0;
        // A cube program with pieces has no eighth cube sampler: a piece may declare a sampler of its own (the
        // shadow atlas), and 8 + 8 + 1 would pass the 16 sampler variables a driver must accept. Its eighth layer
        // reads one of uCube0..6 by the uniform int uCube7Slot (EighthCubeFormula). Without pieces the text is unchanged.
        bool eighthByIndex = cube && hooked;
        var samplers = new System.Text.StringBuilder();
        var layers = new System.Text.StringBuilder();
        for (int k = 0; k < Material.MaxLayers; k++)
        {
            samplers.Append($"uniform sampler2D uTexture{k};\n");
            bool eighthCube = eighthByIndex && k == CubeTexture.MaxPerDraw;
            if (cube) samplers.Append(eighthCube ? $"uniform int {EighthCubeSlot};\n" : $"uniform samplerCube uCube{k};\n");
            // Layer k reads uTexture{k} or, when it is a cube (cube programs only), uCube{k}: samplers by constant index.
            // uCube0..6 read the seven cube units in order; uCube7 reads whichever of them Program.SetLayers points it at.
            string coord = $"layerCoord(uLayerInfo[{k}], uLayerMatrix[{k}], uLayerOffset[{k}])";
            if (hooked) coord = $"hookLayerCoord({k}, {coord})";
            string texel = $"texture(uTexture{k}, {coord})";
            string cubeTexel = eighthCube ? $"eighthCube(cubeDirection(uLayerInfo[{k}].w))" : $"sampleCube(uCube{k}, cubeDirection(uLayerInfo[{k}].w))";
            if (cube) texel = $"uLayerInfo[{k}].w > 1.5 ? {cubeTexel} : {texel}";
            string applied = $"applyLayer(current, {texel}, uLayerInfo[{k}])";
            if (hooked) applied = $"mix(current, {applied}, hookLayerStrength({k}))";
            layers.Append($"    if (uLayerCount > {k}) current = {applied};\n");
        }
        string lighting = LightingFormula, declarations = "", atStart = "", beforeLighting = "", afterCubeDirections = "";
        if (hooked)
        {
            lighting = HookedLightingFormula;
            declarations = "\n" + (eighthByIndex ? EighthCubeFormula : "") + PieceHelpers +
                Declarations(pieces, piece => piece.FragmentDeclarations) + FragmentHooks(pieces);
            atStart = "\n    surfaceNormal = dot(vWorldNormal, vWorldNormal) > 0.0 ? normalize(vWorldNormal) : vec3(0.0);\n" +
                "    hookFragmentStart();";
            beforeLighting = "\n    vec3 givenNormal = n;\n    hookSurfaceNormal(n);\n    surfaceNormal = n;\n" +
                "    classicShininess = uShininess * hookSpecularScale();";
            // A normal a piece changed is the one cube layers reflect in, too.
            afterCubeDirections = "\n#if PER_PIXEL\n    if (n != givenNormal) {\n        cubeNormal = n;\n" +
                "        cubeReflection = reflect(dot(cubeView, cubeView) > 0.0 ? normalize(cubeView) : vec3(0.0), n);\n    }\n#endif";
            layers.Append("    if (dropped) discard;\n");
        }
        if (glow) lighting = WithGlow(lighting);
        string glowDeclarations = glow ? GlowFragmentDeclarations : "", glowStart = glow ? GlowFragmentStart : "";
        return ShaderPrelude.Fragment + $$"""
        #define PER_PIXEL {{(perPixel ? 1 : 0)}}
        #define CUBE {{(cube ? 1 : 0)}}
        uniform float uFlat;
        #if PER_PIXEL
        {{lighting}}
        in vec3 vPosition; flat in vec3 vPositionFlat;
        in vec3 vNormal; flat in vec3 vNormalFlat;
        in vec3 vBase; flat in vec3 vBaseFlat;{{glowDeclarations}}
        #else
        in vec3 vLit; flat in vec3 vLitFlat;
        in vec3 vSpecular; flat in vec3 vSpecularFlat;
        #endif
        in float vAlpha; flat in float vAlphaFlat;
        in vec2 vTexCoord0;
        in vec2 vTexCoord1;
        in vec3 vViewNormal;
        in float vViewDepth;
        in vec3 vBarycentric;
        {{samplers}}
        {{TexturingFormula}}
        {{(cube ? CubeFormula : "")}}{{declarations}}
        out vec4 fragColor;

        void main() {
            bool flatShaded = uFlat > 0.5;
            bool offEdge = awayFromTheEdges();   // derivatives before any discard{{atStart}}
        #if PER_PIXEL
            vec3 n = flatShaded ? vNormalFlat : vNormal;
            n = dot(n, n) > 0.0 ? normalize(n) : vec3(0.0);{{beforeLighting}}
            vec3 spec;{{glowStart}}
            vec3 lit = classicLight(flatShaded ? vPositionFlat : vPosition, n, flatShaded ? vBaseFlat : vBase, spec);
        #else
            vec3 lit = flatShaded ? vLitFlat : vLit;
            vec3 spec = flatShaded ? vSpecularFlat : vSpecular;
        #endif
            vec4 current = vec4(lit, flatShaded ? vAlphaFlat : vAlpha);
        #if CUBE
            cubeDirections();{{afterCubeDirections}}
        #endif
        {{layers}}
            if (offEdge || !(current.a > uAlphaRef)) discard;
            // Specular is added after the layers, then fog.
            fragColor = vec4(applyFog(clamp(current.rgb + spec, 0.0, 1.0)), uOpaque > 0.5 ? 1.0 : current.a);
        }
        """;
    }

    /// <summary>One compiled program and the uniform values it was last given (null: not sent yet).</summary>
    private sealed class Program(Shader shader, int boneCapacity, ShaderPiece[] pieces, bool eighthCubeByIndex)
    {
        public readonly Shader Shader = shader;

        /// <summary>The pieces the program was built with, and the setter their <see cref="ShaderPiece.Send"/> uses.</summary>
        public readonly ShaderPiece[] Pieces = pieces;
        public readonly ShaderUniforms Uniforms = new(shader);
        public Matrix4x4? World, NormalMatrix, View, ViewProj;
        public Vector3? CameraPos, Ambient, FogRange, FogColor;
        public Vector4? MaterialColor;
        public float? UseVertexColor, Flat, Shininess, AlphaRef, Wireframe, Morph, Opaque;
        private readonly Vector4[] _bones = new Vector4[3 * boneCapacity], _packed = new Vector4[3 * boneCapacity];

        /// <summary>
        /// Sends the bones as three vec4 each, the first three columns of the row-vector matrix, so the shader's
        /// <c>dot(vec4(p, 1), column)</c> is <c>p * M</c>; only when some changed since this program last had them.
        /// </summary>
        public void SetBones(ReadOnlySpan<Matrix4x4> bones)
        {
            if (bones.IsEmpty) return;
            var packed = _packed.AsSpan(0, bones.Length * 3);
            for (int i = 0; i < bones.Length; i++)
            {
                var m = bones[i];
                packed[3 * i] = new Vector4(m.M11, m.M21, m.M31, m.M41);
                packed[3 * i + 1] = new Vector4(m.M12, m.M22, m.M32, m.M42);
                packed[3 * i + 2] = new Vector4(m.M13, m.M23, m.M33, m.M43);
            }
            SendIfChanged("uBones", packed, _bones);
        }
        private int? _lightCount, _layerCount;
        // What the eighth layer's cube reads: uCube7's unit, which the device sets to the last cube unit at link; or,
        // in a program with pieces, the unit of the slot uCube7Slot names, which starts as 0 and is not yet sent.
        private int _cube7Unit = eighthCubeByIndex ? -1 : LastCubeUnit;
        private readonly Vector4[] _layerInfo = new Vector4[Material.MaxLayers], _layerMatrix = new Vector4[Material.MaxLayers],
            _layerOffset = new Vector4[Material.MaxLayers];
        private readonly Texture[] _textures = new Texture[Material.MaxLayers];
        private readonly CubeTexture[] _cubes = new CubeTexture[CubeTexture.MaxPerDraw];
        private const int LastCubeUnit = CubeTexture.FirstUnit + CubeTexture.MaxPerDraw - 1;
        private readonly Vector4[] _pos = new Vector4[MaxLights], _dir = new Vector4[MaxLights], _color = new Vector4[MaxLights];
        private readonly Vector2[] _cone = new Vector2[MaxLights];

        /// <summary>Lets go of the textures of the last draw; the next <see cref="SetLayers"/> fills every slot again.</summary>
        public void ForgetTextures()
        {
            Array.Clear(_textures);
            Array.Clear(_cubes);
            Uniforms.ShadowAtlas = null;
        }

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

        /// <summary>
        /// Sends the layers in use (present, with a blend other than None), packed in order, and returns their
        /// textures followed by <paramref name="filler"/> up to <see cref="Material.MaxLayers"/>. The transform is texture.cpp's matrix: turned, scaled, then moved, with the values Blitz3D's
        /// commands store (bbblitz3d.cpp: scale 1 / Scale, angle -Rotation, position -Offset).
        /// A cube layer at place k of the packed order gets <paramref name="filler"/> as its texture and its cube as
        /// <paramref name="cubes"/>[k]; the other cube slots get <paramref name="cubeFiller"/>. Without a cube filler
        /// (a program without cube samplers) <paramref name="cubes"/> is empty. There are
        /// <see cref="CubeTexture.MaxPerDraw"/> cube units, one fewer than layers: a cube layer in the eighth place
        /// takes the slot of a place whose layer is not a cube, and the sampler <c>uCube7</c> is set to that slot's
        /// unit (otherwise to the last cube unit, which it shares with <c>uCube6</c>). When the seven places before it
        /// are cubes too, the eighth is left out (as if its blend were None) and <paramref name="cubeLeftOut"/> is true.
        /// </summary>
        public ReadOnlySpan<Texture> SetLayers(Material material, Texture filler, CubeTexture? cubeFiller,
            out ReadOnlySpan<CubeTexture> cubes, out bool cubeLeftOut)
        {
            cubeLeftOut = false;
            int cube7Unit = LastCubeUnit;
            if (cubeFiller != null) Array.Fill(_cubes, cubeFiller);
            Span<Vector4> info = stackalloc Vector4[Material.MaxLayers], matrix = stackalloc Vector4[Material.MaxLayers],
                offset = stackalloc Vector4[Material.MaxLayers];
            int count = 0;
            foreach (var layer in material.Layers)
            {
                if (layer == null || layer.Blend == LayerBlend.None) continue;
                int cubeSlot = count;
                if (layer.Cube != null && count >= CubeTexture.MaxPerDraw)
                {
                    cubeSlot = -1;
                    for (int slot = 0; slot < _cubes.Length && cubeSlot < 0; slot++)
                        if (ReferenceEquals(_cubes[slot], cubeFiller)) cubeSlot = slot;   // a place without a cube
                    if (cubeSlot < 0)
                    {
                        cubeLeftOut = true;
                        continue;
                    }
                    cube7Unit = CubeTexture.FirstUnit + cubeSlot;
                }
                float r = -layer.RotationDegrees * (MathF.PI / 180), c = MathF.Cos(r), s = MathF.Sin(r);
                float sx = 1 / layer.Scale.X, sy = 1 / layer.Scale.Y;
                // A masked texture has alpha too (texture.cpp), so its layer multiplies by the texel's alpha.
                float kind = layer.Cube == null ? (layer.SphereMap ? 1 : 0)
                    : layer.CubeMode switch { CubeMode.Normal => 3, CubeMode.Refraction => 4, _ => 2 };   // other values: reflection
                info[count] = new Vector4((float)layer.Blend, layer.CoordSource == TextureCoordSource.Uv1 ? 1 : 0, layer.HasAlpha || layer.Masked ? 1 : 0, kind);
                matrix[count] = new Vector4(c * sx, -s * sy, s * sx, c * sy);
                if (layer.Cube is { } cube)
                {
                    offset[count] = default;
                    _textures[count] = filler;
                    _cubes[cubeSlot] = cube;
                }
                else
                {
                    offset[count] = new Vector4(-layer.Offset, layer.Texture!.IsBottomUp ? 1 : 0, 0);
                    _textures[count] = layer.Texture;
                }
                count++;
            }
            if (_layerCount != count)
            {
                Shader.Set("uLayerCount", count);
                _layerCount = count;
            }
            if (count > 0)
            {
                SendIfChanged("uLayerInfo", info[..count], _layerInfo);
                SendIfChanged("uLayerMatrix", matrix[..count], _layerMatrix);
                SendIfChanged("uLayerOffset", offset[..count], _layerOffset);
            }
            // The program declares a sampler on every unit, so units above the layers in use get the 1x1 white filler
            // rather than whatever was bound last (which could be the very texture being drawn into).
            for (int i = count; i < _textures.Length; i++) _textures[i] = filler;
            if (cubeFiller != null && _cube7Unit != cube7Unit)
            {
                if (eighthCubeByIndex) Shader.Set(EighthCubeSlot, cube7Unit - CubeTexture.FirstUnit);
                else Shader.Set("uCube7", cube7Unit);
                _cube7Unit = cube7Unit;
            }
            cubes = cubeFiller != null ? _cubes : default;
            return _textures;
        }

        /// <summary>Sends the first <paramref name="count"/> lights; arrays only when some element changed. With
        /// <paramref name="noDirectional"/> (<see cref="MaterialEffects.NoDirectionalLights"/>) each directional light
        /// is sent at its index as a light that reaches nothing, a point light of colour 0 and range 0 (range over
        /// distance is 0, so it gives neither diffuse nor specular, as a light Direct3D has switched off).</summary>
        public void SetLights(List<Light> lights, int count, bool noDirectional)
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
                var d = light.Direction;
                d = d.LengthSquared() > 0 ? Vector3.Normalize(d) : Vector3.UnitZ;
                if (noDirectional && light.Kind == LightKind.Directional)
                {
                    pos[i] = new Vector4(light.Position, (float)LightKind.Point);
                    dir[i] = new Vector4(d, 0);
                    color[i] = new Vector4(Vector3.Zero, 1);
                }
                else
                {
                    pos[i] = new Vector4(light.Position, (float)light.Kind);
                    dir[i] = new Vector4(d, light.Range);
                    color[i] = new Vector4(light.Rgb, 1);
                }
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
