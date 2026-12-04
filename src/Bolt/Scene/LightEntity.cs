using System.Numerics;
using Bolt.Scene.Geom;
using Bolt.Scene.Shadows;

namespace Bolt.Scene;

/// <summary>
/// An entity that lights the world, as Blitz3D's light (blitz3d/light.cpp, gxruntime/gxlight.cpp and the light
/// commands of bbruntime/bbblitz3d.cpp): a kind, a colour, a range and, for spot lights, cone angles. It shines along
/// its own +Z axis.
/// </summary>
/// <remarks>Copying a light gives a <see cref="Pivot"/>, as in Blitz3D.</remarks>
public sealed class LightEntity : Entity
{
    /// <summary>A light of <paramref name="kind"/>; any value other than <see cref="LightKind.Point"/> and
    /// <see cref="LightKind.Spot"/> makes a directional light, as gxLight does.</summary>
    internal LightEntity(World world, LightKind kind) : base(world)
    {
        Kind = kind is LightKind.Point or LightKind.Spot ? kind : LightKind.Directional;
    }

    private protected override Entity Clone() => new Pivot(this);

    /// <summary>The kind, fixed at creation.</summary>
    public LightKind Kind
    {
        get { ThrowIfFreed(); return field; }
    }

    /// <summary>The colour, 1 = full in each channel (Blitz3D's <c>LightColor</c> divided by 255); any value is
    /// kept, above 1 or negative (see <see cref="Light.Rgb"/>). White by default.</summary>
    public Vector3 Rgb
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    } = Vector3.One;

    /// <summary><see cref="Rgb"/> as an 8-bit colour: setting it sets <see cref="Rgb"/> to each channel times 1/255,
    /// as Blitz3D's <c>LightColor</c> (alpha ignored); reading it clamps <see cref="Rgb"/> to 0..1 and rounds.</summary>
    public Color Color
    {
        get => Color.FromRgb(Rgb);
        set => Rgb = Brush.ToVector(value);
    }

    /// <summary>The range of a point or spot light (Blitz3D's <c>LightRange</c>): its light falls off as
    /// <c>range / distance</c>; 1000 by default.</summary>
    public float Range
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    } = 1000;

    /// <summary>
    /// Whether this light casts shadows; false by default. While it does, every entity that casts
    /// (<see cref="Entity.CastsShadows"/>) shadows those that receive (<see cref="Entity.ReceivesShadows"/>) from this
    /// light: where the light is blocked, a receiver gets none of it (its ambient light and its other lights stay).
    /// Receivers are then lit per pixel whatever <see cref="World.Lighting"/> says, so turning shadows on also smooths
    /// their lighting. Its shadow maps share one atlas with the other shadow-casting lights; directional lights are
    /// served first, then the lights nearest the camera. At most <see cref="ShadowSet.MaxReceivedLights"/> lights cast
    /// at once, with at most <see cref="ShadowSet.MaxReceivedTiles"/> maps between them (a directional light has 3, a
    /// point light 6, a spot light 1), at most <see cref="ShadowSet.MaxReceivedMatrixTiles"/> of them directional or spot
    /// maps (so two directional lights at most); a light beyond that, or one whose maps do not fit in the atlas, is drawn
    /// without shadows and <see cref="World.Warning"/> is raised once. Only the first <see cref="World.MaxLights"/>
    /// visible lights light the world, and only they cast.
    /// </summary>
    /// <remarks>
    /// <para>The maps are made by whatever renders: each camera of <see cref="World.Render"/>,
    /// <see cref="CameraEntity.RenderTo"/> and <see cref="World.RenderCubeMap(Frame, WorldTexture, System.Numerics.Vector3, Entity?)"/>,
    /// so a picture rendered into a texture before the frame's <see cref="World.Render"/> has its shadows, and
    /// split-screen cameras each get cascades fitted to their own view. A directional light's maps are drawn for every
    /// camera (once for the six faces of a cube map, fitted around its centre). A spot or point light's maps do not
    /// depend on the camera: they are drawn by the first render of a frame that needs them and reused by the frame's
    /// other renders until the frame ends or a second <see cref="World.Render"/> begins in it, so they show the casters
    /// where they were at that first render (moving the light itself, or turning a spot light, has them drawn again),
    /// and as that render's camera saw them: an entity faded out by its distance from that camera
    /// (<see cref="Model.AutoFade"/>) casts as it was faded there, and a sprite casts facing that camera. A program
    /// that renders only into textures or cube maps (<see cref="CameraEntity.RenderTo"/>,
    /// <see cref="World.RenderCubeMap(Frame, WorldTexture, System.Numerics.Vector3, Entity?)"/>) in a loop, never
    /// calling <see cref="World.Render"/> or beginning a new frame, keeps the first maps. An entity a cube map hides is
    /// left out of its picture only: it still casts. <see cref="World.ShadowMapsRendered"/> counts the maps drawn.</para>
    /// <para>A <see cref="Mirror"/>'s reflection is drawn with its camera's maps. Its view depths are those of the
    /// reflected view, so a directional light's cascades, fitted to the camera's own view, mostly do not cover what the
    /// reflection shows: reflections mostly show no directional shadows (where a cascade does cover a point, the shadow
    /// is right). Spot and point shadows show in reflections.</para>
    /// <para>Not to be confused with <see cref="Entity.CastsShadows"/> and <see cref="Entity.ReceivesShadows"/>,
    /// which every entity has and which say whether an entity's own surfaces cast and receive: a light draws nothing,
    /// so on a light they are kept and copied but mean nothing.</para>
    /// </remarks>
    public bool Shadows
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    }

    /// <summary>The side of this light's shadow maps in pixels; 1024 by default. Set to any whole number, it is kept as
    /// the nearest power of two from 64 to 2048 (a value halfway between two goes up; 0, negative or tiny values give
    /// 64, huge ones 2048). A directional light has three maps of this side (cascades), a spot light one, and a point
    /// light six of half this side (at least 64).</summary>
    public int ShadowSize
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = ShadowAtlas.TileSize(value); }
    } = 1024;

    /// <summary>How soft the edges of this light's shadows are: 0 gives hard edges (one look-up), larger values spread
    /// the edge over more of the map's texels (nine look-ups, this many texels apart); 1 by default. A softer shadow
    /// also starts a little further from its caster on surfaces the light grazes. Values above <see cref="ShadowSet.MaxSoftness"/> act as it.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Set to a negative number or NaN.</exception>
    public float ShadowSoftness
    {
        get { ThrowIfFreed(); return field; }
        set
        {
            ThrowIfFreed();
            if (!(value >= 0))
                throw new ArgumentOutOfRangeException(nameof(value), value, "A light's shadow softness must be 0 or more.");
            field = value;
        }
    } = 1;

    /// <summary>How far from the camera a directional light's shadows are drawn, in world units along the camera's
    /// view; 100 by default. They fade out over the last tenth of it. It does not apply to spot and point lights, whose shadows reach as far as their light
    /// (ten times <see cref="Range"/>).</summary>
    /// <exception cref="ArgumentOutOfRangeException">Set to 0, a negative number or NaN.</exception>
    public float ShadowDistance
    {
        get { ThrowIfFreed(); return field; }
        set
        {
            ThrowIfFreed();
            if (!(value > 0))
                throw new ArgumentOutOfRangeException(nameof(value), value, "A light's shadow distance must be above 0.");
            field = value;
        }
    } = 100;

    /// <summary>The inner cone angle of a spot light in radians, 0..pi; 0 by default.</summary>
    internal float InnerConeRadians { get; private set; }

    /// <summary>The outer cone angle of a spot light in radians, <see cref="InnerConeRadians"/>..pi; pi/2 by
    /// default.</summary>
    internal float OuterConeRadians { get; private set; } = BGeom.HalfPi;

    /// <summary>The inner cone angle in degrees (full cone, not half).</summary>
    public float InnerConeDegrees
    {
        get { ThrowIfFreed(); return InnerConeRadians * BGeom.RadToDeg; }
    }

    /// <summary>The outer cone angle in degrees (full cone, not half); 90 by default.</summary>
    public float OuterConeDegrees
    {
        get { ThrowIfFreed(); return OuterConeRadians * BGeom.RadToDeg; }
    }

    /// <summary>Blitz3D's <c>LightConeAngles</c>: the cone of a spot light in degrees. As bbLightConeAngles, both are
    /// converted to radians, then the inner angle is clamped to 0..pi and the outer one to inner..pi.</summary>
    public void SetConeAngles(float inner, float outer)
    {
        ThrowIfFreed();
        inner *= BGeom.DegToRad;
        outer *= BGeom.DegToRad;
        if (inner < 0) inner = 0;
        else if (inner > BGeom.Pi) inner = BGeom.Pi;
        if (outer < inner) outer = inner;
        else if (outer > BGeom.Pi) outer = BGeom.Pi;
        InnerConeRadians = inner;
        OuterConeRadians = outer;
    }
}
