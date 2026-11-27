namespace Bolt.Scene;

/// <summary>
/// How a <see cref="WorldTexture"/> is made and drawn: Blitz3D's <c>CreateTexture</c>/<c>LoadTexture</c> flags, same
/// numbers. A value outside the named bits is kept as given (Blitz3D keeps the whole int) and has no effect.
/// </summary>
[Flags]
public enum TextureFlags
{
    None = 0,

    /// <summary>The texture has colour (Blitz3D adds it to every file it loads).</summary>
    Color = 0x1,

    /// <summary>The texture has an alpha channel and blends with it.</summary>
    Alpha = 0x2,

    /// <summary>Black pixels are transparent (alpha tested); adds <see cref="Color"/> and <see cref="Alpha"/>.</summary>
    Masked = 0x4,

    /// <summary>Mipmapped (Blitz3D adds it to every file it loads; Bolt always mipmaps).</summary>
    Mipmap = 0x8,

    /// <summary>The U coordinate is clamped instead of repeating.</summary>
    ClampU = 0x10,

    /// <summary>The V coordinate is clamped instead of repeating.</summary>
    ClampV = 0x20,

    /// <summary>Spherical environment mapping.</summary>
    SphereMap = 0x40,

    /// <summary>A cube map: six square faces per frame (<see cref="WorldTexture.IsCube"/>); a loaded image holds
    /// them side by side in one row.</summary>
    CubeMap = 0x80,

    /// <summary>Kept in video memory in Blitz3D; no effect in Bolt.</summary>
    VideoMemory = 0x100,

    /// <summary>Forced to high colour in Blitz3D; no effect in Bolt.</summary>
    HighColor = 0x200,
}
