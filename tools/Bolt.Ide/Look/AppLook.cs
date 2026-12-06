namespace Bolt.Ide;

// Usings inside the namespace: see Program.cs (the engine's Bolt.Window, Bolt.Key… would win otherwise).
using System.Collections.Concurrent;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Bolt.Ide.Core;

/// <summary>
/// The look of the app, from help.css. <see cref="Apply"/> turns the style sheet into application resources (a brush
/// per colour name and a value per help rule property, one set per theme), maps the colours onto Fluent's palette, and
/// adds one style per help rule. Controls refer to those with <c>DynamicResource</c> and style classes, so a theme
/// switch needs no code.
/// </summary>
/// <remarks>
/// Resource keys: <c>Look.&lt;name without --&gt;</c> for each named value (a brush for a colour, a
/// <see cref="FontFamily"/> for a font list, a double for a size), and <c>Look.rule.&lt;selector without .&gt;.&lt;property&gt;</c>
/// for each help rule property. Style classes: <c>help-&lt;selector without .&gt;</c>.
/// </remarks>
public sealed partial class AppLook
{
    /// <summary>The help rules, in the order help.css documents them.</summary>
    public static IReadOnlyList<string> HelpSelectors { get; } =
        ["body", "h1", "h2", "h3", "p", "a", "code", "pre", "li", "table", "th", "td", ".crumbs", ".mark", ".signature", ".run"];

    const double DefaultBodySize = 14;
    static readonly string[] genericFonts = ["system-ui", "sans-serif", "serif", "monospace", "ui-monospace", "cursive", "fantasy"];

    readonly ConcurrentDictionary<Rgb, IBrush> brushes = new();
    readonly ConcurrentDictionary<string, FontFamily> fonts = new();
    readonly Palette?[] palettes = new Palette?[2];

    public AppLook(StyleSheet sheet, string? problem = null)
    {
        Sheet = sheet;
        Problem = problem;
    }

    /// <summary>The look in use; the built-in sheet until the app loads help.css.</summary>
    public static AppLook Current { get; set; } = new(StyleSheet.BuiltIn);

    public StyleSheet Sheet { get; }

    /// <summary>What was wrong with help.css, for the status line at start; null when nothing was.</summary>
    public string? Problem { get; }

    /// <summary>The look of a theme variant: dark for Dark (and variants based on it), light for everything else.</summary>
    public static LookTheme ThemeOf(ThemeVariant? variant)
    {
        for (var v = variant; v is not null; v = v.InheritVariant)
            if (v == ThemeVariant.Dark)
                return LookTheme.Dark;
        return LookTheme.Light;
    }

    /// <summary>The variant the Theme setting asks for: "Light", "Dark", else the system's (Default).</summary>
    public static ThemeVariant VariantFor(string setting) =>
        string.Equals(setting, "Light", StringComparison.OrdinalIgnoreCase) ? ThemeVariant.Light
        : string.Equals(setting, "Dark", StringComparison.OrdinalIgnoreCase) ? ThemeVariant.Dark
        : ThemeVariant.Default;

    /// <summary>The colour named (like <c>--accent</c>) as an immutable brush; the same object each time.</summary>
    public IBrush Brush(string name, ThemeVariant? variant) => BrushOf(Sheet.Color(name, ThemeOf(variant)));

    /// <summary>The font list named (<c>--font-text</c>, <c>--font-code</c>).</summary>
    public FontFamily Font(string name) => FontOf(Sheet.Text(name, LookTheme.Light));

    /// <summary>Whether the rule upper-cases its text (Avalonia has no property for that: the view does it).</summary>
    public bool Uppercase(string selector, ThemeVariant? variant) => Sheet.Rule(selector, ThemeOf(variant)).Uppercase == true;

    /// <summary>The editor's colours for a theme, from the <c>--syntax-*</c>, <c>--error</c> and
    /// <c>--not-implemented</c> values.</summary>
    internal Palette EditorPalette(LookTheme theme) => palettes[(int)theme] ??= new Palette(
        Keyword: BrushOf(Sheet.Color("--syntax-keyword", theme)),
        Command: BrushOf(Sheet.Color("--syntax-command", theme)),
        BoltCommand: BrushOf(Sheet.Color("--syntax-bolt", theme)),
        ProgramName: BrushOf(Sheet.Color("--syntax-name", theme)),
        String: BrushOf(Sheet.Color("--syntax-string", theme)),
        Number: BrushOf(Sheet.Color("--syntax-number", theme)),
        Comment: BrushOf(Sheet.Color("--syntax-comment", theme)),
        Label: BrushOf(Sheet.Color("--syntax-label", theme)),
        Error: BrushOf(Sheet.Color("--error", theme)),
        NotImplemented: BrushOf(Sheet.Color("--not-implemented", theme)));

    /// <summary>Puts this look into the application: theme resources, Fluent's palette and the help styles
    /// (<see cref="AppliedHelpStyles"/>), in place of what an earlier call put there.</summary>
    /// <remarks>A second call does not refresh the brushes Fluent has already built from its palette: they may keep
    /// the first look's colours. The app calls this once, at start.</remarks>
    public void Apply(Application app)
    {
        var merged = app.Resources.MergedDictionaries;
        foreach (var old in merged.OfType<LookResources>().ToList())
            merged.Remove(old);
        merged.Add(BuildResources());

        foreach (var old in app.Styles.OfType<LookStyles>().ToList())
            app.Styles.Remove(old);
        app.Styles.Add(BuildHelpStyles());    // a new copy: styles belong to one application

        if (app.Styles.OfType<FluentTheme>().FirstOrDefault() is { } fluent)
        {
            fluent.Palettes[ThemeVariant.Light] = FluentPalette(LookTheme.Light);
            fluent.Palettes[ThemeVariant.Dark] = FluentPalette(LookTheme.Dark);
        }
    }

    /// <summary>The help styles <see cref="Apply"/> put in the application: one entry per help rule, in the order of
    /// <see cref="HelpSelectors"/>, holding the styles of the class <c>help-&lt;selector&gt;</c>, one for each kind of
    /// control a page is drawn with (<c>:is(TextBlock).help-h1</c>, <c>:is(Border).help-h1</c>…), setting what the
    /// rule sets from the theme resources. Null before <see cref="Apply"/>.</summary>
    /// <remarks>Flat selectors, not one <c>.help-h1</c> style with nested ones: nested styles built in code matched
    /// controls without the class (Avalonia 11.3).</remarks>
    internal static Styles? AppliedHelpStyles(Application app) => app.Styles.OfType<LookStyles>().LastOrDefault();

    // ---- Resources -----------------------------------------------------------------------------------------------

    sealed class LookResources : ResourceDictionary;

    sealed class LookStyles : Styles;

    static string NameKey(string name) => "Look." + name.TrimStart('-');

    static string RuleKey(string selector, string property) => $"Look.rule.{selector.TrimStart('.')}.{property}";

    LookResources BuildResources()
    {
        var resources = new LookResources();
        foreach (var theme in new[] { LookTheme.Light, LookTheme.Dark })
        {
            var dictionary = new ResourceDictionary();
            foreach (var name in Sheet.Names)
                dictionary[NameKey(name)] = NamedValue(name, theme);
            foreach (var selector in HelpSelectors)
                foreach (var (property, value) in RuleValues(selector, theme))
                    dictionary[RuleKey(selector, property)] = value;
            resources.ThemeDictionaries[theme == LookTheme.Dark ? ThemeVariant.Dark : ThemeVariant.Light] = dictionary;
        }
        return resources;
    }

    /// <summary>The resource of a name, of the kind the built-in sheet gives the name (a colour stays a brush whatever
    /// the file says), read through the sheet's getters, which fall back to the built-in value.</summary>
    object NamedValue(string name, LookTheme theme) => Sheet.Kind(name, theme) switch
    {
        NameKind.Colour => BrushOf(Sheet.Color(name, theme)),
        NameKind.Size or NameKind.Number => Sheet.Number(name, theme),
        _ => FontOf(Sheet.Text(name, theme)),
    };

    /// <summary>The Avalonia values of one rule's properties, by CSS property name.</summary>
    IEnumerable<(string Property, object Value)> RuleValues(string selector, LookTheme theme)
    {
        var rule = Sheet.Rule(selector, theme);
        if (rule.Color is { } color) yield return ("color", BrushOf(color));
        if (rule.Background is { } background) yield return ("background", BrushOf(background));
        if (rule.BorderColor is { } border) yield return ("border-color", BrushOf(border));
        if (rule.BorderRadius is { } radius) yield return ("border-radius", new CornerRadius(radius));
        if (rule.FontFamily is { } family) yield return ("font-family", FontOf(family));
        if (rule.FontSize is { } size) yield return ("font-size", size);
        if (rule.FontWeight is { } weight) yield return ("font-weight", (FontWeight)weight);
        if (rule.LineHeight is { } factor)
            yield return ("line-height", factor * (rule.FontSize ?? Sheet.Rule("body", theme).FontSize ?? DefaultBodySize));
        if (rule.LetterSpacing is { } spacing) yield return ("letter-spacing", spacing);
        if (rule.Padding is { } p) yield return ("padding", new Thickness(p.Left, p.Top, p.Right, p.Bottom));
        if (rule.MarginTop is { } top) yield return ("margin-top", new Thickness(0, top, 0, 0));
        if (rule.Gap is { } gap) yield return ("gap", gap);
    }

    // ---- Help styles ---------------------------------------------------------------------------------------------

    /// <summary>Which Avalonia property each CSS property sets, per kind of control (and for runs of text). Containers
    /// set the text properties that their content inherits.</summary>
    static readonly (Type Kind, Dictionary<string, AvaloniaProperty> Properties)[] kinds =
    [
        (typeof(TextBlock), new()    // and SelectableTextBlock, which is one
        {
            ["color"] = TextBlock.ForegroundProperty,
            ["background"] = TextBlock.BackgroundProperty,
            ["font-family"] = TextBlock.FontFamilyProperty,
            ["font-size"] = TextBlock.FontSizeProperty,
            ["font-weight"] = TextBlock.FontWeightProperty,
            ["line-height"] = TextBlock.LineHeightProperty,
            ["letter-spacing"] = TextBlock.LetterSpacingProperty,
            ["padding"] = TextBlock.PaddingProperty,
            ["margin-top"] = Layoutable.MarginProperty,
        }),
        (typeof(Border), new()
        {
            ["color"] = TextElement.ForegroundProperty,
            ["background"] = Border.BackgroundProperty,
            ["border-color"] = Border.BorderBrushProperty,
            ["border-radius"] = Border.CornerRadiusProperty,
            ["font-family"] = TextElement.FontFamilyProperty,
            ["font-size"] = TextElement.FontSizeProperty,
            ["font-weight"] = TextElement.FontWeightProperty,
            ["line-height"] = TextBlock.LineHeightProperty,    // attached and inherited, like the text properties
            ["padding"] = Border.PaddingProperty,
            ["margin-top"] = Layoutable.MarginProperty,
        }),
        (typeof(Button), new()
        {
            ["color"] = TemplatedControl.ForegroundProperty,
            ["background"] = TemplatedControl.BackgroundProperty,
            ["border-color"] = TemplatedControl.BorderBrushProperty,
            ["border-radius"] = TemplatedControl.CornerRadiusProperty,
            ["font-family"] = TemplatedControl.FontFamilyProperty,
            ["font-size"] = TemplatedControl.FontSizeProperty,
            ["font-weight"] = TemplatedControl.FontWeightProperty,
            ["padding"] = TemplatedControl.PaddingProperty,
            ["margin-top"] = Layoutable.MarginProperty,
        }),
        (typeof(Avalonia.Controls.Documents.Inline), new()    // a run of text inside a text block (inline code)
        {
            ["color"] = TextElement.ForegroundProperty,
            ["background"] = TextElement.BackgroundProperty,
            ["font-family"] = TextElement.FontFamilyProperty,
            ["font-size"] = TextElement.FontSizeProperty,
            ["font-weight"] = TextElement.FontWeightProperty,
        }),
        (typeof(StackPanel), new()
        {
            ["color"] = TextElement.ForegroundProperty,
            ["background"] = Panel.BackgroundProperty,
            ["font-family"] = TextElement.FontFamilyProperty,
            ["font-size"] = TextElement.FontSizeProperty,
            ["font-weight"] = TextElement.FontWeightProperty,
            ["margin-top"] = Layoutable.MarginProperty,
            ["gap"] = StackPanel.SpacingProperty,
        }),
    ];

    LookStyles BuildHelpStyles()
    {
        var styles = new LookStyles();
        foreach (var selector in HelpSelectors)
        {
            // A property the rule sets in either theme; a theme without it leaves the control's own default.
            var set = RuleValues(selector, LookTheme.Light).Concat(RuleValues(selector, LookTheme.Dark))
                .Select(v => v.Property).ToHashSet();
            var className = "help-" + selector.TrimStart('.');
            var rule = new Styles();
            foreach (var (kind, properties) in kinds)
            {
                var child = new Style(x => x.Is(kind).Class(className));
                foreach (var (css, property) in properties)
                {
                    if (!set.Contains(css))
                        continue;
                    child.Setters.Add(new Setter(property, new DynamicResourceExtension(RuleKey(selector, css))));
                    if (css == "border-color")
                        child.Setters.Add(new Setter(kind == typeof(Border) ? Border.BorderThicknessProperty : TemplatedControl.BorderThicknessProperty, new Thickness(1)));
                }
                if (child.Setters.Count > 0)
                    rule.Add(child);
                // The first block of its container sits at the container's own edge: the gap above it is the
                // container's (the page's gap above a list, not the gap and the first item's margin-top).
                if (set.Contains("margin-top") && properties.ContainsKey("margin-top"))
                    rule.Add(new Style(x => x.Is(kind).Class(className).NthChild(0, 1))
                    {
                        Setters = { new Setter(Layoutable.MarginProperty, new Thickness(0)) },
                    });
            }
            styles.Add(rule);
        }
        return styles;
    }

    // ---- Fluent --------------------------------------------------------------------------------------------------

    /// <summary>Fluent's palette from the named values, so standard controls (menus, scroll bars, text boxes…) take
    /// the sheet's colours too.</summary>
    ColorPaletteResources FluentPalette(LookTheme theme)
    {
        Color C(string name) => ColorOf(Sheet.Color(name, theme));
        Color chrome = C("--chrome"), line = C("--line"), text = C("--text"), muted = C("--text-muted");
        return new ColorPaletteResources
        {
            Accent = C("--accent"),
            RegionColor = C("--panel"),
            AltHigh = C("--editor"),
            AltMediumHigh = chrome,
            AltMedium = chrome,
            AltMediumLow = chrome,
            AltLow = chrome,
            ChromeLow = chrome,
            ChromeMedium = chrome,
            ChromeMediumLow = chrome,
            ChromeHigh = line,
            BaseLow = line,
            ListLow = line,
            ListMedium = C("--selected"),
            BaseHigh = text,
            BaseMediumHigh = text,
            BaseMedium = muted,
            BaseMediumLow = muted,
            ChromeAltLow = text,
            ErrorText = C("--error"),
        };
    }

    // ---- Values --------------------------------------------------------------------------------------------------

    static Color ColorOf(Rgb rgb) => Color.FromRgb(rgb.R, rgb.G, rgb.B);

    IBrush BrushOf(Rgb rgb) => brushes.GetOrAdd(rgb, c => new ImmutableSolidColorBrush(ColorOf(c)));

    /// <summary>A CSS font list as an Avalonia one: CSS's generic names (sans-serif, monospace…) are left out, Avalonia
    /// falls back to its default font by itself.</summary>
    FontFamily FontOf(string list) => fonts.GetOrAdd(list, l =>
    {
        var names = l.Split(',').Select(n => n.Trim().Trim('"', '\''))
            .Where(n => n.Length > 0 && !genericFonts.Contains(n, StringComparer.OrdinalIgnoreCase)).ToList();
        return names.Count == 0 ? FontFamily.Default : new FontFamily(string.Join(", ", names));
    });
}
