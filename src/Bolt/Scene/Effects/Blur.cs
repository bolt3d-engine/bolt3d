namespace Bolt.Scene;

/// <summary>
/// A camera effect that blurs the picture by a gaussian of <see cref="Radius"/>. Add it to
/// <see cref="CameraEntity.Effects"/>.
/// </summary>
/// <remarks>
/// <para>The blur is separable (across, then down) and its cost per pixel is bounded whatever the radius: up to 16
/// pixels it is done at full size, beyond at half, a quarter or an eighth of the camera's rectangle's size. The kernel
/// is a gaussian with a sigma of half the radius, cut off at the radius: a hard edge becomes a ramp about 1.3 radii
/// wide (10% to 90%).</para>
/// <para>Near the edge of the camera's rectangle the blur repeats the edge pixel: nothing outside the rectangle
/// (another camera's part of the target) is read. The picture's alpha does not change. With <see cref="Radius"/> 0 the
/// effect draws nothing: the picture stays exactly as it was, at no cost.</para>
/// </remarks>
public sealed class Blur : Effect
{
    readonly EffectShader _shrink, _blur, _back;
    float _radius = 4;

    /// <summary>A blur of radius 4.</summary>
    public Blur()
    {
        _shrink = CreateShader(SeparableBlur.ShrinkText);
        _blur = CreateShader(SeparableBlur.BlurText);
        _back = CreateShader("vec4 effect(vec2 uv) { return vec4(scratch(uTexture2, uv).rgb, 1.0); }");
    }

    /// <summary>How far the blur reaches, in pixels of a 480-pixel-high picture (scaled by the height of the camera's
    /// target over 480, so it looks the same at any resolution); 4 by default. Clamped to 0..64; 0 for none.</summary>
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
        var plan = SeparableBlur.Plan.For(SeparableBlur.Pixels(_radius, pass.Picture.Height), smallestDivisor: 1);
        if (SeparableBlur.Run(pass, _shrink, _blur, plan, threshold: -1) is { } blurred) pass.Draw(_back, blurred);
    }
}
