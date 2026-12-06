namespace Bolt.Ide;

using Avalonia.Media;
using Avalonia.Styling;
using Bolt.Ide.Core;

/// <summary>The editor's colours: one set for the light theme, one for the dark one, from the style sheet
/// (<see cref="AppLook.Current"/>).</summary>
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
    public static Palette Light => AppLook.Current.EditorPalette(LookTheme.Light);

    public static Palette Dark => AppLook.Current.EditorPalette(LookTheme.Dark);

    /// <summary>The set for the theme a control actually shows (its <c>ActualThemeVariant</c>).</summary>
    public static Palette For(ThemeVariant? variant) => AppLook.Current.EditorPalette(AppLook.ThemeOf(variant));
}
