namespace Bolt;

public enum BlendMode { None, Alpha, Additive, Multiply }

public enum DepthMode { None, Test, TestAndWrite }

public enum CullMode { None, Back, Front }

/// <summary>Fixed-function state applied to a draw call. Scissor is in physical pixels, origin top-left.</summary>
public readonly record struct RenderState(
    BlendMode Blend = BlendMode.Alpha,
    DepthMode Depth = DepthMode.None,
    CullMode Cull = CullMode.None,
    Rect? Scissor = null);
