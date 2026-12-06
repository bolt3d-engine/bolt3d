namespace Bolt.Ide.Core;

/// <summary>The two looks of the IDE.</summary>
public enum LookTheme { Light, Dark }

/// <summary>What a named value is: <c>#RRGGBB</c>, <c>Npx</c>, a plain number, or anything else (a font list).</summary>
public enum NameKind { Colour, Size, Number, Font }

/// <summary>A colour as three bytes.</summary>
public readonly record struct Rgb(byte R, byte G, byte B);

/// <summary>Four sides, in CSS order: top, right, bottom, left.</summary>
public readonly record struct Box(double Top, double Right, double Bottom, double Left);

/// <summary>Something in the style sheet that was skipped, and the line it was on.</summary>
public sealed record StyleWarning(int Line, string Text);

/// <summary>The properties one selector sets. A property the sheet does not set is null.</summary>
public sealed record StyleRule(Rgb? Color, Rgb? Background, Rgb? BorderColor, double? BorderRadius,
    string? FontFamily, double? FontSize, int? FontWeight, double? LineHeight, double? LetterSpacing,
    bool? Uppercase, Box? Padding, double? MarginTop, double? Gap)
{
    /// <summary>This rule, with each property it leaves out taken from <paramref name="other"/>.</summary>
    public StyleRule Or(StyleRule other) => new(Color ?? other.Color, Background ?? other.Background,
        BorderColor ?? other.BorderColor, BorderRadius ?? other.BorderRadius, FontFamily ?? other.FontFamily,
        FontSize ?? other.FontSize, FontWeight ?? other.FontWeight, LineHeight ?? other.LineHeight,
        LetterSpacing ?? other.LetterSpacing, Uppercase ?? other.Uppercase, Padding ?? other.Padding,
        MarginTop ?? other.MarginTop, Gap ?? other.Gap);
}

/// <summary>Contrast between two colours, as WCAG 2 defines it.</summary>
public static class Contrast
{
    /// <summary>The ratio of the lighter to the darker relative luminance, from 1 to 21.</summary>
    public static double Ratio(Rgb a, Rgb b)
    {
        double la = Luminance(a), lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    static double Luminance(Rgb c) => 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);

    static double Linear(byte v)
    {
        double s = v / 255.0;
        return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
    }
}
