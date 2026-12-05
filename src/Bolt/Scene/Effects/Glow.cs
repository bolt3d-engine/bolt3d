namespace Bolt.Scene;

/// <summary>
/// A camera effect that makes bright parts of the picture glow (bloom): what is brighter than
/// <see cref="Threshold"/> is blurred by <see cref="Radius"/> and added back to the picture times
/// <see cref="Strength"/>. Add it to <see cref="CameraEntity.Effects"/>.
/// </summary>
/// <remarks>
/// <para><b>Bright pass.</b> A pixel's brightness is its brightest channel, so a saturated light (pure red) glows as
/// much as a white one. What passes is the pixel's colour scaled by how far that channel is above the threshold, from
/// nothing at the threshold to the whole colour at 1. A threshold of 1 or more lets nothing through.</para>
/// <para><b>Blur.</b> The bright part is blurred at half the camera's rectangle's size (a quarter or an eighth for large
/// radii), by a gaussian cut off at <see cref="Radius"/>; the cost per pixel is bounded whatever the radius. Near the
/// edge of the camera's rectangle the blur repeats the edge pixel: nothing outside the rectangle (another camera's
/// part of the target) is read.</para>
/// <para><b>Adding.</b> The sum is clamped at 1 by the 8-bit picture. The picture's alpha does not change.</para>
/// <para>With <see cref="Strength"/> 0, <see cref="Radius"/> 0 or <see cref="Threshold"/> 1 or more the effect draws
/// nothing: the picture stays exactly as it was, at no cost.</para>
/// </remarks>
public sealed class Glow : Effect
{
    readonly EffectShader _shrink, _blur, _add;
    float _threshold = 0.8f, _strength = 1, _radius = 8;

    /// <summary>A glow with threshold 0.8, strength 1 and radius 8.</summary>
    public Glow()
    {
        _shrink = CreateShader(SeparableBlur.ShrinkText);
        _blur = CreateShader(SeparableBlur.BlurText);
        _add = CreateShader("""
            uniform float uStrength;
            vec4 effect(vec2 uv)
            {
                vec4 c = picture(uv);
                return vec4(c.rgb + uStrength * scratch(uTexture2, uv).rgb, c.a);
            }
            """);
    }

    /// <summary>How bright, 0..1 by the brightest channel, a pixel must be to glow; 0.8 by default. 0 makes everything
    /// glow; 1 or more nothing.</summary>
    /// <exception cref="ArgumentOutOfRangeException">NaN, negative or infinite.</exception>
    public float Threshold
    {
        get => _threshold;
        set => _threshold = EffectSetting.NotNegative(value, nameof(Threshold));
    }

    /// <summary>How much of the blurred bright part is added; 1 by default, 0 for none. Larger values are allowed.</summary>
    /// <exception cref="ArgumentOutOfRangeException">NaN, negative or infinite.</exception>
    public float Strength
    {
        get => _strength;
        set => _strength = EffectSetting.NotNegative(value, nameof(Strength));
    }

    /// <summary>How far the glow reaches, in pixels of a 480-pixel-high picture (scaled by the height of the camera's
    /// target over 480, so it looks the same size at any resolution); 8 by default. Clamped to 0..64; 0 for none.</summary>
    /// <exception cref="ArgumentOutOfRangeException">NaN or negative.</exception>
    public float Radius
    {
        get => _radius;
        set => _radius = EffectSetting.Radius(value, nameof(Radius));
    }

    /// <inheritdoc/>
    protected override void Apply(EffectPass pass)
    {
        if (_strength == 0 || _radius == 0 || _threshold >= 1) return;
        var plan = SeparableBlur.Plan.For(SeparableBlur.Pixels(_radius, pass.Picture.Height), smallestDivisor: 2);
        if (SeparableBlur.Run(pass, _shrink, _blur, plan, _threshold) is not { } blurred) return;
        _add.Set("uStrength", _strength);
        pass.Draw(_add, blurred);
    }
}
