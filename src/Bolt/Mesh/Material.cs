using System.Numerics;

namespace Bolt;

/// <summary>How a surface blends with what is behind it.</summary>
public enum MaterialBlend { Replace, Alpha, Multiply, Add }

/// <summary>Switches that change how a surface is lit and drawn.</summary>
[Flags]
public enum MaterialEffects
{
    None = 0,
    FullBright = 1,

    /// <summary>The vertices' colours and alphas replace <see cref="Material.Rgb"/> and <see cref="Material.Alpha"/>
    /// (Blitz3D's FX 2). <see cref="Material.Alpha"/> below 1 still makes the surface blended, with the vertex alpha.</summary>
    VertexColor = 2,
    FlatShaded = 4,
    NoFog = 8,
    TwoSided = 16,

    /// <summary>Blitz3D's FX 32: the surface is alpha blended and a masked layer 0 keeps every pixel with alpha above
    /// 0. It does not by itself read the vertices' alphas: as in Blitz3D, they are used only with
    /// <see cref="VertexColor"/> (the usual FX 34 is both).</summary>
    VertexAlpha = 32,

    /// <summary>Directional lights give the surface nothing, neither diffuse nor specular; point and spot lights light
    /// it as ever. Blitz3D's private FX_CONDLIGHT (gxscene.h, gxscene.cpp <c>setLights</c>), which its BSP levels draw
    /// with; Blitz programs cannot set it (the scene layer's brushes drop it). Changes no shader program.</summary>
    NoDirectionalLights = 0x4000,

    /// <summary>The vertices' colours (not their alphas) are added to the lit colour, before the texture layers:
    /// <c>clamp(colour * (ambient + diffuse) + vertex rgb, 0, 1)</c>, the colour staying <see cref="Material.Rgb"/>.
    /// Blitz3D's private FX_EMISSIVE (gxscene.h; gxscene.cpp takes the emissive colour from the vertices), which its
    /// BSP levels draw with; Blitz programs cannot set it (the scene layer's brushes drop it). Not supported together
    /// with <see cref="VertexColor"/>: then <see cref="VertexColor"/> wins and nothing is added.</summary>
    VertexGlow = 0x8000,
}

/// <summary>Everything about how a <see cref="Mesh"/> looks except its shape: colour, alpha, shininess, blend, effects and up to 8 texture layers.</summary>
public sealed class Material
{
    /// <summary>Number of texture layers.</summary>
    public const int MaxLayers = 8;

    /// <summary>
    /// The colour, 1 = full in each channel; any value is kept. Above 1 a surface lit by less than full light can
    /// still reach full brightness: only the final lit colour is clamped to 0..1. White by default. Ignored with
    /// <see cref="MaterialEffects.VertexColor"/> (the vertex colours are used instead).
    /// </summary>
    public Vector3 Rgb { get; set; } = Vector3.One;

    /// <summary><see cref="Rgb"/> as an 8-bit colour: setting it sets <see cref="Rgb"/> (alpha ignored: see
    /// <see cref="Alpha"/>); reading it clamps <see cref="Rgb"/> to 0..1 and rounds.</summary>
    public Color Color
    {
        get => Color.FromRgb(Rgb);
        set => Rgb = value.ToRgb();
    }

    /// <summary>Opacity, 0 to 1. With <see cref="MaterialEffects.VertexColor"/> the vertices' alphas are drawn
    /// instead, and an alpha below 1 only makes the surface blended (as Blitz3D).</summary>
    public float Alpha { get; set; } = 1;

    /// <summary>Specular strength, 0 for none.</summary>
    public float Shininess { get; set; }

    /// <summary>The requested blend. The blend actually used is <see cref="EffectiveBlend"/>.</summary>
    public MaterialBlend Blend { get; set; }

    public MaterialEffects Effects { get; set; }

    /// <summary>The ambient light this surface is lit with instead of the scene's (<see cref="SceneSettings.AmbientRgb"/>),
    /// 1 = full in each channel; null (the default) for the scene's. Blitz3D's second ambient, which its BSP levels are
    /// drawn with (gxscene.cpp <c>setAmbient</c>, <c>ambient2</c>). <see cref="MaterialEffects.FullBright"/> still
    /// means white. Changes no shader program.</summary>
    public Vector3? Ambient { get; set; }

    /// <summary>Whether the surface is darkened where a shadow-casting light is blocked (<see cref="SceneSettings.Shadows"/>);
    /// true by default. It matters only while the scene has shadow maps: a receiving surface is then lit per pixel,
    /// whatever <see cref="SceneSettings.Lighting"/> says, so that each light can be dimmed by its own shadow. A
    /// full-bright surface never receives.</summary>
    public bool ReceivesShadows { get; set; } = true;

    /// <summary>
    /// Swaying in the wind, for plants, without animation data: X is the amount, Y the speed (radians per second of
    /// <see cref="SceneSettings.Time"/>); an amount of 0 (the default) for none. Each vertex moves along world X and Z
    /// by <c>amount * h * (sin a, sin a * cos a)</c>, where h is its height above the origin of the world matrix it is
    /// drawn with (world units along world Y, after any animation; heights below the origin count as 0, so they do
    /// not move) and <c>a = time * speed + 0.7 * x + 1.3 * z</c>, (x, z) being that origin's world position: neighbours
    /// differ in phase, and at time 0 a mesh at the world's origin is as modelled. A negative amount sways the other
    /// way.
    /// </summary>
    /// <remarks>
    /// The move is added in world space after the world matrix, so it is exact for any world matrix, a rotated or
    /// non-uniformly scaled one included: a scaled mesh sways in proportion to its world height. Normals are not
    /// changed (a sway is small), and nothing reads the moved positions back: collisions, picks and vertex read-back
    /// see the mesh as it is. A swaying material is drawn with the surfaces program, lit per pixel whatever the scene's
    /// lighting mode; an amount of 0 compiles and sends nothing new. The motion depends only on the world matrix and
    /// the scene's time, never on the camera, so every pass that draws the mesh sees it in the same place.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">An amount or speed that is NaN, infinite, or larger than
    /// <see cref="MaxSway"/> (a million) either way.</exception>
    public Vector2 Sway
    {
        get;
        set
        {
            CheckSway(value.X, value.Y);
            field = value;
        }
    }

    /// <summary>The largest magnitude of a <see cref="Sway"/> amount or speed, either way: a million. Beyond it a tall
    /// mesh's move could overflow to infinity on the GPU, and infinity times 0 is NaN.</summary>
    public const float MaxSway = 1_000_000f;

    /// <summary>The checks of <see cref="Sway"/>, shared with the scene layer's brushes: the value as kept.</summary>
    internal static (float Amount, float Speed) CheckSway(float amount, float speed) =>
        float.IsFinite(amount) && float.IsFinite(speed) && MathF.Abs(amount) <= MaxSway && MathF.Abs(speed) <= MaxSway
            ? (amount, speed)
            : throw new ArgumentOutOfRangeException(nameof(Sway), (amount, speed),
                "The sway amount and speed must be numbers between -1000000 and 1000000.");

    /// <summary>The 8 texture layers; an entry is null when the layer is unused. Layer 0 is applied first.</summary>
    public TextureLayer?[] Layers { get; } = new TextureLayer?[MaxLayers];

    /// <summary>True when the surface must be blended, so it is drawn after opaque ones: <see cref="EffectiveBlend"/> is not Replace.</summary>
    public bool IsTransparent => EffectiveBlend != MaterialBlend.Replace;

    /// <summary>
    /// The blend after Blitz3D's rules for a brush (blitz3d/brush.cpp, Brush::getBlend, lines 156-186). A requested
    /// blend other than Replace and Alpha is used as is. A requested Alpha stays Alpha when any layer is transparent
    /// (has alpha and is not masked); a requested Replace becomes Alpha when exactly one layer slot is in use (the
    /// highest used index is 0) and that layer is transparent. Otherwise vertex alpha or an alpha below 1 gives Alpha,
    /// and everything else gives Replace (so a requested Alpha with nothing to blend is Replace). Only colour layers
    /// count: a layer with another <see cref="TextureLayer.Role"/> is never transparent and is not a slot in use for the
    /// one-layer rule (a transparent colour layer 0 with a normal map in layer 1 is Alpha).
    /// </summary>
    public MaterialBlend EffectiveBlend
    {
        get
        {
            // brush.cpp max_tex: highest used layer index plus one. Role layers are not counted, so a role layer after
            // a single colour layer leaves the one-layer rule to it (with no role layers: every layer, as Blitz3D).
            int used = 0;
            for (int k = 0; k < Layers.Length; k++)
                if (Layers[k] is { CountsForAlpha: true }) used = k + 1;

            if (Blend != MaterialBlend.Replace)
            {
                if (Blend != MaterialBlend.Alpha) return Blend;
                for (int k = 0; k < used; k++)
                    if (Layers[k]?.IsTransparent == true) return MaterialBlend.Alpha;
            }
            else if (used == 1 && Layers[0]!.IsTransparent)
            {
                return MaterialBlend.Alpha;
            }

            if ((Effects & MaterialEffects.VertexAlpha) != 0 || Alpha < 1) return MaterialBlend.Alpha;
            return MaterialBlend.Replace;
        }
    }
}
