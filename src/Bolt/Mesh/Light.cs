using System.Numerics;

namespace Bolt;

public enum LightKind { Directional = 1, Point = 2, Spot = 3 }

/// <summary>A light in the world. Directional lights ignore the position; point lights ignore the direction and cone.</summary>
public sealed class Light
{
    public LightKind Kind { get; set; } = LightKind.Directional;

    public Vector3 Position { get; set; }

    public Vector3 Direction { get; set; } = Vector3.UnitZ;

    /// <summary>
    /// The colour, 1 = full in each channel; any value is kept. Above 1 the light is brighter than full (it can
    /// light a surface past its own colour), and a negative channel takes light away from what other lights and the
    /// ambient gave. Only the final lit colour is clamped to 0..1. White by default.
    /// </summary>
    public Vector3 Rgb { get; set; } = Vector3.One;

    /// <summary><see cref="Rgb"/> as an 8-bit colour: setting it sets <see cref="Rgb"/> (alpha ignored); reading
    /// it clamps <see cref="Rgb"/> to 0..1 and rounds.</summary>
    public Color Color
    {
        get => Color.FromRgb(Rgb);
        set => Rgb = value.ToRgb();
    }

    /// <summary>Scales the falloff of point and spot lights; it never cuts the light off.</summary>
    public float Range { get; set; } = 1000;

    /// <summary>Full angle of the cone that is lit at full strength, in degrees.</summary>
    public float InnerConeDegrees { get; set; } = 0;

    /// <summary>Full angle of the cone outside which a spot light gives no light, in degrees.</summary>
    public float OuterConeDegrees { get; set; } = 90;
}
