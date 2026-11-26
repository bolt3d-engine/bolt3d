using System.Numerics;
using Bolt.World.Geom;

namespace Bolt.World;

/// <summary>The kind of a light (Blitz3D's <c>CreateLight</c> type).</summary>
public enum LightKind
{
    /// <summary>Parallel light along the entity's +Z axis; its position does not matter (the default).</summary>
    Directional = 1,

    /// <summary>Light from the entity's position in every direction, fading with distance.</summary>
    Point = 2,

    /// <summary>A cone of light from the entity's position along its +Z axis.</summary>
    Spot = 3
}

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

    /// <summary>The colour, nominally 0..1 per channel (not clamped); white by default.</summary>
    public Vector3 Color
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    } = Vector3.One;

    /// <summary>Blitz3D's <c>LightColor</c>: channels in 0..255 (each times 1/255, not clamped).</summary>
    public void SetColor(float red, float green, float blue) =>
        Color = new Vector3(red * Brush.ColorScale, green * Brush.ColorScale, blue * Brush.ColorScale);

    /// <summary>The range of a point or spot light (Blitz3D's <c>LightRange</c>): its light falls off as
    /// <c>range / distance</c>; 1000 by default.</summary>
    public float Range
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    } = 1000;

    /// <summary>The inner cone angle of a spot light in radians, 0..pi; 0 by default.</summary>
    internal float InnerConeRadians { get; private set; }

    /// <summary>The outer cone angle of a spot light in radians, <see cref="InnerConeRadians"/>..pi; pi/2 by
    /// default.</summary>
    internal float OuterConeRadians { get; private set; } = BGeom.HalfPi;

    /// <summary>The inner cone angle in degrees (full cone, not half).</summary>
    public float InnerConeAngle
    {
        get { ThrowIfFreed(); return InnerConeRadians * BGeom.RadToDeg; }
    }

    /// <summary>The outer cone angle in degrees (full cone, not half); 90 by default.</summary>
    public float OuterConeAngle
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
