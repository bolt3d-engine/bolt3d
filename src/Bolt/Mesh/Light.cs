using System.Numerics;

namespace Bolt;

public enum LightKind { Directional = 1, Point = 2, Spot = 3 }

/// <summary>A light in the world. Directional lights ignore the position; point lights ignore the direction and cone.</summary>
public sealed class Light
{
    public LightKind Kind { get; set; } = LightKind.Directional;

    public Vector3 Position { get; set; }

    public Vector3 Direction { get; set; } = Vector3.UnitZ;

    public Color Color { get; set; } = Color.White;

    /// <summary>Scales the falloff of point and spot lights; it never cuts the light off.</summary>
    public float Range { get; set; } = 1000;

    /// <summary>Full angle of the cone that is lit at full strength, in degrees.</summary>
    public float InnerConeDegrees { get; set; } = 0;

    /// <summary>Full angle of the cone outside which a spot light gives no light, in degrees.</summary>
    public float OuterConeDegrees { get; set; } = 90;
}
