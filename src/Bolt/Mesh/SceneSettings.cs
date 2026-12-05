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

    /// <summary>The scene's clock, in seconds: what anything that moves by itself in a draw (a swaying surface) goes
    /// by. The mesh layer never reads a clock of its own; whoever draws sets this. 0 by default.</summary>
    public float Time { get; set; }

    /// <summary>The shadow maps surfaces are darkened by, or null (the default) for none. While it holds lights with
    /// maps, every surface that receives (<see cref="Material.ReceivesShadows"/>) is lit per pixel and each of those
    /// lights is dimmed where the maps say it is blocked: at most <see cref="ShadowSet.MaxReceivedLights"/> lights with
    /// <see cref="ShadowSet.MaxReceivedTiles"/> tiles between them (at most <see cref="ShadowSet.MaxReceivedMatrixTiles"/>
    /// of directional and spot lights), the first of the set that fit. Leave it null while
    /// drawing into the set's atlas.</summary>
    public ShadowSet? Shadows { get; set; }

    /// <summary>
    /// Raised when a draw with these settings could not do all that was asked of it and drew what it could: the
    /// first argument is a short key naming the kind of warning (for example <c>CubeLayerLimit</c>: all eight
    /// layers of a material were cube maps, and a draw can read <see cref="CubeTexture.MaxPerDraw"/>; or a key starting
    /// <c>ShaderFailed:</c>: the graphics device could not build the shader a surface needs), the
    /// second a sentence for the user. Each key is raised at most once per <see cref="SceneSettings"/> that has a
    /// listener. Handlers must not throw.
    /// </summary>
    public event Action<string, string>? Warning;

    private HashSet<string>? _warned;

    /// <summary>Raises <see cref="Warning"/> unless this key was raised before. Without a listener nothing is
    /// remembered, so the warning still comes once someone listens.</summary>
    internal void Warn(string key, string text)
    {
        if (Warning is not { } handler || !(_warned ??= new HashSet<string>(StringComparer.Ordinal)).Add(key)) return;
        handler(key, text);
    }
}
