using System.Numerics;
using Bolt.Graphics.Gpu;

namespace Bolt.Scene;

/// <summary>
/// A shader of a camera <see cref="Effect"/>, made by <see cref="Effect.CreateShader"/> from GLSL that defines one
/// function, <c>vec4 effect(vec2 uv)</c>: the new colour of the picture at <c>uv</c>. The engine puts the version
/// line, <see cref="Header"/> and a <c>main</c> around it (<see cref="FragmentSource"/>), so every effect shader has
/// the same inputs and keeps the picture's alpha. The program is compiled when first used and again after a release
/// or on another graphics device.
/// </summary>
/// <remarks>
/// <para><b>Coordinates.</b> <c>uv</c> is a place in the picture, from 0 to 1 across the whole of the camera's target
/// (not across the camera's rectangle), in the row order the picture is stored in. It is what the helpers below take.
/// Do not sample <c>uTexture0</c> or <c>uTexture1</c> yourself and do not use the varyings <c>vUv</c> and
/// <c>vPicture</c> of <see cref="ShaderPrelude.FullScreenVertex"/>: in a pass into a scratch target they address that
/// target, not the picture. (In a pass over the picture, <c>uv</c> equals <c>vUv</c> and <c>topDown(uv)</c> equals
/// <c>vPicture</c>.)</para>
/// <para><b>Helpers</b> (all take <c>uv</c> as given to <c>effect</c>, moved as the effect likes):</para>
/// <list type="bullet">
/// <item><c>vec4 picture(vec2 uv)</c>: the picture so far. The lookup is clamped to the camera's rectangle: beyond its
/// edge the edge pixels repeat. The picture outside the rectangle (another camera's part, 2D drawing, or stale pixels)
/// is never read; this is the chain's rule, which is why effects read the picture through this helper only.</item>
/// <item><c>float sceneDepth(vec2 uv)</c>: how far away what the camera drew at <c>uv</c> is, in world units along the
/// camera's view direction, for perspective and orthographic cameras; the camera's far distance where it drew nothing.
/// For a camera entity with a scale, the near and far distances are in its scaled units and <c>sceneDepth</c> is
/// multiplied back by <c>uDepthScale</c> (the length of the camera's world Z axis) into world units.
/// Clamped to the camera's rectangle like <c>picture</c>.</item>
/// <item><c>vec4 scratch(sampler2D target, vec2 uv)</c>: a scratch target (<see cref="EffectPass.Scratch"/>) passed to
/// the pass as one of its own textures, read at the place <c>uv</c> of the picture. A scratch target holds the camera's
/// rectangle only, so nothing outside it can be read; beyond its edge the edge pixels repeat.
/// <c>vec2 scratchTexel(sampler2D target)</c> is the step in <c>uv</c> from one of its pixels to the next.</item>
/// <item><c>vec2 topDown(vec2 uv)</c>: the same place counted from the picture's top-left corner, (0,0), to its
/// bottom-right, (1,1), whatever the row order. Use it for positions (times <c>uPictureSize</c>: pixels from the
/// top-left corner of the target) and to sample a texture stored top-down (<see cref="Texture.IsBottomUp"/> false: a
/// loaded or uploaded one); a texture stored bottom-up (a render target's) is sampled at <c>uv</c>.</item>
/// </list>
/// <para><b>Inputs</b>, set before every pass: <c>uPictureSize</c> (vec2: the picture's size in pixels),
/// <c>uTime</c> (float: <see cref="World.Time"/> in seconds), <c>uDepthRange</c> (vec2: the camera's near and far
/// distance, in the camera's own units), <c>uDepthScale</c> (float: world units per unit of the camera's view space
/// along its view direction; 1 for an unscaled camera), <c>uOrthographic</c> (float: 1 for an orthographic camera), <c>uViewport</c> (vec4: the camera's
/// rectangle in <c>uv</c>, xy its lowest corner, zw its size; <c>(uv - uViewport.xy) / uViewport.zw</c> runs 0..1
/// across the rectangle), <c>uArea</c> (vec4: the rectangle <c>picture</c> clamps to, xy its lowest and zw its highest
/// <c>uv</c>, half a pixel inside the camera's rectangle), <c>uTexture0</c> (the picture so far), <c>uTexture1</c> (its
/// depth, 0..1) and <c>uTexture2</c>..<c>uTexture7</c> (sampler2D: the textures the effect gave the pass, in order).
/// All are declared by <see cref="Header"/>; the effect's text declares only its own uniforms.</para>
/// <para><b>Alpha.</b> The alpha <c>effect</c> returns is dropped and the picture's alpha kept, unless
/// <see cref="KeepAlpha"/> is set to false (the shader's <c>uKeepAlpha</c> is then 0). In a pass into a scratch target
/// the alpha returned is written as it is.</para>
/// <para>Names the text must leave alone: those above, <c>main</c>, <c>fragColor</c>, <c>uKeepAlpha</c>,
/// <c>uPassMap</c>, <c>uTexture0BottomUp</c>, <c>vUv</c>.</para>
/// </remarks>
public sealed class EffectShader
{
    /// <summary>
    /// The GLSL every effect shader has between <see cref="ShaderPrelude.Fragment"/> and its own text: the declarations
    /// of the built-in inputs and the helpers <c>picture</c>, <c>sceneDepth</c>, <c>scratch</c>, <c>scratchTexel</c> and
    /// <c>topDown</c> (see <see cref="EffectShader"/>). Ends in a newline.
    /// </summary>
    /// <remarks>The depth texture holds 0 at the near distance and 1 at the far one, from clip z -1..1 of
    /// <see cref="Camera.GetProjection"/>; <c>sceneDepth</c> is that projection turned around: for a perspective camera
    /// <c>2fn / (f + n - (2d - 1)(f - n))</c>, for an orthographic one <c>n + d (f - n)</c>.</remarks>
    public const string Header = """
        uniform sampler2D uTexture0;
        uniform sampler2D uTexture1;
        uniform sampler2D uTexture2;
        uniform sampler2D uTexture3;
        uniform sampler2D uTexture4;
        uniform sampler2D uTexture5;
        uniform sampler2D uTexture6;
        uniform sampler2D uTexture7;
        uniform float uTexture0BottomUp;
        uniform vec2 uPictureSize;
        uniform float uTime;
        uniform vec2 uDepthRange;
        uniform float uDepthScale;
        uniform float uOrthographic;
        uniform vec4 uViewport;
        uniform vec4 uArea;
        uniform vec4 uPassMap;
        uniform float uKeepAlpha;
        in vec2 vUv;
        out vec4 fragColor;

        vec4 picture(vec2 uv)
        {
            return textureLod(uTexture0, clamp(uv, uArea.xy, uArea.zw), 0.0);
        }

        float sceneDepth(vec2 uv)
        {
            float d = textureLod(uTexture1, clamp(uv, uArea.xy, uArea.zw), 0.0).r;
            float n = uDepthRange.x;
            float f = uDepthRange.y;
            if (uOrthographic > 0.5) return (n + d * (f - n)) * uDepthScale;
            return 2.0 * f * n / (f + n - (2.0 * d - 1.0) * (f - n)) * uDepthScale;
        }

        vec4 scratch(sampler2D target, vec2 uv)
        {
            return textureLod(target, (uv - uViewport.xy) / uViewport.zw, 0.0);
        }

        vec2 scratchTexel(sampler2D target)
        {
            return uViewport.zw / vec2(textureSize(target, 0));
        }

        vec2 topDown(vec2 uv)
        {
            return vec2(uv.x, mix(uv.y, 1.0 - uv.y, uTexture0BottomUp));
        }

        """;

    /// <summary>What follows the effect's text: the place written, as a place in the picture, goes to <c>effect</c>, and
    /// the picture's alpha is put back unless the shader keeps its own.</summary>
    const string Main = """

        void main()
        {
            vec4 color = effect(uPassMap.xy + vUv * uPassMap.zw);
            fragColor = vec4(color.rgb, mix(color.a, texture(uTexture0, vUv).a, uKeepAlpha));
        }

        """;

    readonly string _body;
    Shader? _program;
    IGpuDevice? _device;    // the device _program or _failure belongs to
    string? _failure;       // why it did not compile on _device: not tried again there
    bool _warned;
    bool _disposed;

    internal EffectShader(string body) => _body = body;

    /// <summary>The whole fragment shader made from an effect's text <paramref name="body"/>:
    /// <see cref="ShaderPrelude.Fragment"/>, <see cref="Header"/>, a <c>#line 1</c> directive (so the compiler's
    /// messages count lines of <paramref name="body"/>), the text, and the engine's <c>main</c>. Its vertex shader is
    /// <see cref="ShaderPrelude.FullScreenVertex"/>.</summary>
    public static string FragmentSource(string body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return ShaderPrelude.Fragment + Header + "#line 1\n" + body + "\n" + Main;
    }

    /// <summary>Whether passes over the picture with this shader keep the picture's alpha (the default) or write the
    /// alpha <c>effect</c> returns.</summary>
    public bool KeepAlpha { get; set; } = true;

    /// <summary>
    /// Compiles the program now, on the current graphics device, if it is not compiled there yet: for an effect that
    /// wants to know before its first pass whether its text compiles. Otherwise the first pass does it, and a shader
    /// that fails there draws nothing and is reported once through <see cref="World.Warning"/>.
    /// </summary>
    /// <exception cref="ShaderException">The text does not compile or link; the message has the driver's log.</exception>
    /// <exception cref="InvalidOperationException">There is no graphics device (no window was made).</exception>
    /// <exception cref="ObjectDisposedException">The shader's effect was disposed.</exception>
    public void Compile()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (Program() is null) throw new ShaderException(_failure!);
    }

    /// <summary>The program on the current device, compiled if need be; null when it does not compile there (see
    /// <see cref="Failure"/>) or the shader was disposed. One of another device is forgotten: its GPU object went with
    /// that device.</summary>
    internal Shader? Program()
    {
        if (_disposed) return null;
        var device = GraphicsDevice.Require();
        if (!ReferenceEquals(device, _device))
        {
            _program?.Abandon();
            (_program, _failure, _warned, _device) = (null, null, false, device);
        }
        if (_program is { IsDisposed: false } made) return made;
        if (_failure is not null) return null;
        try
        {
            return _program = Shader.Create(ShaderPrelude.FullScreenVertex, FragmentSource(_body));
        }
        catch (ShaderException e)
        {
            _failure = e.Message;
            return null;
        }
    }

    /// <summary>Why the program did not compile on the current device, or null.</summary>
    internal string? Failure => _failure;

    /// <summary>True the first time it is asked after a failure: the warning is given once per device.</summary>
    internal bool TakeWarning()
    {
        if (_failure is null || _warned) return false;
        return _warned = true;
    }

    /// <summary>Sets a <c>float</c> uniform of the effect's own. Call it in <see cref="Effect.Apply"/>, before the pass
    /// that draws with the shader; the value stays until set again or the program is compiled anew. A name the shader
    /// does not have, and a shader that did not compile or was disposed, are ignored.</summary>
    public void Set(string name, float value) => Program()?.Set(name, value);

    /// <summary>Sets an <c>int</c> uniform; see <see cref="Set(string, float)"/>.</summary>
    public void Set(string name, int value) => Program()?.Set(name, value);

    /// <summary>Sets a <c>vec2</c> uniform; see <see cref="Set(string, float)"/>.</summary>
    public void Set(string name, Vector2 value) => Program()?.Set(name, value);

    /// <summary>Sets a <c>vec3</c> uniform; see <see cref="Set(string, float)"/>.</summary>
    public void Set(string name, Vector3 value) => Program()?.Set(name, value);

    /// <summary>Sets a <c>vec4</c> uniform; see <see cref="Set(string, float)"/>.</summary>
    public void Set(string name, Vector4 value) => Program()?.Set(name, value);

    /// <summary>Sets a <c>vec4</c> uniform to a colour, each channel 0..1; see <see cref="Set(string, float)"/>.</summary>
    public void Set(string name, Color value) => Program()?.Set(name, value);

    /// <summary>Sets a <c>mat4</c> uniform (16 floats in field order M11..M44); see <see cref="Set(string, float)"/>.</summary>
    public void Set(string name, Matrix4x4 value) => Program()?.Set(name, value);

    // Arrays: elements 0..values.Length-1 of the uniform array name (or from element k on for "name[k]"). An empty span,
    // or more values than the array declares, throws ArgumentException (Shader's rule); an unknown name is ignored.

    /// <summary>Sets a <c>float</c> array uniform (for example blur weights); see <see cref="Set(string, float)"/>.</summary>
    /// <exception cref="ArgumentException">No values, or more than the array declares.</exception>
    public void Set(string name, ReadOnlySpan<float> values) => Program()?.Set(name, values);

    /// <summary>Sets a <c>vec2</c> array uniform; see <see cref="Set(string, ReadOnlySpan{float})"/>.</summary>
    /// <exception cref="ArgumentException">No values, or more than the array declares.</exception>
    public void Set(string name, ReadOnlySpan<Vector2> values) => Program()?.Set(name, values);

    /// <summary>Sets a <c>vec3</c> array uniform; see <see cref="Set(string, ReadOnlySpan{float})"/>.</summary>
    /// <exception cref="ArgumentException">No values, or more than the array declares.</exception>
    public void Set(string name, ReadOnlySpan<Vector3> values) => Program()?.Set(name, values);

    /// <summary>Sets a <c>vec4</c> array uniform; see <see cref="Set(string, ReadOnlySpan{float})"/>.</summary>
    /// <exception cref="ArgumentException">No values, or more than the array declares.</exception>
    public void Set(string name, ReadOnlySpan<Vector4> values) => Program()?.Set(name, values);

    /// <summary>Frees the program (forgets it when its device is gone); it is compiled again when next used.</summary>
    internal void Release()
    {
        var program = _program;
        (_program, _failure, _warned) = (null, null, false);
        if (program is null) return;
        if (ReferenceEquals(_device, GraphicsDevice.Current)) program.Dispose();
        else program.Abandon();
    }

    /// <summary>Frees the program for good: the shader's effect was disposed.</summary>
    internal void Dispose()
    {
        _disposed = true;
        Release();
    }
}
