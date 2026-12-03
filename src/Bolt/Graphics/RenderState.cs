namespace Bolt;

public enum BlendMode { None, Alpha, Additive, Multiply }

public enum DepthMode { None, Test, TestAndWrite }

public enum CullMode { None, Back, Front }

/// <summary>
/// A depth offset added to every pixel of a draw: <c>Factor</c> times the surface's depth slope plus <c>Units</c> times
/// the smallest depth step of the target. Positive values push the surface away from the camera. (0, 0) is no offset.
/// </summary>
/// <param name="Factor">Multiplies the surface's largest depth change per pixel (the slope-scaled part).</param>
/// <param name="Units">Multiplies the smallest depth difference the depth buffer can resolve (the constant part).</param>
public readonly record struct PolygonOffset(float Factor, float Units);

/// <summary>Fixed-function state applied to a draw call. Scissor is in physical pixels, origin top-left.</summary>
/// <param name="Blend">How the draw's colour combines with the target's.</param>
/// <param name="Depth">Whether the draw tests against and writes the depth buffer.</param>
/// <param name="Cull">Which triangle faces are skipped.</param>
/// <param name="Scissor">The only rectangle drawn into; null for the whole target.</param>
/// <param name="ColorWrite">False to leave the target's colour (and alpha) untouched, writing depth only.</param>
/// <param name="Offset">A depth offset for the draw; the default is none.</param>
public readonly record struct RenderState(
    BlendMode Blend = BlendMode.Alpha,
    DepthMode Depth = DepthMode.None,
    CullMode Cull = CullMode.None,
    Rect? Scissor = null,
    bool ColorWrite = true,
    PolygonOffset Offset = default)
{
    // Kept inverted: new RenderState() and default(RenderState) are all zeroes, and they must write colour.
    private readonly bool _colorOff = !ColorWrite;

    /// <summary>False to leave the target's colour (and alpha) untouched, writing depth only.</summary>
    public bool ColorWrite { get => !_colorOff; init => _colorOff = !value; }
}
