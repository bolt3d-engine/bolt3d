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

    /// <summary>The stand-in dark theme. Plan 3 replaces the values, not the keys.</summary>
    internal static readonly IReadOnlyDictionary<string, string> Dark = new Dictionary<string, string>
    {
        ["color"] = "#3a3f4b",
        ["text-color"] = "#f0f0f0",
        ["hover-color"] = "#4a5060",
        ["pressed-color"] = "#2a2e37",
        ["border-color"] = "#5a6070",
        ["focus-color"] = "#4c8bf5",
        ["fill-color"] = "#4c8bf5",
        ["radius"] = "6",
        ["border"] = "1",
        ["padding"] = "8",
        ["spacing"] = "6",
        ["font"] = "builtin 16",
        ["ground-color"] = "#00000000",
        ["scroll.padding"] = "0",
        ["panel.color"] = "#22252bdd",
        ["scale"] = "1",
    };

    /// <summary>The stand-in light theme: the dark theme's keys with light colours.</summary>
    internal static readonly IReadOnlyDictionary<string, string> Light = new Dictionary<string, string>
    {
        ["color"] = "#e2e5ea",
        ["text-color"] = "#1d2026",
        ["hover-color"] = "#d3d7de",
        ["pressed-color"] = "#c0c5ce",
        ["border-color"] = "#a3a9b5",
        ["focus-color"] = "#2f6fdb",
        ["fill-color"] = "#2f6fdb",
        ["radius"] = "6",
        ["border"] = "1",
        ["padding"] = "8",
        ["spacing"] = "6",
        ["font"] = "builtin 16",
        ["ground-color"] = "#00000000",
        ["scroll.padding"] = "0",
        ["panel.color"] = "#f5f6f8dd",
        ["scale"] = "1",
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
