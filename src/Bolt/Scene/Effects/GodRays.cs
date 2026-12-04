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
/// <para><b>Sources.</b> Only the sky is a source: pixels where the camera drew nothing (at its far distance), each as
/// bright as its colour. From each pixel, 32 samples of those sources are taken on the way towards the light's place,
/// over <see cref="Length"/> of the camera's rectangle's diagonal (or up to the place, if that is nearer), the nearer
/// ones weighing more (linearly, down to nothing at the far end); their weighted mean times <see cref="Strength"/> is
/// added to the picture. So a pixel is brightened only by sky lying between it and the light's place: the streaks go
/// away from the light, never towards it. The work is done at half the camera's rectangle's size; the sum is clamped at
/// 1 by the 8-bit picture.</para>
/// <para><b>Off the picture.</b> A light whose place is in front of the camera but off its rectangle still sends rays
/// in from that side (samples beyond the rectangle repeat its edge pixels); their strength fades linearly from full,
/// with the place on the rectangle's edge, to nothing with the place one rectangle diagonal outside it.</para>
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
                    float w = 1.0 - float(i) / {{Samples}}.0;
                    sum += w * scratch(uTexture2, uv + stride * float(i)).rgb;
                    total += w;
                }
                return vec4(sum / total, 1.0);
            }
            """);
        _add = CreateShader("""
            uniform float uStrength;
            vec4 effect(vec2 uv)
            {
                vec4 c = picture(uv);
                return vec4(c.rgb + uStrength * scratch(uTexture2, uv).rgb, c.a);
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
        pass.Draw(_add, rays.Texture);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (_light is not null) _light.World.EntityFreeing -= Forget;
        _light = null;
    }
}
