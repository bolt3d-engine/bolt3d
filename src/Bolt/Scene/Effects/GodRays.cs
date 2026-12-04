using System.Numerics;

namespace Bolt.Scene;

/// <summary>
/// A camera effect that draws light streaming from a light through gaps to the sky (crepuscular rays): the sky seen
/// in the picture is smeared away from the light's place, so it streaks past the edges of what stands in front of it.
/// Add it to <see cref="CameraEntity.Effects"/> and give it a <see cref="Light"/>.
/// </summary>
/// <remarks>
/// <para><b>The light's place.</b> For a point or spot light, where its position is drawn by the camera; for a
/// directional light, the point at infinity against the direction it shines (where its sun would be). The light's
/// current position and direction are used (not tweened by <see cref="World.Render"/>'s tween).</para>
/// <para><b>Sources.</b> Only the sky is a source: pixels where the camera drew nothing (depth at its far distance,
/// which includes a sky box drawn first with <see cref="Entity.Order"/> above 0, as those are drawn without depth),
/// each as bright as its colour, <c>s(p)</c>.</para>
/// <para><b>The formula.</b> For a pixel <c>u</c> at <c>d</c> pixels from the light's place <c>L</c>, with reach
/// <c>R</c> = <see cref="Length"/> times the camera's rectangle's diagonal in pixels: 32 samples
/// <c>p_k = u + k (min(d, R) / 32)</c> towards <c>L</c> (<c>k</c> = 0 at the pixel, 31 nearest the light), weighing
/// <c>w_k = 0.95^(31 - k)</c> (the light's side weighs most) when <c>p_k</c> is inside the camera's rectangle and 0
/// outside it (nothing beyond the rectangle's edge is read or repeated). The rays are
/// <c>rays(u) = sum(w_k s(p_k)) / sum(w_k)</c> (0 when no sample is inside), and the picture becomes
/// <c>picture(u) + Strength * fade * max(0, 1 - d / R) * rays(u)</c>. So a pixel is brightened only by sky lying
/// between it and the light's place (the streaks go away from the light, never towards it), less the farther it is
/// from the light's place, and pixels <c>R</c> or more from it are exactly unchanged. The samples are taken at half
/// the camera's rectangle's size; the sum is clamped at 1 by the 8-bit picture.</para>
/// <para><b>Off the picture.</b> A light whose place is in front of the camera but off its rectangle still sends rays
/// from the sky inside the rectangle; <c>fade</c> goes linearly from 1, with the place on the rectangle's edge, to 0
/// with the place one rectangle diagonal outside it (1 when the place is on the rectangle).</para>
/// <para><b>Nothing is drawn</b> (the picture stays exactly as it was, at no cost) when <see cref="Light"/> is null, when
/// the light or an ancestor is hidden (<see cref="Entity.IsVisible"/>), when it belongs to another world than the
/// camera, when its place is behind the camera (or, for a directional light, the camera is orthographic: it has no
/// point at infinity), when the place is a diagonal or more off the rectangle, and when <see cref="Strength"/> or
/// <see cref="Length"/> is 0. The picture's alpha does not change. Nothing outside the camera's rectangle is read.</para>
/// </remarks>
public sealed class GodRays : Effect
{
    /// <summary>The samples each pixel takes on its way towards the light.</summary>
    const int Samples = 32;

    /// <summary>How much each sample weighs less than the next one towards the light.</summary>
    const string Decay = "0.95";

    readonly EffectShader _sources, _march, _add;
    LightEntity? _light;
    float _strength = 0.5f, _length = 0.5f;

    /// <summary>God rays of strength 0.5 and length 0.5, without a light (drawing nothing until one is given).</summary>
    public GodRays()
    {
        // the sky's colour, elsewhere black: the mean of the 2x2 picture pixels under a half-size scratch pixel
        _sources = CreateShader("""
            vec4 effect(vec2 uv)
            {
                vec2 texel = 1.0 / uPictureSize;
                float sky = uDepthRange.y * uDepthScale * 0.999;
                vec3 sum = vec3(0.0);
                for (int y = 0; y < 2; y++)
                    for (int x = 0; x < 2; x++)
                    {
                        vec2 at = uv + (vec2(float(x), float(y)) - 0.5) * texel;
                        if (sceneDepth(at) >= sky) sum += picture(at).rgb;
                    }
                return vec4(sum * 0.25, 1.0);
            }
            """);
        _march = CreateShader($$"""
            uniform vec2 uLight;    // the light's place, uv
            uniform float uReach;   // how far the samples go at most, in pixels

            vec4 effect(vec2 uv)
            {
                vec2 toLight = (uLight - uv) * uPictureSize;   // pixels
                float dist = length(toLight);
                vec2 stride = dist > 0.0 ? toLight / dist * (min(dist, uReach) / {{Samples}}.0) / uPictureSize : vec2(0.0);
                vec3 sum = vec3(0.0);
                float total = 0.0;
                for (int i = 0; i < {{Samples}}; i++)
                {
                    vec2 at = uv + stride * float(i);
                    vec2 r = (at - uViewport.xy) / uViewport.zw;   // 0..1 across the camera's rectangle
                    float inside = step(0.0, r.x) * step(r.x, 1.0) * step(0.0, r.y) * step(r.y, 1.0);
                    float w = inside * pow({{Decay}}, float({{Samples - 1}} - i));
                    sum += w * scratch(uTexture2, at).rgb;
                    total += w;
                }
                return vec4(total > 0.0 ? sum / total : vec3(0.0), 1.0);
            }
            """);
        _add = CreateShader("""
            uniform float uStrength;
            uniform vec2 uLight;    // the light's place, uv
            uniform float uReach;   // pixels: no rays from here on
            vec4 effect(vec2 uv)
            {
                vec4 c = picture(uv);
                float near = max(0.0, 1.0 - length((uLight - uv) * uPictureSize) / uReach);
                return vec4(c.rgb + uStrength * near * scratch(uTexture2, uv).rgb, c.a);
            }
            """);
    }

    /// <summary>The light the rays come from, or null for none (nothing drawn); null by default. A light of any world
    /// may be given, but it draws rays only on cameras of its own world. When the light is freed this becomes null.</summary>
    /// <exception cref="ObjectDisposedException">The light given was freed, or this effect was disposed.</exception>
    public LightEntity? Light
    {
        get => _light;
        set
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            value?.ThrowIfFreed();
            if (ReferenceEquals(value, _light)) return;
            if (_light is not null) _light.World.EntityFreeing -= Forget;
            if (value is not null) value.World.EntityFreeing += Forget;
            _light = value;
        }
    }

    /// <summary>How much of the sky's light the rays add; 0.5 by default, 0 for none. Larger values are allowed.</summary>
    /// <exception cref="ArgumentOutOfRangeException">NaN, negative or infinite.</exception>
    public float Strength
    {
        get => _strength;
        set => _strength = EffectSetting.NotNegative(value, nameof(Strength));
    }

    /// <summary>How far the rays reach, as a fraction of the camera's rectangle's diagonal; 0.5 by default. Clamped to
    /// 0..1; 0 for none.</summary>
    /// <exception cref="ArgumentOutOfRangeException">NaN or negative.</exception>
    public float Length
    {
        get => _length;
        set => _length = EffectSetting.Fraction(value, nameof(Length));
    }

    /// <summary>Lets go of the light when it is freed (alone, with an ancestor, or by clearing its world).</summary>
    void Forget(Entity freed)
    {
        if (!ReferenceEquals(freed, _light)) return;
        freed.World.EntityFreeing -= Forget;
        _light = null;
    }

    /// <inheritdoc/>
    protected override void Apply(EffectPass pass)
    {
        if (_light is not { IsFreed: false } light || _strength == 0 || _length == 0) return;
        if (light.World != pass.Camera.World || !light.IsVisible) return;
        bool inFront;
        var place = light.Kind == LightKind.Directional
            ? pass.ProjectDirection(-Entity.TFormVector(Vector3.UnitZ, light, null), out inFront)
            : pass.Project(light.GetPosition(global: true), out inFront);
        if (!inFront || !float.IsFinite(place.X) || !float.IsFinite(place.Y)) return;

        // the camera's rectangle in uv, and how far outside it the place is, in pixels
        var area = pass.Area;
        float width = pass.Picture.Width, height = pass.Picture.Height;
        var top = pass.Picture.IsBottomUp ? height - area.Y - area.Height : area.Y;   // rows as uv counts them
        float x = place.X * width, y = place.Y * height;
        var dx = Math.Max(0, Math.Max(area.X - x, x - (area.X + area.Width)));
        var dy = Math.Max(0, Math.Max(top - y, y - (top + area.Height)));
        var diagonal = MathF.Sqrt(area.Width * area.Width + area.Height * area.Height);
        var fade = 1 - MathF.Sqrt(dx * dx + dy * dy) / diagonal;
        if (!(fade > 0)) return;

        RenderTarget sources = pass.Scratch(2), rays = pass.Scratch(2, 1);
        if (!pass.DrawInto(sources, _sources)) return;
        _march.Set("uLight", place);
        _march.Set("uReach", _length * diagonal);
        if (!pass.DrawInto(rays, _march, sources.Texture)) return;
        _add.Set("uStrength", _strength * Math.Min(fade, 1));
        _add.Set("uLight", place);
        _add.Set("uReach", _length * diagonal);
        pass.Draw(_add, rays.Texture);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (_light is not null) _light.World.EntityFreeing -= Forget;
        _light = null;
    }
}
