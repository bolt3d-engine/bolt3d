using System.Numerics;

namespace Bolt;

public enum LightingMode { PerVertex, PerPixel }

/// <summary>The lighting of a scene: ambient colour, the lights in effect and how they are evaluated.</summary>
public sealed class SceneSettings
{
    /// <summary>The ambient light, 1 = full in each channel; any value is kept (above 1 or negative). Only the
    /// final lit colour is clamped to 0..1. 127/255 grey by default.</summary>
    public Vector3 AmbientRgb { get; set; } = new(127 / 255f, 127 / 255f, 127 / 255f);

    /// <summary><see cref="AmbientRgb"/> as an 8-bit colour: setting it sets <see cref="AmbientRgb"/> (alpha
    /// ignored); reading it clamps to 0..1 and rounds.</summary>
    public Color Ambient
    {
        get => Color.FromRgb(AmbientRgb);
        set => AmbientRgb = value.ToRgb();
    }

    public List<Light> Lights { get; } = new();

    /// <summary>Per vertex (default) or per pixel with the same formulas.</summary>
    public LightingMode Lighting { get; set; }

    /// <summary>At most this many lights are used, the first ones in <see cref="Lights"/>.</summary>
    public int MaxLights { get; set; } = 32;

    /// <summary>Draw triangle edges as lines instead of filled triangles.</summary>
    public bool Wireframe { get; set; }
}
