using System.Globalization;

namespace Bolt.Ui;

/// <summary>The names a theme knows, the forms of its values, and the values of the built-in themes.</summary>
public static class ThemeValues
{
    /// <summary>The controls a theme key can name.</summary>
    public static IReadOnlySet<string> Controls { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "button", "checkbox", "slider", "textfield", "label", "panel", "progress", "spinner", "scroll", "image", "row",
        "column", "grid",
    };

    /// <summary>The properties a theme key can name, with a control or without one.</summary>
    public static IReadOnlySet<string> Properties { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "color", "text-color", "hover-color", "pressed-color", "border-color", "focus-color", "fill-color",
        "ground-color", "radius", "border", "padding", "spacing", "font", "image", "sound",
    };

    /// <summary>The key of the theme's scale. It is global only.</summary>
    public const string ScaleKey = "scale";

    /// <summary>The font name that means Bolt's built-in font.</summary>
    public const string BuiltinFont = "builtin";

    /// <summary>The font name that means the GUI's embedded font, Inter, regular.</summary>
    public const string GuiFont = "gui";

    /// <summary>The font name that means the GUI's embedded font, Inter, semi-bold.</summary>
    public const string GuiSemiboldFont = "gui-semibold";

    internal enum Kind { Color, Number, Font, Image, Sound, Scale }

    internal static Kind KindOf(string property) => property switch
    {
        "radius" or "border" or "padding" or "spacing" => Kind.Number,
        "font" => Kind.Font,
        "image" => Kind.Image,
        "sound" => Kind.Sound,
        ScaleKey => Kind.Scale,
        _ => Kind.Color,
    };

    /// <summary>The dark built-in theme, the default: the look approved on 2026-12-15 (graphite neutrals, one
    /// steel-blue accent, Inter). Its text keeps a contrast of 4.5:1 or more on every ground it is drawn on.</summary>
    internal static readonly IReadOnlyDictionary<string, string> Dark = new Dictionary<string, string>
    {
        ["color"] = "#262b33",
        ["text-color"] = "#e6e8eb",
        ["hover-color"] = "#2f3540",
        ["pressed-color"] = "#1d2128",
        ["border-color"] = "#3a404b",
        ["focus-color"] = "#7fa7d6",
        ["fill-color"] = "#3f72ab",
        ["ground-color"] = "#00000000",
        ["radius"] = "4",
        ["border"] = "1",
        ["padding"] = "10",
        ["spacing"] = "8",
        ["font"] = "gui 16",
        ["scale"] = "1",

        ["panel.color"] = "#16191ef0",
        ["panel.border-color"] = "#2c313a",
        ["panel.padding"] = "24",
        ["panel.spacing"] = "14",

        ["label.muted.text-color"] = "#9aa3ad",
        ["label.muted.font"] = "gui-semibold 13",
        ["label.title.font"] = "gui-semibold 22",

        ["button.font"] = "gui-semibold 15",
        ["button.primary.color"] = "#3f72ab",
        ["button.primary.hover-color"] = "#3a699d",
        ["button.primary.pressed-color"] = "#356090",
        ["button.primary.text-color"] = "#ffffff",
        ["button.danger.color"] = "#a4433a",
        ["button.danger.hover-color"] = "#973e35",
        ["button.danger.pressed-color"] = "#8a3831",
        ["button.danger.text-color"] = "#f2e9e7",

        ["textfield.color"] = "#0f1114",
        ["textfield.fill-color"] = "#3f72ab80",

        ["slider.color"] = "#2c313a",
        ["progress.color"] = "#2c313a",

        ["spinner.color"] = "#9aa3ad4d",
        ["spinner.text-color"] = "#9aa3ad",

        ["scroll.color"] = "#2c313a",
        ["scroll.hover-color"] = "#9aa3ad",
        ["scroll.ground-color"] = "#0f1114",
        ["scroll.border-color"] = "#2c313a",
        ["scroll.padding"] = "4",
        ["scroll.radius"] = "2",
    };

    /// <summary>The light built-in theme: the dark theme's keys with the approved light values.</summary>
    internal static readonly IReadOnlyDictionary<string, string> Light = new Dictionary<string, string>
    {
        ["color"] = "#ffffff",
        ["text-color"] = "#1c1f24",
        ["hover-color"] = "#eef0f3",
        ["pressed-color"] = "#e2e5ea",
        ["border-color"] = "#c9ced6",
        ["focus-color"] = "#2f5f96",
        ["fill-color"] = "#2f5f96",
        ["ground-color"] = "#00000000",
        ["radius"] = "4",
        ["border"] = "1",
        ["padding"] = "10",
        ["spacing"] = "8",
        ["font"] = "gui 16",
        ["scale"] = "1",

        ["panel.color"] = "#f4f5f7f5",
        ["panel.border-color"] = "#c9ced6",
        ["panel.padding"] = "24",
        ["panel.spacing"] = "14",

        ["label.muted.text-color"] = "#5a626d",
        ["label.muted.font"] = "gui-semibold 13",
        ["label.title.font"] = "gui-semibold 22",

        ["button.font"] = "gui-semibold 15",
        ["button.primary.color"] = "#2f5f96",
        ["button.primary.hover-color"] = "#2a5687",
        ["button.primary.pressed-color"] = "#264d79",
        ["button.primary.text-color"] = "#ffffff",
        ["button.danger.color"] = "#a3392f",
        ["button.danger.hover-color"] = "#96342b",
        ["button.danger.pressed-color"] = "#8a3028",
        ["button.danger.text-color"] = "#ffffff",

        ["textfield.color"] = "#ffffff",
        ["textfield.fill-color"] = "#2f5f9640",

        ["slider.color"] = "#d5d9df",
        ["progress.color"] = "#d5d9df",

        ["spinner.color"] = "#5a626d4d",
        ["spinner.text-color"] = "#5a626d",

        ["scroll.color"] = "#d5d9df",
        ["scroll.hover-color"] = "#5a626d",
        ["scroll.ground-color"] = "#ffffff",
        ["scroll.border-color"] = "#c9ced6",
        ["scroll.padding"] = "4",
        ["scroll.radius"] = "2",
    };

    /// <summary>Splits a key into control, class and property, or gives the reason it is refused.</summary>
    internal static string? SplitKey(string key, out string? control, out string? cls, out string property)
    {
        control = null;
        cls = null;
        property = "";
        string[] parts = key.Split('.');
        if (parts.Length > 3)
            return "a key is control.class.property at most";
        foreach (string part in parts)
            if (!IsName(part))
                return $"\"{part}\" is not a name (letters, digits, - and _)";
        property = parts[^1];
        if (parts.Length == 1)
            return property == ScaleKey || Properties.Contains(property) ? null : $"unknown property \"{property}\"";
        control = parts[0];
        if (parts.Length == 3)
            cls = parts[1];
        if (!Controls.Contains(control))
            return $"unknown control \"{control}\"";
        if (property == ScaleKey)
            return "scale is a global key only";
        return Properties.Contains(property) ? null : $"unknown property \"{property}\"";
    }

    static bool IsName(string s) =>
        s.Length > 0 && s.All(c => char.IsAsciiLetterOrDigit(c) || c == '-' || c == '_');

    /// <summary>Checks a value against the form its property takes; null when it is good, else the reason.</summary>
    internal static string? Check(string property, string value) => KindOf(property) switch
    {
        Kind.Color => TryColor(value, out _) ? null : $"\"{value}\" is not a colour (#rgb, #rrggbb or #rrggbbaa)",
        Kind.Number => TryNumber(value, out _) ? null : $"\"{value}\" is not a number of 0 or more",
        Kind.Font => TryFont(value, out _) ? null : $"\"{value}\" is not a font name followed by a size",
        Kind.Image => TryImage(value, out _) ? null : $"\"{value}\" is not an image path followed by a border width",
        Kind.Sound => value.Length > 0 ? null : "a sound needs a path",
        _ => TryNumber(value, out float s) && s >= 0.25f && s <= 4f
            ? null
            : $"\"{value}\" is not a scale from 0.25 to 4",
    };

    internal static bool TryColor(string s, out Color color)
    {
        color = default;
        if (s.Length is not (4 or 7 or 9) || s[0] != '#')
            return false;
        if (!uint.TryParse(s.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint v))
            return false;
        color = s.Length switch
        {
            4 => new Color(Twice(v >> 8), Twice(v >> 4), Twice(v)),
            7 => Color.FromRgba(v << 8 | 0xff),
            _ => Color.FromRgba(v),
        };
        return true;
    }

    static byte Twice(uint nibble) => (byte)((nibble & 0xf) * 0x11);

    internal static bool TryNumber(string s, out float number)
    {
        bool ok = float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out number)
                  && float.IsFinite(number) && number >= 0;
        if (!ok)
            number = 0;
        return ok;
    }

    internal static bool TryFont(string s, out FontSpec font)
    {
        font = default;
        if (!SplitLastWord(s, out string name, out string size) || !TryNumber(size, out float n) || n <= 0)
            return false;
        font = new FontSpec(name, n);
        return true;
    }

    internal static bool TryImage(string s, out ImageSpec image)
    {
        image = default;
        if (!SplitLastWord(s, out string path, out string border)
            || !int.TryParse(border, NumberStyles.None, CultureInfo.InvariantCulture, out int n))
            return false;
        image = new ImageSpec(path, n);
        return true;
    }

    static bool SplitLastWord(string s, out string head, out string last)
    {
        int space = s.LastIndexOfAny([' ', '\t']);
        head = space < 0 ? "" : s[..space].TrimEnd();
        last = space < 0 ? s : s[(space + 1)..];
        return head.Length > 0 && last.Length > 0;
    }
}
