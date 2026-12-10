using System.Numerics;
using System.Runtime.InteropServices;

namespace Bolt;

/// <summary>
/// What a program of the mesh layer's shader (<see cref="ClassicShader"/>) is built with: the set is the key the
/// programs are kept under, each compiled the first time a draw needs it. The first four and <see cref="VertexGlow"/>
/// are the engine's own combinations (<see cref="Skinned"/> and <see cref="Morphed"/> never together); each of the
/// others belongs to one <see cref="ShaderPiece"/>. <see cref="Surfaces"/> and <see cref="Shadows"/> on a draw bring <see cref="PerPixel"/>
/// with them, whatever the scene's lighting mode.
/// </summary>
[Flags]
internal enum ShaderFeatures
{
    None = 0,

    /// <summary>Lighting per pixel instead of per vertex.</summary>
    PerPixel = 1,

    /// <summary>A layer in use is a cube map.</summary>
    Cube = 2,

    Skinned = 4,
    Morphed = 8,

    /// <summary>The camera's clip plane (<see cref="Camera.ClipPlane"/>).</summary>
    ClipPlane = 16,

    /// <summary>Texture roles, coordinate sources, distortion, fresnel and sway.</summary>
    Surfaces = 32,

    /// <summary>The surface receives shadows.</summary>
    Shadows = 64,

    /// <summary>The world matrix comes per instance (<see cref="Frame.DrawMeshInstanced"/>).</summary>
    Instanced = 128,

    /// <summary>The vertices' colours are added to the lit colour (<see cref="MaterialEffects.VertexGlow"/>). The
    /// engine's own, not a piece's: no hook reaches the lit colour in the vertex stage, so the text it adds is
    /// compiled in only for this bit (<c>ClassicShader.Glow.cs</c>), and programs without it are unchanged.</summary>
    VertexGlow = 256,
}

/// <summary>
/// One feature's part of the mesh layer's shader: GLSL text pasted at named hook points of the programs whose feature
/// set has <paramref name="Feature"/>, and what it sends for each draw. A piece lives in a file of its own
/// (<c>ClassicShader.Clip.cs</c>, ...) and is registered by one line in <see cref="ClassicShader.BuiltInPieces"/>.
/// A draw for which no piece is on compiles and sends exactly what it did before pieces existed.
/// </summary>
/// <remarks>
/// <para><b>Turning on.</b> For each draw every registered piece's <paramref name="IsOn"/> is asked, with the draw's
/// <see cref="DrawContext"/>; it must be cheap and must not send or change anything. The features of the pieces that
/// are on, with the engine's own (lighting mode, cube layers, animation), choose the program. A piece with text in
/// <paramref name="SurfaceNormal"/>, <paramref name="SpecularScale"/> or <paramref name="LightFactor"/> is lit per pixel
/// whenever it is on (those hooks run in the per-pixel lighting), as are <see cref="ShaderFeatures.Surfaces"/> and
/// <see cref="ShaderFeatures.Shadows"/> in any case. Any other piece keeps the scene's lighting mode, so its text
/// must work with lighting per vertex too.</para>
/// <para><b>Pasting.</b> Each hook's texts are pasted in table order, each inside braces of its own, so two pieces may
/// use the same local names. Text is statements (declarations for the two <c>...Declarations</c> hooks, at global
/// scope). Names a piece declares at global scope (uniforms, varyings, functions, globals) should start with its
/// own prefix; the engine's names start with <c>u</c>, <c>a</c>, <c>v</c>, <c>hook</c>, <c>classic</c>, <c>cube</c>,
/// <c>layer</c> and <c>apply</c>. Use <c>dropped = true;</c> rather than <c>discard</c> (below).</para>
/// <para><b>Vertex stage.</b> Visible everywhere: the attributes <c>aPosition</c>, <c>aNormal</c>, <c>aColor</c>,
/// <c>aTexCoord0</c>, <c>aTexCoord1</c> (locations 0..5 are the mesh's, 6 and 7 the skin's or morph's; 8 and up are
/// free for a piece's own, for example per-instance attributes), the uniforms <c>uWorld</c>, <c>uNormalMatrix</c>,
/// <c>uView</c>, <c>uViewProj</c>, <c>uMaterialColor</c>. Vertex uniforms are a budget only in skinned programs
/// on a device with fewer than 544 vertex uniform vectors (OpenGL guarantees 256), where the bones take all but
/// <see cref="ClassicShader.ReservedVertexVectors"/>: a per-vertex-lit skinned program then has about 9 vectors spare
/// for pieces, a per-pixel-lit one (no lights in its vertex stage) over 100. On a device with 1024 vectors, 128 bones
/// and the rest use 535 and nearly 500 are spare. A piece that is lit per vertex keeps its vertex uniforms to a few.
/// <list type="bullet">
/// <item><paramref name="VertexDeclarations"/>: global scope of the vertex shader (uniforms, attributes, <c>out</c>
/// varyings, functions).</item>
/// <item><paramref name="VertexPosition"/>: runs after skinning or morphing and before the world transform, with
/// <c>inout vec3 position</c> and <c>inout vec3 normal</c> (the mesh's own space), <c>inout mat4 worldMatrix</c>
/// (starts as <c>uWorld</c>; the world position will be <c>worldMatrix * vec4(position, 1.0)</c>, its translation
/// is <c>worldMatrix[3].xyz</c>) and <c>inout mat4 normalMatrix</c> (starts as <c>uNormalMatrix</c>, the inverse
/// transpose of the world matrix; the world normal will be <c>mat3(normalMatrix) * normal</c>, normalised). A piece
/// that replaces <c>worldMatrix</c> replaces <c>normalMatrix</c> to match. It may also write its own varyings
/// here.</item>
/// </list></para>
/// <para><b>Fragment stage.</b> Visible everywhere, beside what the piece declares: the varyings
/// <c>vWorldPosition</c> and <c>vWorldNormal</c> (world space, interpolated, in every lighting mode; the normal is
/// unit or zero at the vertices: normalise before use), <c>vTexCoord0</c>, <c>vTexCoord1</c>, <c>vViewNormal</c>
/// (unit camera-space normal or zero), <c>vViewDepth</c> (camera-space z), <c>vAlpha</c>; the uniforms
/// <c>uCameraPos</c> (world), <c>uLayerCount</c>, <c>uLayerInfo[8]</c>, <c>uLayerMatrix[8]</c>, <c>uLayerOffset[8]</c>
/// (see <see cref="ClassicShader.TexturingFormula"/>) and the
/// samplers <c>uTexture0..7</c>; with lighting per pixel also the lights (<c>uLightCount</c>, <c>uLightPos[32]</c>,
/// <c>uLightDir[32]</c>, <c>uLightColor[32]</c>, <c>uLightCone[32]</c>, see <see cref="ClassicShader.LightingFormula"/>),
/// <c>uAmbient</c> and <c>uShininess</c>. <b>Layers are known by their place, not their index in the material:</b> the <c>k</c> of the
/// layer hooks, of the layer uniforms and of <c>uTexture{k}</c> counts only the layers in use (null layers and
/// layers with blend None are skipped, as is the eighth of eight cube layers). A piece's <c>Send</c> gets the place
/// of material layer i from <see cref="DrawContext.LayerPlace"/> (-1: not drawn) and never repeats that rule.
/// <c>vec3 surfaceNormal</c> is the pixel's unit world normal (or zero): the interpolated normal from the start of
/// <c>main</c>, and with lighting per pixel, from after the SurfaceNormal hook on, the normal the pixel is lit with
/// (so the layer hooks see a normal map's result). Helpers: <c>vec2 layerCoord(uLayerInfo[k], uLayerMatrix[k], uLayerOffset[k])</c>
/// is layer k's ordinary coordinate; <c>vec2 layerTransform(vec2 source, vec4 m, vec4 o)</c> puts a coordinate of
/// the piece's own through a layer's scale, rotation, offset and row order (pass <c>uLayerMatrix[k]</c>,
/// <c>uLayerOffset[k]</c>; (0, 0) is the picture's top-left); <c>vec4 layerTexel(int k, vec2 uv)</c> reads layer k's
/// 2D texture at a coordinate (k may be a variable). <c>bool dropped</c>: set it to true to have the pixel discarded
/// once the layers are done; a <c>discard</c> statement works too, but leaves the derivatives (and so the texture
/// lookups and tangent frames) of other pieces undefined for the pixels around it.
/// <list type="bullet">
/// <item><paramref name="FragmentDeclarations"/>: global scope of the fragment shader, after everything above and
/// before every hook, so the other hooks' text may call what it declares.</item>
/// <item><paramref name="FragmentStart"/>: first in <c>main</c>, before lighting and layers.</item>
/// <item><paramref name="LayerCoord"/>: for each layer with a 2D texture, with <c>int k</c> (the layer's place) and
/// <c>inout vec2 uv</c>, the layer's final coordinate; replace it (<c>uv = layerTransform(mine, uLayerMatrix[k],
/// uLayerOffset[k]);</c>) or shift it. Must not call <c>hookLayerCoord</c>.</item>
/// <item><paramref name="LayerStrength"/>: for each layer in use, cube layers too, with <c>int k</c> and
/// <c>inout float strength</c> (starts at 1): the layer's result is mixed in by it, so 0 leaves colour and alpha as
/// they were before the layer. Multiply it (<c>strength *= x;</c>, with 0.0 to switch a layer off), never assign:
/// another piece may have scaled it already. The same goes for <c>scale</c> and <c>factor</c> below.</item>
/// <item><paramref name="SurfaceNormal"/> (per pixel): before lighting, with <c>inout vec3 N</c>, the unit world
/// normal the pixel is lit with (the triangle's when flat shaded, or zero). Leave it unit length. When a piece
/// changes it, cube layers reflect in the new normal too.</item>
/// <item><paramref name="SpecularScale"/> (per pixel): before lighting, with <c>inout float scale</c> (starts at 1):
/// the pixel is lit with shininess <c>uShininess * scale</c>.</item>
/// <item><paramref name="LightFactor"/> (per pixel): for each light that faces the pixel, with <c>int i</c> (the
/// light's index into the light uniforms), <c>vec3 P</c> and <c>vec3 N</c> (the position and normal the pixel is
/// lit at: for a flat-shaded material these are the triangle's, the same for all its pixels), <c>vec3 L</c> (unit,
/// towards the light) and <c>inout float factor</c> (starts at 1): the light's diffuse and specular contributions
/// are multiplied by it. Anything that must differ from pixel to pixel, a shadow lookup above all, uses
/// <c>vWorldPosition</c>, not <c>P</c>.</item>
/// </list></para>
/// <para><b>Sending.</b> <paramref name="Send"/> runs once for each draw the piece is on for, after the engine's own
/// uniforms, with the program's cached setter and the draw's context. The shadow atlas is the one texture a piece
/// can bring: <see cref="ShaderUniforms.ShadowAtlas"/>, read by <c>uShadowAtlas</c> (unit 15), which the piece
/// declares itself.</para>
/// <para><b>Passes that draw into what a piece reads.</b> Every mesh draw asks every piece, a depth-only draw
/// (<c>colorWrite: false</c>) included. A piece must be off while the texture it samples is the target: the shadow
/// piece while the shadow maps are drawn, which the pass arranges by drawing with <see cref="SceneSettings.Shadows"/>
/// null (the piece's <c>IsOn</c> tests it).</para>
/// <para><b>Failure.</b> A feature set whose program does not compile or link on the device is tried once; its
/// surfaces are then not drawn (skinned and morphed ones fall back to the unanimated program of the same pieces),
/// <see cref="Diagnostics"/> gets the driver's log and the scene's <see cref="SceneSettings.Warning"/> is raised once
/// with the key <c>ShaderFailed:</c> followed by the feature set.</para>
/// </remarks>
/// <param name="Feature">The bit this piece owns in the feature set.</param>
/// <param name="IsOn">Whether the piece is on for a draw.</param>
/// <param name="VertexDeclarations">Vertex shader, global scope.</param>
/// <param name="VertexPosition">Vertex shader, before the world transform.</param>
/// <param name="FragmentDeclarations">Fragment shader, global scope.</param>
/// <param name="FragmentStart">Fragment shader, first in <c>main</c>.</param>
/// <param name="LayerCoord">Replaces or shifts the coordinate of layer <c>k</c>.</param>
/// <param name="LayerStrength">Scales the contribution of layer <c>k</c>.</param>
/// <param name="SurfaceNormal">Replaces the normal <c>N</c> before lighting.</param>
/// <param name="SpecularScale">Scales shininess for the pixel.</param>
/// <param name="LightFactor">Scales the contribution of light <c>i</c>.</param>
/// <param name="Send">Sends the piece's uniforms for a draw.</param>
internal sealed record ShaderPiece(ShaderFeatures Feature, Func<DrawContext, bool> IsOn,
    string VertexDeclarations = "", string VertexPosition = "",
    string FragmentDeclarations = "", string FragmentStart = "", string LayerCoord = "", string LayerStrength = "",
    string SurfaceNormal = "", string SpecularScale = "", string LightFactor = "",
    Action<ShaderUniforms, DrawContext>? Send = null)
{
    /// <summary>True when the piece has text in a hook of the per-pixel lighting: a draw it is on for is lit per pixel.</summary>
    public bool LitPerPixel { get; } = SurfaceNormal.Length > 0 || SpecularScale.Length > 0 || LightFactor.Length > 0;
}

/// <summary>What a <see cref="ShaderPiece"/> is told about the draw being prepared.</summary>
internal readonly struct DrawContext
{
    public Material Material { get; init; }

    public Camera Camera { get; init; }

    /// <summary>The scene's settings: lights, <see cref="SceneSettings.Time"/>, <see cref="SceneSettings.Shadows"/>.</summary>
    public SceneSettings Scene { get; init; }

    /// <summary>The draw's world matrix (the identity for an instanced draw, whose matrices are per instance).</summary>
    public Matrix4x4 World { get; init; }

    /// <summary>The camera's projection for the viewport drawn into (<c>Camera.View * Projection</c> is <c>uViewProj</c>).</summary>
    public Matrix4x4 Projection { get; init; }

    /// <summary>Whether the mesh is drawn through <see cref="Frame.DrawMeshInstanced"/>.</summary>
    public bool Instanced { get; init; }

    /// <summary>The width, in pixels, of the whole target drawn into (the window or the render target, not the viewport).</summary>
    public int TargetWidth { get; init; }

    /// <summary>The height, in pixels, of the whole target drawn into. <c>gl_FragCoord.y</c> counts from its bottom row.</summary>
    public int TargetHeight { get; init; }

    /// <summary>The place of layer <paramref name="layer"/> of <see cref="Material"/> among its layers in use: the
    /// <c>k</c> the shader knows it by (hooks, <c>uLayerInfo[k]</c>, <c>uTexture{k}</c>), or -1 when the layer is not
    /// drawn (null, blend None, or the eighth of eight cube layers).</summary>
    public int LayerPlace(int layer) => ClassicShader.LayerPlace(Material, layer);

    /// <summary>Raises the scene's <see cref="SceneSettings.Warning"/> (once per key): for something the draw could
    /// not do as asked. <paramref name="key"/> names the kind of warning, <paramref name="text"/> is for the user.</summary>
    public void Warn(string key, string text) => Scene.Warn(key, text);
}

/// <summary>
/// The setter a <see cref="ShaderPiece"/> sends its uniforms through: one per program, remembering what each name was
/// last given, so a value is sent only when it changed. A name the program lacks is ignored.
/// </summary>
internal sealed class ShaderUniforms
{
    private readonly Shader _shader;
    private readonly Dictionary<string, float[]> _sent = new();

    internal ShaderUniforms(Shader shader) => _shader = shader;

    /// <summary>
    /// The shadow atlas of the draw being prepared, bound to texture unit 15 and read by <c>uShadowAtlas</c>
    /// (declared by the piece, as <c>sampler2DShadow</c> for a depth texture with comparison on). Null (as it is
    /// before each draw's pieces send) binds nothing.
    /// </summary>
    public Texture? ShadowAtlas { get; set; }

    public void Set(string name, float value)
    {
        if (Changed(name, [value])) _shader.Set(name, value);
    }

    public void Set(string name, int value)
    {
        if (Changed(name, [value])) _shader.Set(name, value);
    }

    public void Set(string name, Vector2 value)
    {
        if (Changed(name, [value.X, value.Y])) _shader.Set(name, value);
    }

    public void Set(string name, Vector3 value)
    {
        if (Changed(name, [value.X, value.Y, value.Z])) _shader.Set(name, value);
    }

    public void Set(string name, Vector4 value)
    {
        if (Changed(name, [value.X, value.Y, value.Z, value.W])) _shader.Set(name, value);
    }

    /// <summary>Sends the matrix as <see cref="Shader.Set(string, Matrix4x4)"/> does: <c>uniform mat4 m</c> then
    /// transforms a column vector, <c>m * vec4(p, 1.0)</c>, as the engine's own matrices do.</summary>
    public void Set(string name, Matrix4x4 value)
    {
        if (Changed(name, MemoryMarshal.Cast<Matrix4x4, float>(new ReadOnlySpan<Matrix4x4>(in value)))) _shader.Set(name, value);
    }

    /// <summary>Sets the first <c>values.Length</c> elements of a <c>float</c> array; the rest stay as they were.</summary>
    public void Set(string name, ReadOnlySpan<float> values)
    {
        if (Changed(name, values)) _shader.Set(name, values);
    }

    /// <summary>Sets the first <c>values.Length</c> elements of a <c>vec4</c> array; the rest stay as they were.</summary>
    public void Set(string name, ReadOnlySpan<Vector4> values)
    {
        if (Changed(name, MemoryMarshal.Cast<Vector4, float>(values))) _shader.Set(name, values);
    }

    /// <summary>Sets the first <c>values.Length</c> elements of a <c>mat4</c> array; the rest stay as they were.</summary>
    public void Set(string name, ReadOnlySpan<Matrix4x4> values)
    {
        if (Changed(name, MemoryMarshal.Cast<Matrix4x4, float>(values))) _shader.Set(name, values);
    }

    /// <summary>Whether the floats differ from what the name was last given (its first elements, for an array), and
    /// if so remembers them. An empty span is passed on for the shader to refuse.</summary>
    private bool Changed(string name, ReadOnlySpan<float> values)
    {
        if (_sent.TryGetValue(name, out var sent) && sent.Length >= values.Length)
        {
            if (values.Length > 0 && values.SequenceEqual(sent.AsSpan(0, values.Length))) return false;
            values.CopyTo(sent);
            return true;
        }
        _sent[name] = values.ToArray();
        return true;
    }
}
