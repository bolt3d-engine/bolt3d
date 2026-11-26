using System.Numerics;

namespace Bolt.World;

/// <summary>
/// A set of surface properties, as Blitz3D's brush (blitz3d/brush.cpp): colour, alpha, shininess, blend mode,
/// effects and up to <see cref="MaxTextures"/> texture layers. Surfaces and models keep their own copy of a brush
/// given to them, so changing a brush afterwards does not change what it was applied to.
/// </summary>
/// <remarks>A brush holds a reference to each of its textures (see <see cref="WorldTexture"/>); call
/// <see cref="Free"/> when done with it so the textures can be released. Every member of a freed brush throws
/// <see cref="ObjectDisposedException"/> except <see cref="IsFreed"/>.</remarks>
public sealed class Brush
{
    /// <summary>The number of texture layers.</summary>
    public const int MaxTextures = Material.MaxLayers;

    /// <summary>The effect bit Blitz3D sets internally for alpha testing (gxScene::FX_ALPHATEST): in
    /// <see cref="EffectiveEffects"/> when layer 0 holds a masked texture. Not one of <see cref="MaterialEffects"/>'s
    /// switches; the renderer derives alpha testing from the masked layer itself.</summary>
    internal const MaterialEffects AlphaTestEffect = (MaterialEffects)0x2000;

    /// <summary>Blitz3D's <c>ctof</c>: colour 0..255 to 0..1.</summary>
    internal const float ColorScale = 1.0f / 255.0f;

    readonly WorldTexture?[] _textures = new WorldTexture?[MaxTextures];
    readonly int[] _frames = new int[MaxTextures];
    bool _freed;

    /// <summary>A white, opaque brush: colour (1,1,1), alpha 1, shininess 0, blend 0, effects 0, no textures.</summary>
    public Brush()
    {
    }

    /// <summary>A brush with colour <paramref name="color"/> (its alpha is ignored; see <see cref="SetColor"/>).</summary>
    public Brush(Color color) => SetColor(color);

    /// <summary>The colour, each channel nominally 0..1 (not clamped).</summary>
    public Vector3 Color
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    } = Vector3.One;

    /// <summary>Sets <see cref="Color"/> from an 8-bit colour (alpha ignored; each channel times 1/255, as Blitz3D's
    /// <c>BrushColor</c>). Set <see cref="Color"/> itself for values outside 0..1.</summary>
    public void SetColor(Color color) => Color = ToVector(color);

    /// <summary>An 8-bit colour as 0..1 channels, each times 1/255 in single precision as Blitz3D's <c>ctof</c>
    /// (alpha ignored).</summary>
    internal static Vector3 ToVector(Color color) =>
        new(color.R * ColorScale, color.G * ColorScale, color.B * ColorScale);

    /// <summary>The alpha, 1 = opaque; below 1 the brush is drawn blended.</summary>
    public float Alpha
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    } = 1;

    /// <summary>The shininess (specular strength), nominally 0..1.</summary>
    public float Shininess
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    }

    /// <summary>The blend mode as set (Blitz3D's <c>BrushBlend</c>/<c>EntityBlend</c>, same numbers):
    /// <see cref="MaterialBlend.Replace"/> (0) is the default, which means alpha blending when the brush is
    /// transparent (see <see cref="EffectiveBlend"/>). Values outside the enum are kept as given.</summary>
    public MaterialBlend Blend
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    }

    /// <summary>The effect flags as set (Blitz3D's <c>BrushFX</c>/<c>EntityFX</c>, same bits; see
    /// <see cref="EffectiveEffects"/>).</summary>
    public MaterialEffects Effects
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    }

    /// <summary>Whether <see cref="Free"/> has been called.</summary>
    public bool IsFreed => _freed;

    /// <summary>Puts <paramref name="texture"/>'s frame <paramref name="frame"/> in layer <paramref name="index"/>
    /// (Blitz3D's <c>BrushTexture</c>). A frame the texture does not have leaves the layer without a picture, as in
    /// Blitz3D, but the texture is still kept.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not 0..7.</exception>
    /// <exception cref="ObjectDisposedException">The texture is gone (<see cref="WorldTexture.IsReleased"/>); a
    /// freed handle of a texture that still lives is accepted.</exception>
    public void SetTexture(WorldTexture texture, int frame = 0, int index = 0)
    {
        ThrowIfFreed();
        ArgumentNullException.ThrowIfNull(texture);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, MaxTextures);
        texture.Data.AddReference();
        var old = _textures[index];
        _textures[index] = texture;
        old?.Data.Release();
        _frames[index] = frame;
    }

    /// <summary>The handle put in layer <paramref name="index"/>, or null. Not a new reference: use
    /// <see cref="WorldTexture.Share"/> to keep it beyond the brush.</summary>
    public WorldTexture? GetTexture(int index = 0)
    {
        ThrowIfFreed();
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, MaxTextures);
        return _textures[index];
    }

    /// <summary>The frame of the texture in layer <paramref name="index"/>.</summary>
    public int GetTextureFrame(int index = 0)
    {
        ThrowIfFreed();
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, MaxTextures);
        return _frames[index];
    }

    /// <summary>The number of layers up to the last one with a picture (brush.cpp <c>max_tex</c>).</summary>
    public int LayerCount
    {
        get
        {
            ThrowIfFreed();
            var n = 0;
            for (var k = 0; k < MaxTextures; k++)
                if (HasPicture(k)) n = k + 1;
            return n;
        }
    }

    bool HasPicture(int k) => _textures[k] is { } t && _frames[k] >= 0 && _frames[k] < t.FrameCount;

    /// <summary>The blend mode used for drawing (brush.cpp <c>getBlend</c>): a blend other than Replace and Alpha as
    /// set; otherwise alpha blending when a texture is transparent (for Alpha: any layer; for Replace: the only
    /// layer), when <see cref="MaterialEffects.VertexAlpha"/> is set or when <see cref="Alpha"/> is below 1; else
    /// <see cref="MaterialBlend.Replace"/>.</summary>
    public MaterialBlend EffectiveBlend
    {
        get
        {
            ThrowIfFreed();
            return BlendOf(Blend, Alpha, Effects, _textures.AsSpan(0, LayerCount));
        }
    }

    /// <summary>The blend mode of a surface drawn with this (surface) brush on an entity with brush
    /// <paramref name="entity"/> whose alpha is <paramref name="entityAlpha"/> (after tween and auto fade): the
    /// <see cref="EffectiveBlend"/> of brush.cpp's combined <c>Brush(a,b)</c>, which multiplies the alphas, takes the
    /// entity's blend when it is not 0, or-s the effects and takes the entity's texture in every layer where it has
    /// a picture.</summary>
    internal MaterialBlend CombinedBlend(Brush entity, float entityAlpha)
    {
        ThrowIfFreed();
        entity.ThrowIfFreed();
        int own = LayerCount, theirs = entity.LayerCount, layers = Math.Max(own, theirs);
        Span<WorldTexture?> textures = new WorldTexture?[layers];
        for (var k = 0; k < layers; k++)
            textures[k] = k < theirs && entity.HasPicture(k) ? entity._textures[k] : k < own ? _textures[k] : null;
        return BlendOf(entity.Blend != MaterialBlend.Replace ? entity.Blend : Blend, Alpha * entityAlpha, Effects | entity.Effects, textures);
    }

    /// <summary>brush.cpp <c>getBlend</c> on the given state; <paramref name="textures"/> holds the layers up to
    /// the last with a picture.</summary>
    static MaterialBlend BlendOf(MaterialBlend blend, float alpha, MaterialEffects effects, ReadOnlySpan<WorldTexture?> textures)
    {
        if (blend != MaterialBlend.Replace)
        {
            if (blend != MaterialBlend.Alpha) return blend;
            foreach (var t in textures)
                if (t is { IsTransparent: true }) return MaterialBlend.Alpha;
        }
        else if (textures.Length == 1 && textures[0] is { IsTransparent: true })
        {
            return MaterialBlend.Alpha;
        }
        return (effects & MaterialEffects.VertexAlpha) != 0 || alpha < 1 ? MaterialBlend.Alpha : MaterialBlend.Replace;
    }

    /// <summary>The effect flags used for drawing: <see cref="Effects"/> with Blitz3D's internal alpha-test bit
    /// (0x2000) set exactly when layer 0 holds a masked texture (brush.cpp <c>getBlend</c>).</summary>
    public MaterialEffects EffectiveEffects
    {
        get
        {
            ThrowIfFreed();
            var masked = _textures[0] is { } t && (t.Flags & WorldTexture.FlagMasked) != 0;
            return masked ? Effects | AlphaTestEffect : Effects & ~AlphaTestEffect;
        }
    }

    /// <summary>An independent copy with the same properties and textures.</summary>
    public Brush Clone()
    {
        ThrowIfFreed();
        var b = new Brush { Color = Color, Alpha = Alpha, Shininess = Shininess, Blend = Blend, Effects = Effects };
        for (var k = 0; k < MaxTextures; k++)
        {
            if (_textures[k] is not { } t) continue;
            t.Data.AddReference();
            b._textures[k] = t;
            b._frames[k] = _frames[k];
        }
        return b;
    }

    /// <summary>Releases the brush's textures (Blitz3D's <c>FreeBrush</c>). Surfaces and models painted with it
    /// keep their own copies.</summary>
    public void Free()
    {
        ThrowIfFreed();
        _freed = true;
        var held = _textures.OfType<WorldTexture>().ToArray();
        Array.Clear(_textures);
        Cleanup.ForEach(held, t => t.Data.Release());
    }

    /// <summary>Whether a surface with this brush is a surface "with" <paramref name="other"/> for
    /// <see cref="Model.FindSurface"/> and mesh merging: Blitz3D compares the whole render state byte by byte
    /// (brush.cpp <c>operator&lt;</c>), i.e. the exact bits of colour, alpha and shininess, the effective blend and
    /// effects, and which texture frame is in each layer.</summary>
    internal bool DrawsLike(Brush other)
    {
        ThrowIfFreed();
        other.ThrowIfFreed();
        if (!SameBits(Color.X, other.Color.X) || !SameBits(Color.Y, other.Color.Y) || !SameBits(Color.Z, other.Color.Z)
            || !SameBits(Shininess, other.Shininess) || !SameBits(Alpha, other.Alpha)
            || EffectiveBlend != other.EffectiveBlend || EffectiveEffects != other.EffectiveEffects)
            return false;
        for (var k = 0; k < MaxTextures; k++)
        {
            bool a = HasPicture(k), b = other.HasPicture(k);
            if (a != b) return false;
            if (a && (!ReferenceEquals(_textures[k]!.Data, other._textures[k]!.Data) || _frames[k] != other._frames[k])) return false;
        }
        return true;
    }

    static bool SameBits(float a, float b) => BitConverter.SingleToInt32Bits(a) == BitConverter.SingleToInt32Bits(b);

    void ThrowIfFreed() => ObjectDisposedException.ThrowIf(_freed, this);
}
