using System.Runtime.InteropServices;

namespace Bolt;

/// <summary>8-bit RGBA colour with straight alpha. Memory layout is 4 bytes in the order R, G, B, A.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly record struct Color(byte R, byte G, byte B, byte A = 255)
{
    public static readonly Color White = new(255, 255, 255);
    public static readonly Color Black = new(0, 0, 0);
    public static readonly Color Transparent = new(0, 0, 0, 0);
    public static readonly Color Red = new(255, 0, 0);
    public static readonly Color Green = new(0, 255, 0);
    public static readonly Color Blue = new(0, 0, 255);
    public static readonly Color Yellow = new(255, 255, 0);
    public static readonly Color Magenta = new(255, 0, 255);
    public static readonly Color Cyan = new(0, 255, 255);
    public static readonly Color Gray = new(128, 128, 128);

    /// <summary>Builds a colour from 0xRRGGBBAA.</summary>
    public static Color FromRgba(uint rgba) =>
        new((byte)(rgba >> 24), (byte)(rgba >> 16), (byte)(rgba >> 8), (byte)rgba);

    /// <summary>Packs the colour as 0xRRGGBBAA.</summary>
    public uint ToRgba() => ((uint)R << 24) | ((uint)G << 16) | ((uint)B << 8) | A;

    public Color WithAlpha(byte a) => this with { A = a };
}
