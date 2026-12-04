using System.Numerics;

namespace Bolt.Scene;

/// <summary>
/// A camera effect that makes the picture waver, as seen through water or heat: each pixel shows the picture a little
/// to one side, by an amount that changes over the picture and with time. Add it to <see cref="CameraEntity.Effects"/>.
/// </summary>
/// <remarks>
/// <para><b>With a texture</b> (<see cref="Texture"/>), its red and green say how far each pixel looks across and
/// down: 128 is no shift, 255 one whole <see cref="Strength"/> to the right (red) or downwards (green), 0 the same to the
/// left or upwards. The texture (its frame 0, the right way up) is stretched once over the camera's rectangle and
/// repeated beyond it, drifting towards the bottom right by a tenth of its size per second times <see cref="Speed"/>
/// (with <see cref="World.Time"/>). It is sampled repeating whatever its own wrap settings say; those are put back after
/// the pass. Freeing the texture (<see cref="WorldTexture.Free"/> on the handle given) makes <see cref="Texture"/> null:
/// the wobble goes back to its own pattern.</para>
/// <para><b>Without one</b>, a pattern of its own made of sines across and down the picture, a few dozen pixels (of a
/// 480-pixel-high picture) long, moving with <see cref="World.Time"/> times <see cref="Speed"/>.</para>
/// <para><see cref="Strength"/> is a fraction of the camera's target's width (across) and height (down), so the
/// wobble looks the same at any resolution. The shifted lookup stays within the camera's rectangle (its edge pixels
/// repeat). The picture's alpha does not change. With <see cref="Strength"/> 0 the effect draws nothing: the picture
/// stays exactly as it was, at no cost.</para>
/// </remarks>
public sealed class Wobble : Effect
{
    readonly EffectShader _shader;
    WorldTexture? _texture;
    float _strength = 0.01f, _speed = 1;

    /// <summary>A wobble of strength 0.01 and speed 1 with its own pattern.</summary>
    public Wobble() => _shader = CreateShader("""
        uniform float uStrength;
        uniform float uHasTexture;   // 1: uTexture2 is the wobble texture
        uniform float uBottomUp;     // 1: that texture is stored bottom-up
        uniform vec2 uScroll;        // the texture's drift, a fraction of its size
        uniform vec2 uPhase;         // the pattern's two phases, radians

        vec2 shiftAt(vec2 uv)
        {
            // where in the camera's rectangle, from its top-left corner (0,0) to its bottom-right (1,1)
            vec2 place = topDown((uv - uViewport.xy) / uViewport.zw);
            if (uHasTexture > 0.5)
            {
                vec2 t = place - uScroll;
                if (uBottomUp > 0.5) t.y = 1.0 - t.y;
                return (floor(texture(uTexture2, t).rg * 255.0 + 0.5) - 128.0) / 127.0;   // 128 is exactly 0
            }
            vec2 p = topDown(uv) * uPictureSize * (480.0 / uPictureSize.y);   // pixels of a 480-high picture
            return vec2(
                0.6 * sin(p.y * 0.105 + uPhase.x) + 0.4 * sin((p.x + p.y) * 0.047 + uPhase.y),
                0.6 * cos(p.x * 0.089 + uPhase.y) + 0.4 * sin((p.x - p.y) * 0.061 + uPhase.x));
        }

        vec4 effect(vec2 uv)
        {
            vec2 d = shiftAt(uv) * uStrength;   // across and down
            vec2 down = topDown(vec2(0.0, 1.0)) - topDown(vec2(0.0, 0.0));   // +1 or -1: which way is down in uv
            vec4 c = picture(uv + vec2(d.x, d.y * down.y));
            return vec4(c.rgb, 1.0);
        }
        """);

    /// <summary>The texture whose red and green shift the picture, or null for the wobble's own pattern; null by
    /// default. Reads null once the handle given was freed.</summary>
    /// <exception cref="ArgumentException">A cube map (<see cref="WorldTexture.IsCube"/>) or a scene texture
    /// (<see cref="WorldTexture.IsSceneTexture"/>).</exception>
    /// <exception cref="ObjectDisposedException">The handle was freed, or the texture is gone, or this effect was
    /// disposed.</exception>
    public WorldTexture? Texture
    {
        get
        {
            if (_texture is { } t && (t.IsFreed || t.IsReleased)) _texture = null;
            return _texture;
        }
        set
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            if (value is not null)
            {
                if (value.IsSceneTexture)
                    throw new ArgumentException("The scene texture cannot shift a wobble: it shows the picture behind the surface being drawn.", nameof(value));
                ObjectDisposedException.ThrowIf(value.IsFreed || value.IsReleased, value);
                if (value.IsCube) throw new ArgumentException("A wobble takes a 2D texture, not a cube map.", nameof(value));
            }
            _texture = value;
        }
    }

    /// <summary>How far the picture is shifted at most, as a fraction of the camera's target's width and height;
    /// 0.01 by default, 0 for none.</summary>
    /// <exception cref="ArgumentOutOfRangeException">NaN, negative or infinite.</exception>
    public float Strength
    {
        get => _strength;
        set => _strength = EffectSetting.NotNegative(value, nameof(Strength));
    }

    /// <summary>How fast the wobble moves: 1 by default; 0 stands still, negative moves the other way.</summary>
    /// <exception cref="ArgumentOutOfRangeException">NaN or infinite.</exception>
    public float Speed
    {
        get => _speed;
        set => _speed = EffectSetting.Finite(value, nameof(Speed));
    }

    /// <inheritdoc/>
    protected override void Apply(EffectPass pass)
    {
        if (_strength == 0) return;
        double time = pass.Time * (double)_speed;
        var frame = Texture?.GetFrame();   // null: no texture, or one made without a graphics device
        _shader.Set("uStrength", _strength);
        _shader.Set("uHasTexture", frame is null ? 0f : 1f);
        _shader.Set("uBottomUp", frame is { IsBottomUp: true } ? 1f : 0f);
        var scroll = (float)Wrap(time * 0.1, 1);
        _shader.Set("uScroll", new Vector2(scroll, scroll));
        _shader.Set("uPhase", new Vector2((float)Wrap(time * 2.0, 2 * Math.PI), (float)Wrap(time * 1.3, 2 * Math.PI)));
        if (frame is null)
        {
            pass.Draw(_shader);
            return;
        }
        var (u, v) = (frame.WrapU, frame.WrapV);
        try
        {
            if (u != TextureWrap.Repeat) frame.WrapU = TextureWrap.Repeat;
            if (v != TextureWrap.Repeat) frame.WrapV = TextureWrap.Repeat;
            pass.Draw(_shader, frame);
        }
        finally
        {
            if (frame.WrapU != u) frame.WrapU = u;
            if (frame.WrapV != v) frame.WrapV = v;
        }
    }

    /// <summary><paramref name="value"/> modulo <paramref name="period"/>, 0..period: large times keep their precision
    /// on the GPU.</summary>
    static double Wrap(double value, double period)
    {
        var r = value % period;
        return r < 0 ? r + period : r;
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing) => _texture = null;
}
