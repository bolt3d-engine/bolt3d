namespace Bolt.Ui;

/// <summary>A font named in a theme, and its size in GUI units. The name <c>builtin</c> means Bolt's built-in
/// font.</summary>
public readonly record struct FontSpec(string Name, float Size);

/// <summary>An image named in a theme, and the width of its border in pixels of the image. The border is the part that
/// keeps its size when the image is stretched.</summary>
public readonly record struct ImageSpec(string Path, int Border);

/// <summary>
/// How the GUI looks: a dictionary of <c>control.class.property</c>, <c>control.property</c> and <c>property</c> keys.
/// A lookup tries those three in turn, then the built-in theme's <c>control.class.property</c>,
/// <c>control.property</c> and <c>property</c>. A theme file has one <c>key = value</c> per line; <c>;</c> starts a
/// comment.
/// </summary>
public sealed class Theme
{
    readonly Dictionary<string, string> values;
    readonly IReadOnlyDictionary<string, string> builtin;

    Theme(Dictionary<string, string> values, IReadOnlyDictionary<string, string> builtin, string baseFolder)
    {
        this.values = values;
        this.builtin = builtin;
        BaseFolder = baseFolder;
    }

    /// <summary>The dark built-in theme. Each get gives a fresh copy, so changing it never changes the
    /// built-in.</summary>
    public static Theme Dark => Builtin(ThemeValues.Dark);

    /// <summary>The light built-in theme. Each get gives a fresh copy, so changing it never changes the
    /// built-in.</summary>
    public static Theme Light => Builtin(ThemeValues.Light);

    static Theme Builtin(IReadOnlyDictionary<string, string> source) =>
        new(new Dictionary<string, string>(), source, Directory.GetCurrentDirectory());

    /// <summary>The folder that <c>font</c>, <c>image</c> and <c>sound</c> paths are relative to, as a full path. It is
    /// the theme file's folder for a loaded theme, the folder given to <see cref="Clone(string)"/>, and otherwise the
    /// process's current directory when the theme was made (a built-in's get, <see cref="Parse(string, string)"/>).
    /// It is fixed then: changing the current directory later does not move it.</summary>
    public string BaseFolder { get; }

    /// <summary>The theme's scale, from 0.25 to 4. The GUI multiplies its own scale by it.</summary>
    public float Scale => Number(Find(null, null, ThemeValues.ScaleKey));

    /// <summary>Reads a theme file. Keys it does not set come from the dark built-in theme. A bad line throws
    /// <see cref="FormatException"/> naming the file and the line.</summary>
    public static Theme Load(string path)
    {
        string text = File.ReadAllText(path);
        string folder = Path.GetDirectoryName(Path.GetFullPath(path)) ?? Directory.GetCurrentDirectory();
        return Parse(text, path, folder);
    }

    /// <summary>Reads a theme from text. Keys it does not set come from the dark built-in theme. A bad line throws
    /// <see cref="FormatException"/> as <c>name(line): reason</c>.</summary>
    public static Theme Parse(string text, string name = "theme") =>
        Parse(text, name, Directory.GetCurrentDirectory());

    static Theme Parse(string text, string name, string folder)
    {
        var theme = new Theme(new Dictionary<string, string>(), ThemeValues.Dark, folder);
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            int comment = line.IndexOf(';');
            if (comment >= 0)
                line = line[..comment];
            line = line.Trim();
            if (line.Length == 0)
                continue;
            int equals = line.IndexOf('=');
            string? reason = equals < 0
                ? "a line is key = value"
                : theme.TrySet(line[..equals].Trim(), line[(equals + 1)..].Trim());
            if (reason != null)
                throw new FormatException($"{name}({i + 1}): {reason}");
        }
        return theme;
    }

    /// <summary>A copy of this theme that can be changed on its own.</summary>
    public Theme Clone() => new(new Dictionary<string, string>(values), builtin, BaseFolder);

    /// <summary>A copy of this theme that can be changed on its own, whose <c>font</c>, <c>image</c> and <c>sound</c>
    /// paths are relative to <paramref name="baseFolder"/> (a program's folder, say, for a built-in theme). A relative
    /// <paramref name="baseFolder"/> is made full now, from the process's current directory
    /// (<see cref="Path.GetFullPath(string)"/>); changing the current directory later does not move it.</summary>
    public Theme Clone(string baseFolder)
    {
        ArgumentException.ThrowIfNullOrEmpty(baseFolder);
        return new(new Dictionary<string, string>(values), builtin, Path.GetFullPath(baseFolder));
    }

    /// <summary>A key's value: as set, or else the result of the lookup ("" when nothing gives one). Setting checks
    /// the key and the value and throws <see cref="ArgumentException"/> when either is refused.</summary>
    public string this[string key]
    {
        get
        {
            string? reason = ThemeValues.SplitKey(key, out string? control, out string? cls, out string property);
            if (reason != null)
                throw Refused(key, reason);
            return values.TryGetValue(key, out string? value) ? value : Find(control, cls, property) ?? "";
        }
        set
        {
            string? reason = TrySet(key, value?.Trim() ?? "");
            if (reason != null)
                throw new ArgumentException(reason);
        }
    }

    // Sets a key and returns null, or returns why it is refused as 'Theme key "<key>": <reason>'.
    string? TrySet(string key, string value)
    {
        string? reason = ThemeValues.SplitKey(key, out _, out _, out string property)
                         ?? ThemeValues.Check(property, value);
        if (reason != null)
            return Refused(key, reason).Message;
        // A key set to the value it has changes nothing, so a style set every frame keeps the GUI's caches.
        if (values.TryGetValue(key, out string? old) && old == value)
            return null;
        values[key] = value;
        Version++;
        return null;
    }

    /// <summary>Counts the changes to the keys, so a cache of lookups knows when it is stale.</summary>
    internal int Version { get; private set; }

    static ArgumentException Refused(string key, string reason) => new($"Theme key \"{key}\": {reason}");

    /// <summary>A colour property of a control: <c>color</c>, <c>text-color</c>, <c>hover-color</c>,
    /// <c>pressed-color</c>, <c>border-color</c>, <c>focus-color</c>, <c>fill-color</c> or <c>ground-color</c>. A null
    /// or empty class is skipped.</summary>
    public Color GetColor(string control, string? cls, string property)
    {
        Expect(property, ThemeValues.Kind.Color);
        ThemeValues.TryColor(Find(control, cls, property) ?? "", out Color color);
        return color;
    }

    /// <summary>A number property of a control in GUI units: <c>radius</c>, <c>border</c>, <c>padding</c> or
    /// <c>spacing</c>. A null or empty class is skipped.</summary>
    public float GetNumber(string control, string? cls, string property)
    {
        Expect(property, ThemeValues.Kind.Number);
        return Number(Find(control, cls, property));
    }

    /// <summary>The font of a control. A null or empty class is skipped.</summary>
    public FontSpec GetFont(string control, string? cls)
    {
        ThemeValues.TryFont(Find(control, cls, "font") ?? "", out FontSpec font);
        return font;
    }

    /// <summary>The image of a control, or null when the theme gives none. A null or empty class is skipped.</summary>
    public ImageSpec? GetImage(string control, string? cls) =>
        ThemeValues.TryImage(Find(control, cls, "image") ?? "", out ImageSpec image) ? image : null;

    /// <summary>The sound path of a control, or null when the theme gives none. A null or empty class is
    /// skipped.</summary>
    public string? GetSound(string control, string? cls) => Find(control, cls, "sound");

    static void Expect(string property, ThemeValues.Kind kind)
    {
        if (!ThemeValues.Properties.Contains(property) || ThemeValues.KindOf(property) != kind)
            throw new ArgumentException($"\"{property}\" is not a {kind.ToString().ToLowerInvariant()} property",
                nameof(property));
    }

    static float Number(string? value)
    {
        ThemeValues.TryNumber(value ?? "", out float n);
        return n;
    }

    /// <summary>The key a lookup takes its value from (<c>panel.image</c>, <c>image</c>, ...), for messages.</summary>
    internal string KeyOf(string control, string? cls, string property)
    {
        if (!string.IsNullOrEmpty(cls) && values.ContainsKey($"{control}.{cls}.{property}"))
            return $"{control}.{cls}.{property}";
        if (values.ContainsKey($"{control}.{property}"))
            return $"{control}.{property}";
        if (values.ContainsKey(property))
            return property;
        if (!string.IsNullOrEmpty(cls) && builtin.ContainsKey($"{control}.{cls}.{property}"))
            return $"{control}.{cls}.{property}";
        if (builtin.ContainsKey($"{control}.{property}") || !builtin.ContainsKey(property))
            return $"{control}.{property}";
        return property;
    }

    // The lookup chain: control.class.property, control.property, property, then the built-in theme's
    // control.class.property, control.property and property.
    string? Find(string? control, string? cls, string property)
    {
        if (control != null)
        {
            if (!string.IsNullOrEmpty(cls) && values.TryGetValue($"{control}.{cls}.{property}", out string? v))
                return v;
            if (values.TryGetValue($"{control}.{property}", out v))
                return v;
        }
        if (values.TryGetValue(property, out string? g))
            return g;
        if (control != null && !string.IsNullOrEmpty(cls) && builtin.TryGetValue($"{control}.{cls}.{property}", out g))
            return g;
        if (control != null && builtin.TryGetValue($"{control}.{property}", out g))
            return g;
        return builtin.TryGetValue(property, out g) ? g : null;
    }
}
