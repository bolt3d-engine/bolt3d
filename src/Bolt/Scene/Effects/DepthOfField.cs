using System.Numerics;

namespace Bolt.Scene;

/// <summary>
/// A camera effect that blurs what is out of focus: everything within <see cref="Range"/> of the distance
/// <see cref="Focus"/> stays sharp, and beyond it the blur rises to <see cref="Radius"/>. Add it to
/// <see cref="CameraEntity.Effects"/>.
/// </summary>
/// <remarks>
/// <para><b>How much blur.</b> For a pixel whose distance from the camera (along its view direction, in world units)
/// is <c>z</c>, the amount is <c>clamp((|z - Focus| - Range) / ramp, 0, 1)</c> with <c>ramp = max(Range, Focus / 10)</c>:
/// none within <see cref="Range"/> of <see cref="Focus"/>, all of it from twice <see cref="Range"/> away on (when
/// <see cref="Range"/> is less than a tenth of <see cref="Focus"/>, over a tenth of <see cref="Focus"/> beyond the sharp
/// zone instead, so that a <see cref="Range"/> of 0 still ramps), in front of the focus as behind it. Where the camera
/// drew nothing (the sky: the far distance) everything counts as infinitely far, so fully blurred.</para>
/// <para><b>How.</b> One copy of the camera's rectangle is blurred at half size or smaller by a gaussian of
/// <see cref="Radius"/> (as <see cref="Blur"/>, bounded cost), and each pixel is the sharp picture mixed with that copy
/// by its amount. Only the pixels that are themselves out of focus go into the blurred copy (each weighted by its
/// amount), so an object in focus does not spread its colour as a halo over the blurred background around it.</para>
/// <para><b>What remains.</b> A pixel between sharp and fully blurred is a mix of the two, not a smaller blur. An
/// object out of focus in front of one in focus keeps a hard outline (its blur does not spread over the sharp object).
/// A small out-of-focus patch surrounded by things in focus (less than about an eighth of the blur's area) stays partly
/// sharp. The 8-bit copy rounds a little in the blurred parts. Near the edge of the camera's rectangle the blur repeats
/// the edge pixel: nothing outside the rectangle is read.</para>
/// <para>The picture's alpha does not change. With <see cref="Radius"/> 0 the effect draws nothing: the picture stays
/// exactly as it was, at no cost. Pixels fully in focus are exactly as they were.</para>
/// </remarks>
public sealed class DepthOfField : Effect
{
    /// <summary>GLSL shared by the passes: how out of focus the picture is at <c>uv</c>, 0..1.</summary>
    const string Amount = """
        uniform vec3 uFocus;   // focus, range, ramp

        float blurAmount(vec2 uv)
        {
            float z = sceneDepth(uv);
            if (z >= uDepthRange.y * uDepthScale * 0.999) return 1.0;
            return clamp((abs(z - uFocus.x) - uFocus.y) / uFocus.z, 0.0, 1.0);
        }

        """;

    readonly EffectShader _shrink, _blur, _mix;
    float _focus = 10, _range = 5, _radius = 6;

    /// <summary>A depth of field with focus 10, range 5 and radius 6.</summary>
    public DepthOfField()
    {
        // the mean of the uDivisor x uDivisor pixels under a scratch pixel, each weighted by its amount: rgb times the
        // weight in rgb, the weight in alpha (the blur keeps both; the last pass divides)
        _shrink = CreateShader(Amount + """
            uniform int uDivisor;

            vec4 effect(vec2 uv)
            {
                vec2 texel = 1.0 / uPictureSize;
                vec2 first = uv - vec2(float(uDivisor - 1) * 0.5) * texel;
                vec4 sum = vec4(0.0);
                for (int y = 0; y < 8; y++)
                {
                    if (y >= uDivisor) break;
                    for (int x = 0; x < 8; x++)
                    {
                        if (x >= uDivisor) break;
                        vec2 at = first + vec2(float(x), float(y)) * texel;
                        float w = blurAmount(at);
                        sum += vec4(picture(at).rgb * w, w);
                    }
                }
                return sum / float(uDivisor * uDivisor);
            }
            """);
        _blur = CreateShader(SeparableBlur.BlurText);
        _mix = CreateShader(Amount + """
            vec4 effect(vec2 uv)
            {
                vec4 c = picture(uv);
                vec4 s = scratch(uTexture2, uv);
                // where little of the blur's area is out of focus the 8-bit copy is too coarse: fade to sharp
                float f = blurAmount(uv) * clamp(s.a * 8.0, 0.0, 1.0);
                if (f <= 0.0) return c;
                return vec4(mix(c.rgb, s.rgb / s.a, f), c.a);
            }
            """);
    }

    /// <summary>The distance in focus, in world units along the camera's view direction; 10 by default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">NaN, 0 or less, or infinite.</exception>
    public float Focus
    {
        get => _focus;
        set => _focus = EffectSetting.Positive(value, nameof(Focus));
    }

    /// <summary>How far in front of and behind <see cref="Focus"/> everything stays sharp, in world units; 5 by default.
    /// The blur is full at twice this distance from the focus (see the remarks of <see cref="DepthOfField"/>).</summary>
    /// <exception cref="ArgumentOutOfRangeException">NaN, negative or infinite.</exception>
    public float Range
    {
        get => _range;
        set => _range = EffectSetting.NotNegative(value, nameof(Range));
    }

    /// <summary>How far the full blur reaches, in pixels of a 480-pixel-high picture (scaled by the height of the
    /// camera's target over 480); 6 by default. Clamped to 0..64; 0 for none.</summary>
    /// <exception cref="ArgumentOutOfRangeException">NaN or negative.</exception>
    public float Radius
    {
        get => _radius;
        set => _radius = EffectSetting.Radius(value, nameof(Radius));
    }

    /// <inheritdoc/>
    protected override void Apply(EffectPass pass)
    {
        if (_radius == 0) return;
        var focus = new Vector3(_focus, _range, Math.Max(_range, _focus / 10));
        _shrink.Set("uFocus", focus);
        _mix.Set("uFocus", focus);
        var plan = SeparableBlur.Plan.For(SeparableBlur.Pixels(_radius, pass.Picture.Height), smallestDivisor: 2);
        if (SeparableBlur.Run(pass, _shrink, _blur, plan, threshold: -1) is { } blurred) pass.Draw(_mix, blurred);
    }
}
