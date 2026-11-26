namespace Bolt;

public enum LightingMode { PerVertex, PerPixel }

/// <summary>The lighting of a scene: ambient colour, the lights in effect and how they are evaluated.</summary>
public sealed class SceneSettings
{
    public Color Ambient { get; set; } = new(127, 127, 127);

    public List<Light> Lights { get; } = new();

    /// <summary>Per vertex (default) or per pixel with the same formulas.</summary>
    public LightingMode Lighting { get; set; }

    /// <summary>At most this many lights are used, the first ones in <see cref="Lights"/>.</summary>
    public int MaxLights { get; set; } = 32;

    /// <summary>Draw triangle edges as lines instead of filled triangles.</summary>
    public bool Wireframe { get; set; }
}
