namespace Bolt;

/// <summary>How a texture is sampled when scaled.</summary>
public enum TextureFilter { Nearest, Linear }

/// <summary>How a texture is sampled outside the 0..1 range.</summary>
public enum TextureWrap { Clamp, Repeat }

/// <summary>What one texel of a <see cref="Texture"/> holds.</summary>
public enum TextureFormat
{
    /// <summary>Red, green, blue and alpha, 8 bits each: every texture made from pixels or loaded from a file.</summary>
    Rgba8,

    /// <summary>
    /// Depth, 24 bits (with 8 bits of stencil beside it that are never read), as a render target's depth buffer stores it.
    /// A shader reads it through <c>sampler2D</c> (the depth in <c>.r</c>, 0 near to 1 far) or, with
    /// <see cref="Texture.Compare"/> on, through <c>sampler2DShadow</c>. It is sampled nearest with comparison off and
    /// linear with it on, whatever <see cref="Texture.Filter"/> says (OpenGL ES 3.0 cannot filter plain depth values),
    /// and has no mipmaps.
    /// </summary>
    Depth24,

    /// <summary>One 8-bit channel, read in <c>.r</c>.</summary>
    R8,

    /// <summary>Two 8-bit channels, read in <c>.rg</c>.</summary>
    Rg8,
}

/// <summary>What depth a <see cref="RenderTarget"/> has.</summary>
public enum RenderTargetDepth
{
    /// <summary>No depth: depth testing has nothing to test against.</summary>
    None,

    /// <summary>A depth buffer that drawing tests against but that cannot be sampled (as <c>depth: true</c> gives).</summary>
    Buffer,

    /// <summary>A <see cref="TextureFormat.Depth24"/> texture that drawing tests against and that a later draw can sample (<see cref="RenderTarget.DepthTexture"/>).</summary>
    Texture,
}
