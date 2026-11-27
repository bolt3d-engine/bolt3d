using System.Numerics;

namespace Bolt;

/// <summary>How a texture layer combines with the colour so far (the values are Blitz3D's texture blend modes).</summary>
public enum LayerBlend { None = 0, Alpha = 1, Multiply = 2, Add = 3, Dot3 = 4, Multiply2x = 5 }

/// <summary>
/// Which direction a cube-map layer (<see cref="TextureLayer.Cube"/>) looks its cube up by, per pixel, in world space.
/// The values are Blitz3D's <c>SetCubeMode</c> modes. Blitz3D (gxscene.cpp, <c>setTexState</c>) has Direct3D 7 generate
/// a camera-space vector per vertex and turns it back into world space with the texture matrix <c>inv_viewmatrix</c>
/// (the view's transposed rotation); Bolt computes the same world-space directions per pixel from the interpolated
/// world position P and normal N (normalised) and the camera position C:
/// <list type="bullet">
/// <item><see cref="Reflection"/>: <c>reflect(I, N) = I - 2 (N.I) N</c> with <c>I = normalize(P - C)</c>
/// (D3DTSS_TCI_CAMERASPACEREFLECTIONVECTOR with Direct3D's default local viewer).</item>
/// <item><see cref="Normal"/>: <c>N</c> (D3DTSS_TCI_CAMERASPACENORMAL).</item>
/// <item><see cref="Refraction"/>: <c>P - C</c>, the view direction through the point, not bent
/// (D3DTSS_TCI_CAMERASPACEPOSITION: Direct3D 7 has no refraction texture generation, and Blitz3D's mode 3, named
/// CUBEMODE_POSITION in gxcanvas.h, is the camera-space position; there is no index of refraction).</item>
/// </list>
/// A value outside 1..3 draws as <see cref="Reflection"/>. Blitz3D's other bit, 4 (CUBESPACE_CAMERA: the camera-space
/// vector used without turning it into world space), has no counterpart here.
/// A camera with a scaled view matrix is the one place the two can differ: there the transpose Blitz3D uses is not the
/// view's inverse, and Bolt's directions are the true world-space ones.
/// </summary>
public enum CubeMode { Reflection = 1, Normal = 2, Refraction = 3 }

/// <summary>
/// One texture of a <see cref="Material"/> with the way it is combined and mapped: a 2D <see cref="Texture"/> or a
/// <see cref="Cube"/> map (setting one clears the other). A layer in use needs one of them.
/// </summary>
public sealed class TextureLayer
{
    private Texture? _texture;
    private CubeTexture? _cube;

    /// <summary>The 2D texture, or null for a cube layer. Setting a texture clears <see cref="Cube"/>.</summary>
    public Texture? Texture
    {
        get => _texture;
        set
        {
            _texture = value;
            if (value != null) _cube = null;
        }
    }

    /// <summary>
    /// The cube map, or null for a 2D layer. Setting a cube clears <see cref="Texture"/>. A cube layer is looked up per
    /// pixel by the direction <see cref="CubeMode"/> names and ignores <see cref="CoordSet"/>, <see cref="Scale"/>,
    /// <see cref="Offset"/>, <see cref="RotationDegrees"/> and <see cref="SphereMap"/> (gxscene.cpp gives a cube layer
    /// the inverse view rotation as its texture matrix in place of the layer's own); <see cref="Blend"/>,
    /// <see cref="HasAlpha"/> and <see cref="Masked"/> work as for a 2D layer.
    /// </summary>
    public CubeTexture? Cube
    {
        get => _cube;
        set
        {
            _cube = value;
            if (value != null) _texture = null;
        }
    }

    /// <summary>How a <see cref="Cube"/> layer finds its direction; <see cref="CubeMode.Reflection"/> by default, as Blitz3D (gxcanvas.cpp).</summary>
    public CubeMode CubeMode { get; set; } = CubeMode.Reflection;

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
