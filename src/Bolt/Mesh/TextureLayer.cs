using System.Numerics;

namespace Bolt;

/// <summary>How a texture layer combines with the colour so far (the values are Blitz3D's texture blend modes).</summary>
public enum LayerBlend { None = 0, Alpha = 1, Multiply = 2, Add = 3, Dot3 = 4, Multiply2x = 5 }

/// <summary>One texture of a <see cref="Material"/> with the way it is combined and mapped.</summary>
public sealed class TextureLayer
{
    public required Texture Texture { get; set; }

    /// <summary>
    /// How this layer combines with the layers before it. Defaults to <see cref="LayerBlend.Multiply"/>;
    /// <see cref="LayerBlend.None"/> skips the layer. <see cref="LayerBlend.Alpha"/> mixes by the texel's alpha whatever
    /// <see cref="HasAlpha"/> says, so a texture that should cover fully must have opaque pixels.
    /// </summary>
    public LayerBlend Blend { get; set; } = LayerBlend.Multiply;

    /// <summary>Which vertex texture coordinate set to use: 0 or 1.</summary>
    public int CoordSet { get; set; }

    /// <summary>How many times larger the texture appears on the surface, per axis (2: twice as large, so it repeats half as often).</summary>
    public Vector2 Scale { get; set; } = Vector2.One;

    /// <summary>How far the texture is moved on the surface, in texture widths and heights.</summary>
    public Vector2 Offset { get; set; }

    /// <summary>How far the texture is turned on the surface, in degrees.</summary>
    /// <remarks>
    /// Scale, offset and rotation map a vertex coordinate (u, v) as Blitz3D's texture matrix (texture.cpp, with the
    /// values its ScaleTexture, PositionTexture and RotateTexture commands store): with a = -rotation,
    /// <c>u' = (cos a * u + sin a * v) / Scale.X - Offset.X</c> and <c>v' = (-sin a * u + cos a * v) / Scale.Y - Offset.Y</c>.
    /// Sphere-mapped layers ignore them.
    /// </remarks>
    public float RotationDegrees { get; set; }

    /// <summary>
    /// The texture's pixels carry alpha that should be blended: the running alpha is multiplied by the texel's alpha.
    /// Without it (and without <see cref="Masked"/>) the layer leaves alpha alone. It does not change the colour mix of a
    /// <see cref="LayerBlend.Alpha"/> layer, which always mixes by the texel's alpha.
    /// </summary>
    public bool HasAlpha { get; set; }

    /// <summary>
    /// The texture's alpha is a cut-out mask (alpha tested, not blended). Implies alpha, as in Blitz3D (texture.cpp): the
    /// layer multiplies the running alpha by the texel's alpha even when <see cref="HasAlpha"/> is false.
    /// </summary>
    public bool Masked { get; set; }

    /// <summary>Texture coordinates come from the camera-space normal instead of the vertex.</summary>
    public bool SphereMap { get; set; }

    /// <summary>True when blending is needed for this layer: it has alpha and is not masked (Blitz3D's <c>Texture::isTransparent</c>, texture.cpp).</summary>
    internal bool IsTransparent => HasAlpha && !Masked;
}
