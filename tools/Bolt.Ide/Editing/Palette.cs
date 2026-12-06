namespace Bolt.Ide;

using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;

/// <summary>The editor's colours: one set for a light background, one for a dark one.</summary>
public sealed record Palette(
    IBrush Keyword,
    IBrush Command,
    IBrush BoltCommand,
    IBrush ProgramName,
    IBrush String,
    IBrush Number,
    IBrush Comment,
    IBrush Label,
    IBrush Error,
    IBrush NotImplemented)
{
    public static Palette Light { get; } = new(
        Keyword: Brush(0x00, 0x33, 0xB3),
        Command: Brush(0x00, 0x6E, 0x7A),
        BoltCommand: Brush(0x8A, 0x3F, 0xB8),
        ProgramName: Brush(0x79, 0x5E, 0x26),
        String: Brush(0xA3, 0x15, 0x15),
        Number: Brush(0x09, 0x86, 0x58),
        Comment: Brush(0x6A, 0x73, 0x7D),
        Label: Brush(0xB0, 0x5A, 0x00),
        Error: Brush(0xE0, 0x1B, 0x1B),
        NotImplemented: Brush(0xD9, 0x8E, 0x04));

    public static Palette Dark { get; } = new(
        Keyword: Brush(0x56, 0x9C, 0xD6),
        Command: Brush(0x4E, 0xC9, 0xB0),
        BoltCommand: Brush(0xC5, 0x86, 0xC0),
        ProgramName: Brush(0xDC, 0xDC, 0xAA),
        String: Brush(0xCE, 0x91, 0x78),
        Number: Brush(0xB5, 0xCE, 0xA8),
        Comment: Brush(0x6A, 0x99, 0x55),
        Label: Brush(0xFF, 0xB8, 0x6C),
        Error: Brush(0xF4, 0x47, 0x47),
        NotImplemented: Brush(0xFF, 0xC1, 0x07));

    /// <summary>The set for the theme a control actually shows (its <c>ActualThemeVariant</c>).</summary>
    public static Palette For(ThemeVariant? variant) => variant == ThemeVariant.Dark ? Dark : Light;

    static ImmutableSolidColorBrush Brush(byte r, byte g, byte b) => new(Color.FromRgb(r, g, b));
}
