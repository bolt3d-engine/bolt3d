using System.Numerics;

namespace Bolt.Scene;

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

    /// <summary>The effects Blitz3D keeps to itself for its BSP levels (gxScene::FX_CONDLIGHT, FX_EMISSIVE): a
    /// program's <c>EntityFX</c> or <c>BrushFX</c> number, or a file's, never brings them to a draw.
    /// <see cref="Combine"/> drops them; a draw source that needs them adds them after combining.</summary>
    internal const MaterialEffects PrivateEffects = MaterialEffects.NoDirectionalLights | MaterialEffects.VertexGlow;

    /// <summary>Blitz3D's <c>ctof</c>: colour 0..255 to 0..1.</summary>
    internal const float ColorScale = 1.0f / 255.0f;

    readonly WorldTexture?[] _textures = new WorldTexture?[MaxTextures];
    readonly int[] _frames = new int[MaxTextures];
    bool _freed;

    /// <summary>A white, opaque brush: colour (1,1,1), alpha 1, shininess 0, blend 0, effects 0, no textures.</summary>
    public Brush()
    {
    }

    /// <summary>A brush with colour <paramref name="color"/> (its alpha is ignored; see <see cref="Color"/>).</summary>
    public Brush(Color color) => Color = color;

    /// <summary>The colour, 1 = full in each channel (Blitz3D's <c>BrushColor</c> divided by 255); any value is kept,
    /// above 1 or negative. White by default.</summary>
    public Vector3 Rgb
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    } = Vector3.One;

    /// <summary><see cref="Rgb"/> as an 8-bit colour: setting it sets <see cref="Rgb"/> to each channel times 1/255,
    /// as Blitz3D's <c>BrushColor</c> (alpha ignored: see <see cref="Alpha"/>); reading it clamps <see cref="Rgb"/>
    /// to 0..1 and rounds.</summary>
    public Color Color
    {
        get => Color.FromRgb(Rgb);
        set => Rgb = ToVector(value);
    }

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
    /// transparent (see <see cref="EffectiveBlend"/>). Values outside 0..3 are kept as given, for reading back, and
    /// draw unblended.</summary>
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

    /// <summary>Swaying in the wind, for plants (see <see cref="Material.Sway"/> for the motion): the amount (how far
    /// a vertex one world unit above the entity's origin moves) and the speed (radians per second of
    /// <see cref="World.Time"/>); (0, 0), no sway, by default. Not a Blitz3D property: it changes nothing until set.
    /// An entity brush's sway with an amount other than 0 applies to all its surfaces; otherwise each surface's own.
    /// Only meshes, skinned meshes and MD2 models sway; sprites, planes and terrains keep it but draw without it.</summary>
    /// <exception cref="ArgumentOutOfRangeException">An amount or speed that is NaN, infinite or larger than
    /// <see cref="Material.MaxSway"/> (a million) either way (a negative amount is kept: it sways the other way).</exception>
    public (float Amount, float Speed) Sway
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = Material.CheckSway(value.Amount, value.Speed); }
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

    /// <summary>brush.cpp <c>Brush(a,b)</c> (lines 58-80) with this brush as <c>a</c> (a surface's) and
    /// <paramref name="entity"/> as <c>b</c> (the entity's render brush, whose alpha is
    /// <paramref name="entityAlpha"/> after tween and auto fade, model.cpp <c>doAutoFade</c>), then <c>getBlend</c>
    /// (lines 150-188): colours multiply, alphas multiply, shininess adds, the entity's blend replaces the surface's
    /// when it is not 0, effects are or-ed, and in every layer where the entity's texture has a picture it replaces
    /// the surface's; the layer count is the larger of the two. The result goes into <paramref name="into"/>, which
    /// is reused (the render list and the renderer each keep one). Bolt adds <see cref="Sway"/>: the entity's when its
    /// amount is not 0, else the surface's; none at all when <paramref name="sways"/> is false (the kinds of model that
    /// do not sway: sprites, planes, terrains).</summary>
    internal void Combine(Brush entity, float entityAlpha, CombinedBrush into, bool sways = true)
    {
        ThrowIfFreed();
        entity.ThrowIfFreed();
        int own = LayerCount, theirs = entity.LayerCount, layers = Math.Max(own, theirs);
        into.Rgb = Rgb * entity.Rgb;
        into.Alpha = Alpha * entityAlpha;
        into.Shininess = Shininess + entity.Shininess;
        into.RequestedBlend = entity.Blend != MaterialBlend.Replace ? entity.Blend : Blend;
        into.LayerCount = layers;
        for (var k = 0; k < MaxTextures; k++)
        {
            if (k < theirs && entity.HasPicture(k))
                (into.Textures[k], into.Frames[k]) = (entity._textures[k], entity._frames[k]);
            else if (k < own)
                (into.Textures[k], into.Frames[k]) = (_textures[k], _frames[k]);
            else
                (into.Textures[k], into.Frames[k]) = (null, 0);
        }
        into.Effects = (Effects | entity.Effects) & ~PrivateEffects;
        ApplyBlendRules(into);
        var (amount, speed) = !sways ? default : entity.Sway.Amount != 0 ? entity.Sway : Sway;
        into.Sway = new Vector2(amount, speed);
        into.Ambient = null;   // the scene's: a draw source with its own sets it after combining
    }

    /// <summary>brush.cpp <c>getBlend</c> on a render state already filled in (its textures, layer count, requested
    /// blend, alpha and effects): sets the alpha-test bit (<see cref="AlphaTestEffect"/>) in
    /// <see cref="CombinedBrush.Effects"/> exactly when layer 0 holds a masked texture, and
    /// <see cref="CombinedBrush.Blend"/>. For a draw source that builds a brush of its own (a BSP level's
    /// surfaces).</summary>
    internal static void ApplyBlendRules(CombinedBrush into)
    {
        var masked = into.Textures[0] is { } t0 && IsMask(t0);
        into.Effects = masked ? into.Effects | AlphaTestEffect : into.Effects & ~AlphaTestEffect;
        into.Blend = BlendOf(into.RequestedBlend, into.Alpha, into.Effects, into.Textures.AsSpan(0, into.LayerCount));
    }

    /// <summary>The blend of <see cref="Combine"/> alone (a new result each call).</summary>
    internal MaterialBlend CombinedBlend(Brush entity, float entityAlpha)
    {
        var c = new CombinedBrush();
        Combine(entity, entityAlpha, c);
        return c.Blend;
    }

    /// <summary>Whether layer <paramref name="k"/> of <paramref name="combined"/> has a picture: a texture whose
    /// frame exists.</summary>
    internal static bool HasPicture(CombinedBrush combined, int k) =>
        combined.Textures[k] is { } t && combined.Frames[k] >= 0 && combined.Frames[k] < t.FrameCount;

    /// <summary>brush.cpp <c>getBlend</c> on the given state; <paramref name="textures"/> holds the layers up to
    /// the last with a picture. A texture with a role other than colour (<see cref="WorldTexture.Role"/>) is never
    /// transparent, and is not a layer in use for the one-layer rule: <c>max_tex</c> counts the layers up to the last
    /// colour texture (all of them when there is no role texture, as the span ends with a picture).</summary>
    static MaterialBlend BlendOf(MaterialBlend blend, float alpha, MaterialEffects effects, ReadOnlySpan<WorldTexture?> textures)
    {
        if (blend != MaterialBlend.Replace)
        {
            if (blend != MaterialBlend.Alpha) return blend;
            foreach (var t in textures)
                if (t != null && IsTransparent(t)) return MaterialBlend.Alpha;
        }
        else if (ColourLayers(textures) == 1 && textures[0] is { } only && IsTransparent(only))
        {
            return MaterialBlend.Alpha;
        }
        return (effects & MaterialEffects.VertexAlpha) != 0 || alpha < 1 ? MaterialBlend.Alpha : MaterialBlend.Replace;
    }

    /// <summary>The number of layers up to the last that holds a colour texture (role textures after it left out).</summary>
    static int ColourLayers(ReadOnlySpan<WorldTexture?> textures)
    {
        for (int k = textures.Length - 1; k >= 0; k--)
            if (textures[k] is { } t && t.Data.CountsForAlpha) return k + 1;
        return 0;
    }

    /// <summary>A colour texture whose alpha is blended (texture.cpp <c>transparent</c>).</summary>
    static bool IsTransparent(WorldTexture t) => t.IsTransparent && t.Data.CountsForAlpha;

    /// <summary>A colour texture that is a cut-out mask.</summary>
    static bool IsMask(WorldTexture t) => (t.Flags & TextureFlags.Masked) != 0 && t.Data.CountsForAlpha;

    /// <summary>The effect flags used for drawing: <see cref="Effects"/> with Blitz3D's internal alpha-test bit
    /// (0x2000) set exactly when layer 0 holds a masked texture (brush.cpp <c>getBlend</c>).</summary>
    public MaterialEffects EffectiveEffects
    {
        get
        {
            ThrowIfFreed();
            var masked = _textures[0] is { } t && IsMask(t);
            return masked ? Effects | AlphaTestEffect : Effects & ~AlphaTestEffect;
        }
    }

    /// <summary>An independent copy with the same properties and textures.</summary>
    public Brush Clone()
    {
        ThrowIfFreed();
        var b = new Brush { Rgb = Rgb, Alpha = Alpha, Shininess = Shininess, Blend = Blend, Effects = Effects, Sway = Sway };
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
    /// (brush.cpp <c>operator&lt;</c> over gxscene.h <c>RenderState</c>, refreshed by <c>getRenderState</c>), i.e.
    /// the exact bits of colour, shininess and alpha, the effective blend and effects, and in each layer the frame
    /// (its canvas), the texture's matrix (none until the texture is ever scaled, moved or rotated, then that
    /// texture's own: two loads of one file never match once either has one), the texture's blend and its coordinate
    /// set (<c>TextureCoords</c>). Confirmed on Blitz3D 1.98 (SurfaceMergeTests). Bolt adds the exact bits of
    /// <see cref="Sway"/> ((0, 0) for every Blitz3D brush).</summary>
    internal bool DrawsLike(Brush other)
    {
        ThrowIfFreed();
        other.ThrowIfFreed();
        if (!SameBits(Rgb.X, other.Rgb.X) || !SameBits(Rgb.Y, other.Rgb.Y) || !SameBits(Rgb.Z, other.Rgb.Z)
            || !SameBits(Shininess, other.Shininess) || !SameBits(Alpha, other.Alpha)
            || EffectiveBlend != other.EffectiveBlend || EffectiveEffects != other.EffectiveEffects
            || !SameBits(Sway.Amount, other.Sway.Amount) || !SameBits(Sway.Speed, other.Sway.Speed))
            return false;
        int ownLayers = LayerCount, otherLayers = other.LayerCount;
        for (var k = 0; k < MaxTextures; k++)
        {
            bool a = HasPicture(k), b = other.HasPicture(k);
            if (a != b) return false;
            // The frames, not the textures: two loads of one file share them (texture.cpp compares the cached texture).
            if (a && (!ReferenceEquals(_textures[k]!.Data.Frames, other._textures[k]!.Data.Frames) || _frames[k] != other._frames[k]))
                return false;
            if (LayerState(k, ownLayers) != other.LayerState(k, otherLayers)) return false;
        }
        return true;
    }

    /// <summary>brush.cpp <c>getRenderState</c>'s per-layer <c>matrix</c>, <c>blend</c> and <c>flags</c>: set from
    /// the layer's texture below <c>max_tex</c> (an empty layer gives none, 0, 0), left at none, 0, 0 above it. The
    /// matrix is identified by the texture (<see cref="TextureData"/>, texture.cpp's <c>Rep</c>) that owns it.
    /// Bolt adds the texture's <see cref="WorldTexture.Role"/>, <see cref="WorldTexture.CoordSource"/>,
    /// <see cref="WorldTexture.Distortion"/> and <see cref="WorldTexture.Fresnel"/> (colour, the set the number draws,
    /// 0.02 and off for every Blitz3D texture, so they change nothing there).</summary>
    (TextureData? Matrix, LayerBlend Blend, int Flags, TextureCoordSource Source, TextureRole Role, float Distortion,
        (float, float)? Fresnel) LayerState(int k, int layers) =>
        k < layers && _textures[k] is { } t
            ? (t.Data.MatrixUsed ? t.Data : null, t.Data.Blend, t.Data.CoordSet, t.Data.CoordSource, t.Data.Role,
                t.Data.Distortion, t.Data.Fresnel)
            : (null, 0, 0, TextureCoordSource.Uv0, TextureRole.Color, TextureLayer.DefaultDistortion, null);

    static bool SameBits(float a, float b) => BitConverter.SingleToInt32Bits(a) == BitConverter.SingleToInt32Bits(b);

    void ThrowIfFreed() => ObjectDisposedException.ThrowIf(_freed, this);
}

/// <summary>The render state of a surface on an entity (brush.cpp's combined brush): see
/// <see cref="Brush.Combine"/>. Its texture slots take no reference counts: read it right after combining, and call
/// <see cref="ClearTextures"/> when done so it does not keep the textures reachable.</summary>
internal sealed class CombinedBrush
{
    public Vector3 Rgb;
    public float Alpha;
    public float Shininess;

    /// <summary>The blend asked for: the entity's when not Replace, else the surface's.</summary>
    public MaterialBlend RequestedBlend;

    /// <summary>The blend used (brush.cpp <c>getBlend</c>); not Replace means the transparent queue.</summary>
    public MaterialBlend Blend;

    /// <summary>The or-ed effects, with Blitz3D's alpha-test bit (<see cref="Brush.AlphaTestEffect"/>) when layer 0
    /// holds a masked texture.</summary>
    public MaterialEffects Effects;

    /// <summary>brush.cpp <c>max_tex</c>: layers 0..LayerCount-1 may hold textures.</summary>
    public int LayerCount;

    /// <summary>The sway drawn with (<see cref="Material.Sway"/>: amount, speed); zero for none.</summary>
    public Vector2 Sway;

    /// <summary>The ambient light drawn with instead of the scene's (<see cref="Material.Ambient"/>); null, as
    /// <see cref="Brush.Combine"/> leaves it, for the scene's. A draw source that needs its own sets it after
    /// combining.</summary>
    public Vector3? Ambient;

    public readonly WorldTexture?[] Textures = new WorldTexture?[Brush.MaxTextures];
    public readonly int[] Frames = new int[Brush.MaxTextures];

    /// <summary>Empties the texture slots.</summary>
    public void ClearTextures()
    {
        Array.Clear(Textures);
        Array.Clear(Frames);
    }
}
