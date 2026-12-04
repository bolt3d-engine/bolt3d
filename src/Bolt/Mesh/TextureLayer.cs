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
/// What a 2D texture layer (<see cref="TextureLayer.Role"/>) does. Only <see cref="Color"/> adds colour; a layer with any
/// other role adds no colour and no alpha, takes no part in the material's blend or alpha test
/// (<see cref="Material.EffectiveBlend"/>, <see cref="TextureLayer.Masked"/>), and has the surface lit per pixel. It is
/// drawn only while in use (a texture and a <see cref="TextureLayer.Blend"/> other than <see cref="LayerBlend.None"/>),
/// at its layer's coordinates (coordinate set, scale, offset and rotation apply). A cube layer is always a colour layer.
/// </summary>
public enum TextureRole
{
    /// <summary>An ordinary layer: combined with the colour so far by its <see cref="TextureLayer.Blend"/>. The default.</summary>
    Color = 0,

    /// <summary>
    /// A tangent-space normal map that replaces the normal the pixel is lit with (and the one cube layers reflect in). A
    /// texel's channels decoded as <c>(c - 128) / 127</c> (c from 0 to 255, clamped to -1..1: 128 is exactly 0, 255 is
    /// 1, 1 is -1) are the normal in the frame of the surface at the pixel: +X the way the layer's U
    /// grows, +Y up as the picture is seen (towards V = 0, whichever way its rows are stored, so a texture rendered into
    /// reads as one loaded from a file), +Z out of the surface: the common "OpenGL-style", green-up normal map, in which
    /// (128, 128, 255) leaves the normal as it is. The frame is worked out per pixel from how the world position and the
    /// layer's coordinate change across the screen, so meshes need no tangents and a mirrored mapping is bent the right
    /// way; where the coordinate does not change across the surface (all vertices with the same U and V) the normal is
    /// left as it is. With several normal-map layers the first one in use counts. Not the same as
    /// <see cref="LayerBlend.Dot3"/>, a colour blend that does not follow the scene's lights.
    /// </summary>
    NormalMap = 1,

    /// <summary>A specular map: the red channel of the texel scales the material's shininess at the pixel (0 none, 1 as
    /// set). Several specular maps multiply. A material with shininess 0 has no specular to scale: the scene's warning
    /// says so once.</summary>
    SpecularMap = 2,

    /// <summary>
    /// A distortion layer: moves where the material's layers placed by <see cref="TextureCoordSource.Screen"/> are
    /// looked up, for water and glass that show the scene behind them or a reflection. The texel's red and green,
    /// decoded as a normal map's (<c>(c - 128) / 127</c>: 128 is exactly 0, so a flat texture moves nothing), times
    /// <see cref="TextureLayer.Distortion"/>, are added to the screen position of every screen-placed layer, in
    /// target widths and heights (red to the right, green down the target) and before that layer's own scale, offset
    /// and rotation. Several distortion layers add up. The distortion layer is looked up at its own coordinate (a UV
    /// set, the world from above, or the screen position, undistorted), so its <see cref="TextureLayer.Offset"/>,
    /// <see cref="TextureLayer.Scale"/> and <see cref="TextureLayer.RotationDegrees"/> scroll and stretch the wobble.
    /// Layers placed any other way are not moved.
    /// </summary>
    Distortion = 3,
}

/// <summary>
/// Where a 2D texture layer's coordinate comes from (<see cref="TextureLayer.CoordSource"/>), before the layer's
/// <see cref="TextureLayer.Scale"/>, <see cref="TextureLayer.Offset"/> and <see cref="TextureLayer.RotationDegrees"/>
/// put it through the same transform for every source. The values are those of Blitz3D's <c>TextureCoords</c>, which
/// has the first two. Sphere-mapped and cube layers ignore the source. <see cref="Screen"/> and
/// <see cref="WorldTop"/> have the surface lit per pixel (they are worked out per pixel).
/// </summary>
public enum TextureCoordSource
{
    /// <summary>The vertices' first texture coordinate set. The default.</summary>
    Uv0 = 0,

    /// <summary>The vertices' second texture coordinate set.</summary>
    Uv1 = 1,

    /// <summary>
    /// The pixel's place on the render target being drawn into (or the window): (0, 0) at its top-left corner,
    /// (1, 1) at its bottom-right, whatever the camera's viewport. A texture of the target's size is then shown pixel
    /// for pixel as a full-target <see cref="Frame.DrawTexture(Texture, Rect, Rect, float, Vector2, Color?)"/> would
    /// show it, whichever way its rows are stored, so a picture rendered by a camera with the same view (a
    /// reflection, the scene behind the surface) lines up with what is drawn over it.
    /// </summary>
    Screen = 2,

    /// <summary>The world position seen from above: U is world X and V is minus world Z, so the texture repeats every
    /// world unit along X and Z (with scale 1) whatever the mesh's own coordinates, and seen from above with +Z pointing
    /// away from the viewer (up the picture) it reads upright and unmirrored: the picture's top row (V = 0) lies towards
    /// +Z and its left column (U = 0) towards -X, as on Blitz terrain, whose own coordinates are (x, size - z). Whichever
    /// way the texture's rows are stored. For caustics on a sea bed or cloud shadows.</summary>
    WorldTop = 3,
}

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
    /// pixel by the direction <see cref="CubeMode"/> names and ignores <see cref="CoordSource"/>, <see cref="Scale"/>,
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

    /// <summary>Where the layer's coordinate comes from: a vertex coordinate set (the first by default), the pixel's
    /// place on the target, or the world position seen from above (see <see cref="TextureCoordSource"/>).</summary>
    /// <exception cref="ArgumentOutOfRangeException">A value that is not one of <see cref="TextureCoordSource"/>'s.</exception>
    public TextureCoordSource CoordSource
    {
        get;
        set
        {
            if ((uint)value > (uint)TextureCoordSource.WorldTop) throw new ArgumentOutOfRangeException(nameof(value), value, "Not a texture coordinate source.");
            field = value;
        }
    }

    /// <summary><see cref="CoordSource"/> as a number: 0 and 1 the vertex coordinate sets, 2 <see cref="TextureCoordSource.Screen"/>,
    /// 3 <see cref="TextureCoordSource.WorldTop"/>. Any other value set is the first coordinate set (as it always drew)
    /// and reads back as 0.</summary>
    public int CoordSet
    {
        get => (int)CoordSource;
        set => CoordSource = value is >= 0 and <= (int)TextureCoordSource.WorldTop ? (TextureCoordSource)value : TextureCoordSource.Uv0;
    }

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
    /// layer multiplies the running alpha by the texel's alpha even when <see cref="HasAlpha"/> is false. Only a colour
    /// layer (<see cref="Role"/>) is a mask.
    /// </summary>
    public bool Masked { get; set; }

    /// <summary>Texture coordinates come from the camera-space normal instead of the vertex (or the screen or world:
    /// <see cref="CoordSource"/> is then ignored).</summary>
    public bool SphereMap { get; set; }

    /// <summary>What the layer does: add colour (<see cref="TextureRole.Color"/>, the default) or bend the normal,
    /// scale the shininess... (see <see cref="TextureRole"/>). Ignored for a <see cref="Cube"/> layer.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A value that is not one of <see cref="TextureRole"/>'s.</exception>
    public TextureRole Role
    {
        get;
        set
        {
            if ((uint)value > (uint)TextureRole.Distortion) throw new ArgumentOutOfRangeException(nameof(value), value, "Not a texture role.");
            field = value;
        }
    }

    /// <summary>
    /// How far a <see cref="TextureRole.Distortion"/> layer moves the screen-placed layers: a decoded texel of 1 moves
    /// them by this much of the target's width (red) or height (green); 0.02 by default, so a texel of 1 moves the
    /// picture 2% of the target. Negative values move the other way. Unused by layers of other roles.
    /// </summary>
    /// <remarks>Where a moved lookup leaves the picture (0..1), the picture's own wrap mode decides: a clamped texture
    /// (as every <see cref="RenderTarget"/>'s and <see cref="Texture.Create(int, int, ReadOnlySpan{Color})"/>'s is)
    /// repeats its edge texels, a repeating one shows the opposite side.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">NaN or an infinity.</exception>
    public float Distortion
    {
        get;
        set => field = CheckDistortion(value);
    } = DefaultDistortion;

    /// <summary>
    /// Makes the layer's strength follow the viewing angle (null, the default: off, the layer at full strength). The
    /// layer's contribution is scaled by <c>Facing + (1 - Facing) * pow(1 - abs(dot(N, V)), Power)</c>, N being the
    /// normal the pixel is lit with (after any normal map) and V the unit direction from the pixel to the camera:
    /// <c>Facing</c> seen face-on, rising to 1 towards grazing angles, faster the larger <c>Power</c> (5 is the usual
    /// approximation of real water and glass). The back of a two-sided surface (N facing away from the camera, as water
    /// seen from below) follows the viewing angle as its front does; where N is zero the factor is 1. For reflections:
    /// a screen-placed reflection picture or a <see cref="Cube"/> layer.
    /// </summary>
    /// <remarks>
    /// Scaling the contribution means mixing between the colour and alpha without the layer and with it: with a factor
    /// f the result is <c>before + (after - before) * f</c>, whatever <see cref="Blend"/> combines the layer by, so 0
    /// leaves the colour as the layers before made it and 1 is the layer as it is drawn without fresnel. Any colour
    /// layer may have it, cube layers included; a layer of another <see cref="Role"/> adds nothing to scale. A factor
    /// of exactly 1 (<c>Facing</c> 1, or <c>Power</c> 0) draws exactly what no fresnel draws.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><c>Power</c> NaN, negative or infinite, or <c>Facing</c> NaN.
    /// <c>Facing</c> outside 0..1 is clamped (it reads back clamped).</exception>
    public (float Facing, float Power)? Fresnel
    {
        get;
        set => field = CheckFresnel(value);
    }

    /// <summary><see cref="Distortion"/>'s default strength.</summary>
    internal const float DefaultDistortion = 0.02f;

    /// <summary>The checks of <see cref="Distortion"/>, shared with the scene layer's textures.</summary>
    internal static float CheckDistortion(float value) =>
        float.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The distortion strength must be a finite number.");

    /// <summary>The checks of <see cref="Fresnel"/>, shared with the scene layer's textures: the value as kept.</summary>
    internal static (float Facing, float Power)? CheckFresnel((float Facing, float Power)? value)
    {
        if (value is not var (facing, power)) return null;
        if (float.IsNaN(facing)) throw new ArgumentOutOfRangeException(nameof(value), value, "The fresnel facing strength must be a number.");
        if (!(power >= 0) || float.IsPositiveInfinity(power))
            throw new ArgumentOutOfRangeException(nameof(value), value, "The fresnel power must be a finite number, 0 or more.");
        return (Math.Clamp(facing, 0, 1), power);
    }

    /// <summary>True when blending is needed for this layer: a colour layer that has alpha and is not masked (Blitz3D's
    /// <c>Texture::isTransparent</c>, texture.cpp). A layer with another <see cref="Role"/> never is.</summary>
    internal bool IsTransparent => HasAlpha && !Masked && CountsForAlpha;

    /// <summary>Whether the layer's alpha and mask count for the material: it is a colour layer (a cube layer always is).</summary>
    internal bool CountsForAlpha => Role == TextureRole.Color || Cube != null;
}
