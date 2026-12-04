using System.Numerics;

namespace Bolt.Scene;

/// <summary>
/// A camera effect that changes the picture's colours: brightness, contrast, saturation and a tint. Add it to
/// <see cref="CameraEntity.Effects"/>.
/// </summary>
/// <remarks>
/// <para>Each pixel's colour <c>c</c> (channels 0..1) goes through, in this order:</para>
/// <list type="number">
/// <item>brightness: <c>c * Brightness</c>;</item>
/// <item>contrast about the middle grey: <c>(c - 0.5) * Contrast + 0.5</c>;</item>
/// <item>saturation towards the pixel's luminance <c>l = 0.299 r + 0.587 g + 0.114 b</c>:
/// <c>l + (c - l) * Saturation</c>;</item>
/// <item>tint: <c>c * Tint</c>, channel by channel;</item>
/// </list>
/// <para>and is clamped to 0..1 once, at the end. The picture's alpha does not change. With the defaults (tint 1,1,1,
/// brightness, contrast and saturation 1) the effect draws nothing: the picture stays exactly as it was, at no
/// cost.</para>
/// </remarks>
public sealed class ColorFilter : Effect
{
    readonly EffectShader _shader;
    Vector3 _tint = Vector3.One;
    float _brightness = 1, _contrast = 1, _saturation = 1;

    /// <summary>A colour filter that changes nothing until its settings are changed.</summary>
    public ColorFilter() => _shader = CreateShader("""
        uniform vec3 uTint;
        uniform float uBrightness;
        uniform float uContrast;
        uniform float uSaturation;

        vec4 effect(vec2 uv)
        {
            vec4 c = picture(uv);
            vec3 v = c.rgb * uBrightness;
            v = (v - 0.5) * uContrast + 0.5;
            float l = dot(v, vec3(0.299, 0.587, 0.114));
            v = mix(vec3(l), v, uSaturation);
            v *= uTint;
            return vec4(clamp(v, 0.0, 1.0), c.a);
        }
        """);

    /// <summary>What each channel is multiplied by last: (1, 0, 0) keeps red only; (1, 1, 1), the default, changes
    /// nothing. Values above 1 are allowed.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component NaN, negative or infinite.</exception>
    public Vector3 Tint
    {
        get => _tint;
        set => _tint = new Vector3(
            EffectSetting.NotNegative(value.X, nameof(Tint)),
            EffectSetting.NotNegative(value.Y, nameof(Tint)),
            EffectSetting.NotNegative(value.Z, nameof(Tint)));
    }

    /// <summary>What the colour is multiplied by first: 2 doubles it, 0 makes it black; 1 by default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">NaN, negative or infinite.</exception>
    public float Brightness
    {
        get => _brightness;
        set => _brightness = EffectSetting.NotNegative(value, nameof(Brightness));
    }

    /// <summary>How far colours are pushed from the middle grey (0.5): 0 makes everything middle grey, above 1 more
    /// contrast; 1 by default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">NaN, negative or infinite.</exception>
    public float Contrast
    {
        get => _contrast;
        set => _contrast = EffectSetting.NotNegative(value, nameof(Contrast));
    }

    /// <summary>How colourful the picture is: 0 grey, 1 as it was (the default), above 1 more colourful.</summary>
    /// <exception cref="ArgumentOutOfRangeException">NaN, negative or infinite.</exception>
    public float Saturation
    {
        get => _saturation;
        set => _saturation = EffectSetting.NotNegative(value, nameof(Saturation));
    }

    /// <inheritdoc/>
    protected override void Apply(EffectPass pass)
    {
        if (_tint == Vector3.One && _brightness == 1 && _contrast == 1 && _saturation == 1) return;
        _shader.Set("uTint", _tint);
        _shader.Set("uBrightness", _brightness);
        _shader.Set("uContrast", _contrast);
        _shader.Set("uSaturation", _saturation);
        pass.Draw(_shader);
    }
}
