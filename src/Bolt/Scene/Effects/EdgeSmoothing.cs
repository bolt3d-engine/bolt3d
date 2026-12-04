namespace Bolt.Scene;

/// <summary>
/// A camera effect that smooths jagged edges in the picture (FXAA): it finds steps in brightness and blends across
/// them along the edge they belong to. It has no settings. Add it to <see cref="CameraEntity.Effects"/>, usually last.
/// </summary>
/// <remarks>
/// <para>When to use which: <see cref="World.Antialias"/> (multisampling) smooths the edges of geometry while it is
/// drawn, and is the better choice for them; edge smoothing works on the finished picture, so it also smooths edges
/// that multisampling cannot see: those of cut-out (masked) textures and those made by other effects. It may soften
/// fine detail and text a little.</para>
/// <para>The algorithm is the widely published FXAA 3.11 "quality" one in a compact form: brightness is the luma of the
/// colour (0.299 r + 0.587 g + 0.114 b); a pixel whose neighbourhood varies by less than 1/8 of its brightest luma (and
/// at least 1/32) is left exactly as it was, so flat areas are untouched; otherwise the edge is followed up to 12 steps
/// to each side and the pixel is blended with its neighbour across the edge by how far it is from the edge's end, or by
/// the sub-pixel estimate (strength 0.75), whichever is more. It reads the picture through <c>picture(uv)</c>: nothing
/// outside the camera's rectangle. The picture's alpha does not change.</para>
/// </remarks>
public sealed class EdgeSmoothing : Effect
{
    readonly EffectShader _shader;

    /// <summary>An edge smoothing effect.</summary>
    public EdgeSmoothing() => _shader = CreateShader("""
        const float EdgeThresholdMin = 0.0312;
        const float EdgeThreshold = 0.125;
        const float SubpixelQuality = 0.75;
        const int Steps = 12;
        const float StepSize[12] = float[12](1.0, 1.0, 1.0, 1.0, 1.0, 1.5, 2.0, 2.0, 2.0, 2.0, 4.0, 8.0);

        float lumaAt(vec2 uv) { return dot(picture(uv).rgb, vec3(0.299, 0.587, 0.114)); }

        vec4 effect(vec2 uv)
        {
            vec2 texel = 1.0 / uPictureSize;
            vec4 center = picture(uv);
            float lumaM = dot(center.rgb, vec3(0.299, 0.587, 0.114));
            float lumaS = lumaAt(uv + vec2(0.0, -texel.y));
            float lumaN = lumaAt(uv + vec2(0.0, texel.y));
            float lumaW = lumaAt(uv + vec2(-texel.x, 0.0));
            float lumaE = lumaAt(uv + vec2(texel.x, 0.0));
            float lumaMin = min(lumaM, min(min(lumaS, lumaN), min(lumaW, lumaE)));
            float lumaMax = max(lumaM, max(max(lumaS, lumaN), max(lumaW, lumaE)));
            float range = lumaMax - lumaMin;
            if (range < max(EdgeThresholdMin, lumaMax * EdgeThreshold)) return center;

            float lumaSW = lumaAt(uv + vec2(-texel.x, -texel.y));
            float lumaNE = lumaAt(uv + vec2(texel.x, texel.y));
            float lumaNW = lumaAt(uv + vec2(-texel.x, texel.y));
            float lumaSE = lumaAt(uv + vec2(texel.x, -texel.y));
            float lumaSN = lumaS + lumaN;
            float lumaWE = lumaW + lumaE;
            float cornersW = lumaSW + lumaNW;
            float cornersS = lumaSW + lumaSE;
            float cornersE = lumaSE + lumaNE;
            float cornersN = lumaNE + lumaNW;
            float edgeHorizontal = abs(-2.0 * lumaW + cornersW) + abs(-2.0 * lumaM + lumaSN) * 2.0 + abs(-2.0 * lumaE + cornersE);
            float edgeVertical = abs(-2.0 * lumaN + cornersN) + abs(-2.0 * lumaM + lumaWE) * 2.0 + abs(-2.0 * lumaS + cornersS);
            bool horizontal = edgeHorizontal >= edgeVertical;

            // the side of the pixel the edge is on
            float luma1 = horizontal ? lumaS : lumaW;
            float luma2 = horizontal ? lumaN : lumaE;
            float gradient1 = luma1 - lumaM;
            float gradient2 = luma2 - lumaM;
            bool steepest1 = abs(gradient1) >= abs(gradient2);
            float gradientScaled = 0.25 * max(abs(gradient1), abs(gradient2));
            float stepLength = horizontal ? texel.y : texel.x;
            float lumaLocal;
            if (steepest1)
            {
                stepLength = -stepLength;
                lumaLocal = 0.5 * (luma1 + lumaM);
            }
            else
            {
                lumaLocal = 0.5 * (luma2 + lumaM);
            }

            // follow the edge both ways until its luma changes
            vec2 onEdge = uv;
            if (horizontal) onEdge.y += stepLength * 0.5; else onEdge.x += stepLength * 0.5;
            vec2 along = horizontal ? vec2(texel.x, 0.0) : vec2(0.0, texel.y);
            vec2 uv1 = onEdge - along;
            vec2 uv2 = onEdge + along;
            float end1 = lumaAt(uv1) - lumaLocal;
            float end2 = lumaAt(uv2) - lumaLocal;
            bool reached1 = abs(end1) >= gradientScaled;
            bool reached2 = abs(end2) >= gradientScaled;
            if (!reached1) uv1 -= along;
            if (!reached2) uv2 += along;
            for (int i = 2; i < Steps; i++)
            {
                if (reached1 && reached2) break;
                if (!reached1) end1 = lumaAt(uv1) - lumaLocal;
                if (!reached2) end2 = lumaAt(uv2) - lumaLocal;
                reached1 = abs(end1) >= gradientScaled;
                reached2 = abs(end2) >= gradientScaled;
                if (!reached1) uv1 -= along * StepSize[i];
                if (!reached2) uv2 += along * StepSize[i];
            }

            float distance1 = horizontal ? uv.x - uv1.x : uv.y - uv1.y;
            float distance2 = horizontal ? uv2.x - uv.x : uv2.y - uv.y;
            bool nearer1 = distance1 < distance2;
            float distanceToEnd = min(distance1, distance2);
            float edgeLength = distance1 + distance2;
            float pixelOffset = 0.5 - distanceToEnd / edgeLength;
            bool centerDarker = lumaM < lumaLocal;
            bool rightWay = ((nearer1 ? end1 : end2) < 0.0) != centerDarker;
            float offset = rightWay ? pixelOffset : 0.0;

            // sub-pixel aliasing: a pixel unlike its whole neighbourhood
            float lumaMean = (2.0 * (lumaSN + lumaWE) + cornersW + cornersE) / 12.0;
            float subpixel1 = clamp(abs(lumaMean - lumaM) / range, 0.0, 1.0);
            float subpixel2 = (-2.0 * subpixel1 + 3.0) * subpixel1 * subpixel1;
            offset = max(offset, subpixel2 * subpixel2 * SubpixelQuality);

            vec2 at = uv;
            if (horizontal) at.y += offset * stepLength; else at.x += offset * stepLength;
            return vec4(picture(at).rgb, center.a);
        }
        """);

    /// <inheritdoc/>
    protected override void Apply(EffectPass pass) => pass.Draw(_shader);
}
