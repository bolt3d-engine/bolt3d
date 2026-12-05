using System.Numerics;

namespace Bolt.Scene;

/// <summary>
/// The gaussian blur the engine's own camera effects share (<see cref="Glow"/>, <see cref="Blur"/>, and the depth of
/// field to come): the camera's rectangle of the picture is shrunk into a scratch target, blurred across into a second
/// one and down back into the first, which then holds the blurred picture for the effect's last pass to read with
/// <c>scratch(uTexture2, uv)</c>.
/// </summary>
/// <remarks>
/// <para>The cost is bounded whatever the radius: at most <see cref="MaxTaps"/> taps to each side per pass. A radius
/// that would need more is blurred at a smaller size (half, a quarter, an eighth of the rectangle); beyond what an
/// eighth can hold in <see cref="MaxTaps"/> taps, the taps are spread further apart.</para>
/// <para>The kernel is a gaussian with a sigma of half the radius, cut off at the radius. The picture is read through
/// <c>picture(uv)</c>, which clamps to the camera's rectangle: near its edge the taps repeat the edge pixel, so light
/// from other cameras' parts of the target never bleeds in.</para>
/// <para>An effect makes the two shaders from <see cref="ShrinkText"/> and <see cref="BlurText"/> with
/// <see cref="Effect"/>'s <c>CreateShader</c> (shaders belong to an effect) and calls <see cref="Run"/>.</para>
/// </remarks>
internal static class SeparableBlur
{
    /// <summary>The most taps a blur pass takes to each side of a pixel (it takes 2 * MaxTaps + 1 in all).</summary>
    public const int MaxTaps = 16;

    /// <summary>How many picture pixels a radius of the effects' settings is: radii are given in pixels of a
    /// 480-pixel-high picture and scale with the height of the picture (the camera's whole target), so a blur looks the
    /// same size on screen at any resolution.</summary>
    public static float Pixels(float radius, int pictureHeight) => radius * pictureHeight / 480f;

    /// <summary>
    /// The shader that fills the first scratch target: each of its pixels is the mean of the
    /// <c>uDivisor</c> x <c>uDivisor</c> picture pixels under it, each first passed through the bright pass when
    /// <c>uThreshold</c> is 0 or more (what a pixel has above the threshold, by its brightest channel: a pixel at the
    /// threshold gives nothing, a channel of 1 gives itself; a threshold of 1 or more lets nothing through).
    /// </summary>
    public const string ShrinkText = """
        uniform int uDivisor;
        uniform float uThreshold;

        vec3 brightPart(vec3 c)
        {
            if (uThreshold < 0.0) return c;
            if (uThreshold >= 1.0) return vec3(0.0);
            float m = max(c.r, max(c.g, c.b));
            return c * clamp((m - uThreshold) / (1.0 - uThreshold), 0.0, 1.0);
        }

        vec4 effect(vec2 uv)
        {
            vec2 texel = 1.0 / uPictureSize;
            vec2 first = uv - vec2(float(uDivisor - 1) * 0.5) * texel;
            vec3 sum = vec3(0.0);
            for (int y = 0; y < 8; y++)
            {
                if (y >= uDivisor) break;
                for (int x = 0; x < 8; x++)
                {
                    if (x >= uDivisor) break;
                    sum += brightPart(picture(first + vec2(float(x), float(y)) * texel).rgb);
                }
            }
            return vec4(sum / float(uDivisor * uDivisor), 1.0);
        }
        """;

    /// <summary>One direction of the blur (<c>uDirection</c> (1,0) or (0,1)) over the scratch target given as
    /// <c>uTexture2</c>: <c>uTaps</c> taps to each side, <c>uStep</c> scratch pixels apart, weighted by a gaussian of
    /// <c>uSigma</c> scratch pixels.</summary>
    public static readonly string BlurText = $$"""
        uniform vec2 uDirection;
        uniform int uTaps;
        uniform float uStep;
        uniform float uSigma;

        vec4 effect(vec2 uv)
        {
            vec2 stride = scratchTexel(uTexture2) * uDirection * uStep;
            vec4 sum = scratch(uTexture2, uv);
            float total = 1.0;
            for (int i = 1; i <= {{MaxTaps}}; i++)
            {
                if (i > uTaps) break;
                float d = float(i) * uStep / uSigma;
                float w = exp(-0.5 * d * d);
                sum += w * (scratch(uTexture2, uv + stride * float(i)) + scratch(uTexture2, uv - stride * float(i)));
                total += 2.0 * w;
            }
            return sum / total;
        }
        """;

    /// <summary>How a blur of a radius is done: at which fraction of the rectangle's size, with how many taps to each
    /// side, how far apart and with which sigma (the last two in scratch pixels).</summary>
    public readonly record struct Plan(int Divisor, int Taps, float Step, float Sigma)
    {
        /// <summary>The plan for a radius of <paramref name="pixels"/> picture pixels, at
        /// <paramref name="smallestDivisor"/> (1 or 2) or smaller.</summary>
        public static Plan For(float pixels, int smallestDivisor)
        {
            var divisor = smallestDivisor;
            while (pixels / divisor > MaxTaps && divisor < 8) divisor *= 2;
            var radius = pixels / divisor;   // in scratch pixels
            var sigma = Math.Max(radius / 2, 1e-3f);
            return radius <= MaxTaps
                ? new Plan(divisor, Math.Max(1, (int)MathF.Ceiling(radius)), 1, sigma)
                : new Plan(divisor, MaxTaps, radius / MaxTaps, sigma);
        }
    }

    /// <summary>
    /// Blurs the camera's rectangle of the picture as <paramref name="plan"/> says, through <paramref name="shrink"/>
    /// (made from <see cref="ShrinkText"/>; <paramref name="threshold"/> is its bright pass, negative for none) and
    /// <paramref name="blur"/> (from <see cref="BlurText"/>). Returns the scratch texture holding the result, valid
    /// until the effect's <c>Apply</c> returns, or null when a shader did not compile (nothing to add then).
    /// </summary>
    public static Texture? Run(EffectPass pass, EffectShader shrink, EffectShader blur, Plan plan, float threshold)
    {
        RenderTarget a = pass.Scratch(plan.Divisor), b = pass.Scratch(plan.Divisor, 1);
        shrink.Set("uDivisor", plan.Divisor);
        shrink.Set("uThreshold", threshold);
        if (!pass.DrawInto(a, shrink)) return null;
        blur.Set("uTaps", plan.Taps);
        blur.Set("uStep", plan.Step);
        blur.Set("uSigma", plan.Sigma);
        blur.Set("uDirection", Vector2.UnitX);
        if (!pass.DrawInto(b, blur, a.Texture)) return null;
        blur.Set("uDirection", Vector2.UnitY);
        if (!pass.DrawInto(a, blur, b.Texture)) return null;
        return a.Texture;
    }
}
