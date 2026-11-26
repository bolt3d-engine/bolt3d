using System.Numerics;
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

    /// <summary>R, G, B as 0..1 (each divided by 255); alpha left out.</summary>
    internal Vector3 ToRgb() => new(R / 255f, G / 255f, B / 255f);

    /// <summary>An opaque colour from 0..1 channels: each clamped to 0..1, then rounded to 8 bits.</summary>
    internal static Color FromRgb(Vector3 rgb) => new(Channel(rgb.X), Channel(rgb.Y), Channel(rgb.Z));

    private static byte Channel(float c) => (byte)MathF.Round(Math.Clamp(c, 0f, 1f) * 255);
}
