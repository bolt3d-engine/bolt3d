namespace Bolt.Ide.Core;

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// The look of the IDE, read from docs/help/help.css: named values for the light and the dark theme, and rules for
/// the parts of a help page. Only a small subset of CSS is understood; anything else is skipped and listed in
/// <see cref="Warnings"/>. Reading never throws.
/// </summary>
public sealed partial class StyleSheet
{
    static readonly string[] selectors =
        ["body", "h1", "h2", "h3", "p", "a", "code", "pre", "li", "table", "th", "td", ".crumbs", ".mark", ".signature", ".run"];

    static readonly string[] properties =
    [
        "color", "background", "border-color", "border-radius", "font-family", "font-size", "font-weight",
        "line-height", "letter-spacing", "text-transform", "padding", "margin-top", "gap",
    ];

    const int VarDepth = 8;
    static readonly Rgb grey = new(0x80, 0x80, 0x80);
    static readonly StyleRule emptyRule = new(null, null, null, null, null, null, null, null, null, null, null, null, null);

    /// <summary>The range of each size or number property, both ends allowed. A value outside is warned about and left
    /// out, so the built-in value fills in.</summary>
    static readonly Dictionary<string, (double Min, double Max, string Unit)> ranges = new()
    {
        ["font-size"] = (6, 96, "px"),
        ["line-height"] = (0.8, 4, ""),
        ["padding"] = (0, 200, "px"),
        ["margin-top"] = (0, 200, "px"),
        ["gap"] = (0, 200, "px"),
        ["border-radius"] = (0, 999, "px"),
        ["letter-spacing"] = (-5, 20, "px"),
        ["font-weight"] = (100, 900, ""),
    };

    // The built-in sheet is read without the kind check, which needs the built-in sheet.
    static readonly Lazy<StyleSheet> builtIn = new(() => new Reader(BuiltInText, null).Read());
    static readonly Lazy<string> builtInText = new(ReadEmbedded);
    static readonly Lazy<Dictionary<string, NameKind>> builtInKinds =
        new(() => BuiltIn.names[0].ToDictionary(n => n.Key, n => KindOf(n.Value)));

    readonly Dictionary<string, string>[] names;
    readonly Dictionary<string, StyleRule>[] rules;

    StyleSheet(Dictionary<string, string>[] names, Dictionary<string, StyleRule>[] rules, IReadOnlyList<StyleWarning> warnings)
    {
        this.names = names;
        this.rules = rules;
        Warnings = warnings;
    }

    /// <summary>Everything in the text that was skipped, with its line.</summary>
    public IReadOnlyList<StyleWarning> Warnings { get; }

    /// <summary>The embedded copy of help.css.</summary>
    public static string BuiltInText => builtInText.Value;

    /// <summary>The embedded copy of help.css, read.</summary>
    public static StyleSheet BuiltIn => builtIn.Value;

    /// <summary>All names in either theme, like <c>--chrome</c>.</summary>
    public IReadOnlyCollection<string> Names => names[0].Keys.Union(names[1].Keys).ToList();

    /// <summary>Reads the text. Never throws. A name the built-in sheet has must have a value of the same kind.</summary>
    public static StyleSheet Parse(string css) => new Reader(css ?? "", builtInKinds.Value).Read();

    /// <summary>
    /// Reads the file, and fills each name and rule property it lacks from the built-in sheet. <paramref name="problem"/>
    /// is null when all is well, else one line for the status line.
    /// </summary>
    public static StyleSheet Load(string? path, out string? problem)
    {
        if (path is null || !File.Exists(path))
        {
            problem = "help.css: not found, built-in values used";
            return BuiltIn;
        }
        string text;
        try
        {
            text = File.ReadAllText(path, Encoding.UTF8);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            problem = "help.css: cannot be read, built-in values used";
            return BuiltIn;
        }
        var sheet = Parse(text);
        problem = sheet.Warnings.Count == 0 ? null : $"help.css: {sheet.Warnings.Count} problems, built-in values used where needed";
        return sheet.WithFallback(BuiltIn);
    }

    /// <summary>Whether the theme has a value for the name, itself or by falling back to light.</summary>
    public bool Has(string name, LookTheme theme) => names[(int)theme].ContainsKey(name);

    /// <summary>The colour named. Unknown or not a colour: the built-in one, and if that fails too, mid grey.</summary>
    public Rgb Color(string name, LookTheme theme)
    {
        if (names[(int)theme].TryGetValue(name, out var text) && TryHex(text, out var rgb)) return rgb;
        if (!ReferenceEquals(this, BuiltIn)) return BuiltIn.Color(name, theme);
        return grey;
    }

    /// <summary>The text of the name, such as a font list. Unknown: empty.</summary>
    public string Text(string name, LookTheme theme)
    {
        if (names[(int)theme].TryGetValue(name, out var text)) return text;
        if (!ReferenceEquals(this, BuiltIn) && BuiltIn.names[(int)theme].TryGetValue(name, out text)) return text;
        return "";
    }

    /// <summary>What the name holds: the kind of the built-in value when the built-in sheet has the name (a value of
    /// another kind never gets in), else the kind of this sheet's own value.</summary>
    public NameKind Kind(string name, LookTheme theme) =>
        builtInKinds.Value.TryGetValue(name, out var kind) ? kind : KindOf(Text(name, theme));

    /// <summary>The size or number named, <c>px</c> left off. Unknown or not a number: 0.</summary>
    public double Number(string name, LookTheme theme)
    {
        var text = Text(name, theme);
        return TryPx(text, out var px) ? px : TryNumber(text, out var number) ? number : 0;
    }

    /// <summary>The kind of a value as written.</summary>
    public static NameKind KindOf(string value) =>
        HexColor().IsMatch(value) ? NameKind.Colour
        : PxValue().IsMatch(value) ? NameKind.Size
        : PlainNumber().IsMatch(value) ? NameKind.Number
        : NameKind.Font;

    static string Describe(NameKind kind) => kind switch
    {
        NameKind.Colour => "a colour (#RGB or #RRGGBB)",
        NameKind.Size => "a size in px",
        NameKind.Number => "a number",
        _ => "a font list",
    };

    /// <summary>The rule of a selector for the theme, <c>var()</c> resolved. Unknown selector: all properties null.</summary>
    public StyleRule Rule(string selector, LookTheme theme) =>
        rules[(int)theme].TryGetValue(selector, out var rule) ? rule : emptyRule;

    /// <summary>A sheet with this sheet's values, and the fallback's wherever this one has none.</summary>
    public StyleSheet WithFallback(StyleSheet fallback)
    {
        var mergedNames = new[] { new Dictionary<string, string>(), new Dictionary<string, string>() };
        var mergedRules = new[] { new Dictionary<string, StyleRule>(), new Dictionary<string, StyleRule>() };
        for (int t = 0; t < 2; t++)
        {
            foreach (var (k, v) in fallback.names[t]) mergedNames[t][k] = v;
            foreach (var (k, v) in names[t]) mergedNames[t][k] = v;
            foreach (var (k, v) in fallback.rules[t]) mergedRules[t][k] = v;
            foreach (var (k, v) in rules[t])
                mergedRules[t][k] = fallback.rules[t].TryGetValue(k, out var other) ? v.Or(other) : v;
        }
        return new StyleSheet(mergedNames, mergedRules, Warnings);
    }

    static string ReadEmbedded()
    {
        using var stream = typeof(StyleSheet).Assembly.GetManifestResourceStream("help.css");
        if (stream is null) return "";
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd().TrimStart('\uFEFF');
    }

    static bool TryHex(string text, out Rgb rgb)
    {
        rgb = default;
        if (!HexColor().IsMatch(text)) return false;
        string h = text[1..];
        if (h.Length == 3) h = string.Concat(h.Select(c => new string(c, 2)));
        rgb = new Rgb(Convert.ToByte(h[..2], 16), Convert.ToByte(h.Substring(2, 2), 16), Convert.ToByte(h.Substring(4, 2), 16));
        return true;
    }

    static bool TryPx(string text, out double value)
    {
        value = 0;
        return PxValue().IsMatch(text) && double.TryParse(text[..^2], NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    static bool TryNumber(string text, out double value)
    {
        value = 0;
        return PlainNumber().IsMatch(text) && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    [GeneratedRegex(@"^#([0-9a-fA-F]{3}|[0-9a-fA-F]{6})$")] private static partial Regex HexColor();
    [GeneratedRegex(@"^-?\d+(\.\d+)?px$")] private static partial Regex PxValue();
    [GeneratedRegex(@"^\d+(\.\d+)?$")] private static partial Regex PlainNumber();
    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9 \-_'"",]*$")] private static partial Regex FontList();
    [GeneratedRegex(@"^var\(\s*(--[A-Za-z0-9_\-]+)\s*\)$")] private static partial Regex VarCall();
    [GeneratedRegex(@"\s+")] private static partial Regex Spaces();

    /// <summary>One run over the text: collects raw names and rules, then resolves them for both themes.</summary>
    sealed class Reader
    {
        readonly string text;
        readonly List<int> lineEnds = [];
        readonly List<StyleWarning> warnings = [];
        readonly Dictionary<string, (string Value, int Line)>[] rawNames = [new(), new()];
        readonly Dictionary<string, Dictionary<string, (string Value, int Line)>>[] rawRules = [new(), new()];
        readonly Dictionary<string, NameKind>? kinds;

        /// <param name="kinds">The kind each known name must have; null for none.</param>
        public Reader(string css, Dictionary<string, NameKind>? kinds)
        {
            this.kinds = kinds;
            text = Clean(css);
            for (int i = 0; i < text.Length; i++)
                if (text[i] == '\n') lineEnds.Add(i);
        }

        public StyleSheet Read()
        {
            Blocks(0, text.Length, dark: false);
            var names = new[] { new Dictionary<string, string>(), new Dictionary<string, string>() };
            var rules = new[] { new Dictionary<string, StyleRule>(), new Dictionary<string, StyleRule>() };
            for (int t = 0; t < 2; t++)
            {
                var theme = (LookTheme)t;
                foreach (var name in rawNames[0].Keys.Union(rawNames[1].Keys))
                {
                    if (!RawName(name, theme, out var raw)) continue;
                    var value = Resolve(raw.Value, theme, raw.Line);
                    if (value is null) continue;
                    if (!ValidNameValue(value)) { Warn(raw.Line, $"value of {name} is not supported"); continue; }
                    if (kinds is not null && kinds.TryGetValue(name, out var kind) && KindOf(value) != kind)
                    {
                        Warn(raw.Line, $"{name} must be {Describe(kind)}, not '{Short(value)}'");
                        continue;
                    }
                    names[t][name] = value;
                }
                foreach (var selector in rawRules[0].Keys.Union(rawRules[1].Keys))
                {
                    var merged = new Dictionary<string, (string Value, int Line)>();
                    if (rawRules[0].TryGetValue(selector, out var light)) foreach (var (k, v) in light) merged[k] = v;
                    if (theme == LookTheme.Dark && rawRules[1].TryGetValue(selector, out var dark)) foreach (var (k, v) in dark) merged[k] = v;
                    if (merged.Count == 0 && theme == LookTheme.Light) continue;
                    rules[t][selector] = BuildRule(selector, merged, theme);
                }
            }
            var distinct = warnings.DistinctBy(w => (w.Line, w.Text)).OrderBy(w => w.Line).ToList();
            return new StyleSheet(names, rules, distinct);
        }

        static string Clean(string css)
        {
            var sb = new StringBuilder(css.Length);
            css = css.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\uFEFF", "");
            for (int i = 0; i < css.Length; i++)
            {
                if (css[i] == '/' && i + 1 < css.Length && css[i + 1] == '*')
                {
                    int end = css.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    int stop = end < 0 ? css.Length : end + 2;
                    for (int j = i; j < stop; j++) sb.Append(css[j] == '\n' ? '\n' : ' ');
                    i = stop - 1;
                }
                else sb.Append(css[i]);
            }
            return sb.ToString();
        }

        int LineAt(int offset)
        {
            int index = lineEnds.BinarySearch(offset);
            return 1 + (index >= 0 ? index : ~index);
        }

        void Warn(int line, string message) => warnings.Add(new StyleWarning(line, message));

        void Blocks(int pos, int end, bool dark)
        {
            while (true)
            {
                while (pos < end && char.IsWhiteSpace(text[pos])) pos++;
                if (pos >= end) return;
                int start = pos;
                while (pos < end && text[pos] != '{' && text[pos] != ';' && text[pos] != '}') pos++;
                string prelude = text[start..pos].Trim();
                if (pos >= end) { Warn(LineAt(start), $"'{Short(prelude)}' has no block"); return; }
                char c = text[pos];
                if (c == ';') { Warn(LineAt(start), $"'{Short(prelude)}' is not supported"); pos++; continue; }
                if (c == '}') { Warn(LineAt(start), "unexpected }"); pos++; continue; }
                int bodyStart = pos + 1, depth = 1, j = bodyStart;
                while (j < end && depth > 0)
                {
                    if (text[j] == '{') depth++;
                    else if (text[j] == '}') depth--;
                    j++;
                }
                if (depth > 0) { Warn(LineAt(start), "unclosed {"); return; }
                Block(prelude, LineAt(start), bodyStart, j - 1, dark);
                pos = j;
            }
        }

        static string Short(string s) => s.Length <= 40 ? s : s[..40] + "...";

        void Block(string prelude, int line, int bodyStart, int bodyEnd, bool dark)
        {
            string flat = Spaces().Replace(prelude, "");
            if (flat.StartsWith('@'))
            {
                if (flat == "@media(prefers-color-scheme:dark)" && !dark) Blocks(bodyStart, bodyEnd, dark: true);
                else Warn(line, $"'{Short(prelude)}' is not supported");
            }
            else if (prelude == ":root") Declarations(null, bodyStart, bodyEnd, dark);
            else if (Array.IndexOf(selectors, prelude) >= 0) Declarations(prelude, bodyStart, bodyEnd, dark);
            else Warn(line, $"selector '{Short(prelude)}' is not supported");
        }

        void Declarations(string? selector, int start, int end, bool dark)
        {
            int t = dark ? 1 : 0;
            Dictionary<string, (string Value, int Line)>? target = null;
            if (selector is not null && !rawRules[t].TryGetValue(selector, out target))
                rawRules[t][selector] = target = new();
            int pos = start;
            while (pos < end)
            {
                int stop = text.IndexOf(';', pos, end - pos);
                if (stop < 0) stop = end;
                string decl = text[pos..stop];
                int first = pos;
                while (first < stop && char.IsWhiteSpace(text[first])) first++;
                pos = stop + 1;
                if (decl.Trim().Length == 0) continue;
                int line = LineAt(first);
                int colon = decl.IndexOf(':');
                if (colon < 0) { Warn(line, $"'{Short(decl.Trim())}' is not a declaration"); continue; }
                string property = decl[..colon].Trim();
                string value = decl[(colon + 1)..].Trim();
                if (value.Length == 0) { Warn(line, $"{property} has no value"); continue; }
                if (selector is null)
                {
                    if (property.StartsWith("--", StringComparison.Ordinal) && property.Length > 2) rawNames[t][property] = (value, line);
                    else Warn(line, $"'{Short(property)}' is not a name in :root");
                }
                else
                {
                    property = property.ToLowerInvariant();
                    if (Array.IndexOf(properties, property) >= 0) target![property] = (value, line);
                    else Warn(line, $"property '{Short(property)}' is not supported");
                }
            }
        }

        bool RawName(string name, LookTheme theme, out (string Value, int Line) raw)
        {
            if (theme == LookTheme.Dark && rawNames[1].TryGetValue(name, out raw)) return true;
            return rawNames[0].TryGetValue(name, out raw);
        }

        /// <summary>Follows <c>var()</c> up to the depth limit. Null, with a warning, when a name is missing or loops.</summary>
        string? Resolve(string value, LookTheme theme, int line)
        {
            for (int depth = 0; depth <= VarDepth; depth++)
            {
                var match = VarCall().Match(value);
                if (!match.Success) return value;
                string name = match.Groups[1].Value;
                if (!RawName(name, theme, out var raw)) { Warn(line, $"{name} is not defined"); return null; }
                value = raw.Value;
            }
            Warn(line, "var() goes round in a circle or nests too deeply");
            return null;
        }

        static bool ValidNameValue(string v) =>
            HexColor().IsMatch(v) || PxValue().IsMatch(v) || PlainNumber().IsMatch(v) || FontList().IsMatch(v);

        StyleRule BuildRule(string selector, Dictionary<string, (string Value, int Line)> props, LookTheme theme)
        {
            Rgb? color = null, background = null, borderColor = null;
            double? radius = null, size = null, lineHeight = null, spacing = null, marginTop = null, gap = null;
            string? family = null;
            int? weight = null;
            bool? upper = null;
            Box? padding = null;
            foreach (var (property, (raw, line)) in props)
            {
                var value = Resolve(raw, theme, line);
                if (value is null) continue;
                bool ok = false, inRange = true;
                switch (property)
                {
                    case "color": ok = TryHex(value, out var c1); color = ok ? c1 : color; break;
                    case "background": ok = TryHex(value, out var c2); background = ok ? c2 : background; break;
                    case "border-color": ok = TryHex(value, out var c3); borderColor = ok ? c3 : borderColor; break;
                    case "border-radius": ok = Px(property, value, out var d1, ref inRange); radius = ok ? d1 : radius; break;
                    case "font-size": ok = Px(property, value, out var d2, ref inRange); size = ok ? d2 : size; break;
                    case "letter-spacing": ok = Px(property, value, out var d3, ref inRange); spacing = ok ? d3 : spacing; break;
                    case "margin-top": ok = Px(property, value, out var d4, ref inRange); marginTop = ok ? d4 : marginTop; break;
                    case "gap": ok = Px(property, value, out var d5, ref inRange); gap = ok ? d5 : gap; break;
                    case "line-height": ok = Number(property, value, out var d6, ref inRange); lineHeight = ok ? d6 : lineHeight; break;
                    case "font-weight": ok = Number(property, value, out var d7, ref inRange); weight = ok ? (int)Math.Round(d7) : weight; break;
                    case "font-family": ok = FontList().IsMatch(value); family = ok ? value : family; break;
                    case "text-transform":
                        ok = value is "uppercase" or "none";
                        if (ok) upper = value == "uppercase";
                        break;
                    case "padding": ok = TryPadding(value, out var box, ref inRange); padding = ok ? box : padding; break;
                }
                if (!inRange)
                {
                    var (min, max, unit) = ranges[property];
                    Warn(line, $"'{Short(value)}' is outside what {property} can be ({Format(min)}{unit} to {Format(max)}{unit})");
                }
                else if (!ok) Warn(line, $"'{Short(value)}' is not a value {property} can have");
            }
            return new StyleRule(color, background, borderColor, radius, family, size, weight, lineHeight, spacing, upper, padding, marginTop, gap);
        }

        static string Format(double v) => v.ToString(CultureInfo.InvariantCulture);

        /// <summary>A px value of the property within its range. Out of range: false, and <paramref name="inRange"/>
        /// false.</summary>
        static bool Px(string property, string value, out double result, ref bool inRange) =>
            TryPx(value, out result) && InRange(property, result, ref inRange);

        static bool Number(string property, string value, out double result, ref bool inRange) =>
            TryNumber(value, out result) && InRange(property, result, ref inRange);

        static bool InRange(string property, double value, ref bool inRange)
        {
            var (min, max, _) = ranges[property];
            if (value >= min && value <= max) return true;
            inRange = false;
            return false;
        }

        static bool TryPadding(string value, out Box box, ref bool inRange)
        {
            box = default;
            var parts = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var v = new double[parts.Length];
            if (parts.Length is not (1 or 2 or 4)) return false;
            for (int i = 0; i < parts.Length; i++)
                if (!Px("padding", parts[i], out v[i], ref inRange)) return false;
            box = parts.Length switch
            {
                1 => new Box(v[0], v[0], v[0], v[0]),
                2 => new Box(v[0], v[1], v[0], v[1]),
                _ => new Box(v[0], v[1], v[2], v[3]),
            };
            return true;
        }
    }
}
