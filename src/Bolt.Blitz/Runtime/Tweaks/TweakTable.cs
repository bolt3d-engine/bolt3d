using System.Globalization;
using System.Text;

namespace Bolt.Blitz;

/// <summary>What a tweak holds: a number with a fraction (Tweak), a whole number (TweakInt) or on and off (TweakOn).</summary>
public enum TweakKind { Float, Int, Switch }

/// <summary>Where a tweak's value came from, from the weakest to the strongest: the default in the code, a file
/// (tweaks.cfg or one given with --tweaks), a --tweak option, or a change made while the program runs (the overlay).</summary>
public enum TweakSource { Code, File, CommandLine, Overlay }

/// <summary>One tweak the program asked for in this run.</summary>
public sealed class TweakEntry
{
    internal TweakEntry(string name, TweakKind kind, float value, float low, float high)
    {
        Name = name;
        Kind = kind;
        Default = value;
        Low = low;
        High = high;
        Value = value;
    }

    /// <summary>The name as the program first wrote it.</summary>
    public string Name { get; }
    public TweakKind Kind { get; }

    /// <summary>The value the code gives.</summary>
    public float Default { get; }

    /// <summary>The range the code gives, low &lt;= high (0 and 1 for a switch). A value from a file or an option may be outside it.</summary>
    public float Low { get; }
    public float High { get; }

    public float Value { get; internal set; }
    public TweakSource Source { get; internal set; }

    /// <summary>The file the value came from when <see cref="Source"/> is <see cref="TweakSource.File"/>.</summary>
    public string? File { get; internal set; }
}

/// <summary>A value the program shows with Watch: the latest one given for the name.</summary>
public sealed class WatchEntry(string name, string value)
{
    public string Name { get; } = name;
    public string Value { get; internal set; } = value;
}

/// <summary>The tweaks of a run: values a program reads with Tweak, TweakInt and TweakOn wherever it uses them, so that
/// they can be changed without editing the code: by the file tweaks.cfg beside the program, by files and options of
/// <c>bolt run</c> (--tweaks, --tweak), and while it runs. <see cref="BlitzRunOptions.Tweaks"/> holds one; the sources
/// are set before the run, and the entries can be read after it (the JSON report) or during it (the overlay). Names
/// are matched in any letter case. Not thread-safe: the program's thread reads it.</summary>
public sealed class TweakTable
{
    /// <summary>The file read from the program's start folder.</summary>
    public const string FileName = "tweaks.cfg";

    readonly List<TweakEntry> entries = [];
    readonly Dictionary<string, TweakEntry> byName = new(StringComparer.OrdinalIgnoreCase);
    readonly List<WatchEntry> watches = [];
    readonly Dictionary<string, WatchEntry> watchByName = new(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> warned = new(StringComparer.Ordinal);
    readonly List<(string Label, string? File, Dictionary<string, string> Values)> sources = [];

    /// <summary>--tweak name=value: the strongest source. A later value for the same name replaces an earlier one.</summary>
    public Dictionary<string, string> Overrides { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>--tweaks: files of <c>name = value</c> lines, read in order (a later file wins), all before tweaks.cfg.</summary>
    public List<string> Files { get; } = [];

    /// <summary>Whether tweaks.cfg in the program's start folder is read (the weakest source after the code).</summary>
    public bool ReadDefaultFile { get; set; } = true;

    /// <summary>Whether a run has used a tweak or Watch (and so read the files).</summary>
    public bool Started { get; private set; }

    /// <summary>The tweaks asked for in this run, in the order they were first asked for.</summary>
    public IReadOnlyList<TweakEntry> Entries => entries;

    /// <summary>The values shown with Watch in this run, in the order of their first Watch.</summary>
    public IReadOnlyList<WatchEntry> Watches => watches;

    /// <summary>After a value changes by <see cref="Set"/>.</summary>
    public event Action? Changed;

    /// <summary>The names given with --tweak that the program has not asked for (often a typing mistake).</summary>
    public IReadOnlyList<string> UnusedOverrides => Overrides.Keys.Where(k => !byName.ContainsKey(k)).ToList();

    /// <summary>Starts a run: forgets the last run's entries, watches and warnings, and reads the sources again.
    /// <paramref name="folder"/> is where tweaks.cfg is looked for.</summary>
    public void BeginRun(string folder)
    {
        entries.Clear();
        byName.Clear();
        watches.Clear();
        watchByName.Clear();
        warned.Clear();
        sources.Clear();
        sources.Add(("the command line", null, new Dictionary<string, string>(Overrides, StringComparer.OrdinalIgnoreCase)));
        for (var i = Files.Count - 1; i >= 0; i--)
            if (Read(Files[i]) is { } values)
                sources.Add((Path.GetFileName(Files[i]), Files[i], values));
        if (ReadDefaultFile)
        {
            var path = Path.Combine(folder, FileName);
            if (Read(path) is { } values)
                sources.Add((FileName, path, values));
        }
        Started = true;
    }

    /// <summary>The value of the tweak <paramref name="name"/>: from the strongest source that has a value for it, else
    /// <paramref name="value"/>. The first call for a name makes its entry; later calls give its value, and a call that
    /// gives another kind, default or range is warned about. <paramref name="warn"/> receives each warning once a run.
    /// Throws ArgumentException for a name that is empty or holds "=" or a line break.</summary>
    public float Get(string name, TweakKind kind, float value, float low, float high, Action<string>? warn = null)
    {
        if (low > high) (low, high) = (high, low);
        value = Shape(kind, value);
        if (byName.TryGetValue(name, out var known))
        {
            if (known.Kind != kind || known.Default != value || known.Low != low || known.High != high)
                Warn(warn, "again:" + name.ToLowerInvariant(), $"Tweak \"{name}\" is asked for as {Describe(kind, value, low, high)}, " +
                    $"but was first asked for as {Describe(known.Kind, known.Default, known.Low, known.High)}: the first is used");
            return known.Value;
        }
        CheckName(name);
        var entry = new TweakEntry(name, kind, value, low, high);
        if (kind != TweakKind.Switch && (value < low || value > high))
            Warn(warn, "default:" + name.ToLowerInvariant(), $"Tweak \"{name}\" has default {Text(value)}, outside its range {Text(low)} to {Text(high)}");
        foreach (var (label, file, values) in sources)
        {
            if (!values.TryGetValue(name, out var text)) continue;
            if (Parse(kind, text) is not { } parsed)
            {
                Warn(warn, "text:" + label + ":" + name.ToLowerInvariant(), $"Tweak \"{name}\": \"{text}\" from {label} is not " +
                    (kind == TweakKind.Switch ? "on or off" : "a number") + "; it is left out");
                continue;
            }
            entry.Value = parsed;
            entry.Source = file is null ? TweakSource.CommandLine : TweakSource.File;
            entry.File = file;
            if (kind != TweakKind.Switch && (parsed < low || parsed > high))
                Warn(warn, "range:" + name.ToLowerInvariant(), $"Tweak \"{name}\" is {Text(parsed)} (from {label}), outside its range {Text(low)} to {Text(high)}");
            break;
        }
        entries.Add(entry);
        byName[name] = entry;
        return entry.Value;
    }

    /// <summary>Changes the value of a tweak the program has asked for (KeyNotFoundException otherwise), as the overlay does.</summary>
    public void Set(string name, float value)
    {
        var entry = byName[name];
        entry.Value = Shape(entry.Kind, value);
        entry.Source = TweakSource.Overlay;
        entry.File = null;
        Changed?.Invoke();
    }

    /// <summary>Shows a value under a name (Watch): the latest one for each name is kept.</summary>
    public void Watch(string name, string value)
    {
        if (watchByName.TryGetValue(name, out var known))
            known.Value = value;
        else
        {
            CheckName(name);
            var entry = new WatchEntry(name, value);
            watches.Add(entry);
            watchByName[name] = entry;
        }
    }

    /// <summary>Saves the values to <paramref name="path"/> as <c>name = value</c> lines sorted by name: a line for each
    /// tweak of this run whose value differs from its default (a tweak back at its default loses its line), and the
    /// lines already in the file for tweaks this run did not ask for. Writes a temporary file and moves it into place.</summary>
    public void Save(string path)
    {
        var values = Read(path) ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            values.Remove(entry.Name);
            if (entry.Value != entry.Default)
                values[entry.Name] = Text(entry.Value);
        }
        var text = new StringBuilder();
        foreach (var (name, value) in values.OrderBy(p => p.Key, StringComparer.Ordinal))
            text.Append(name).Append(" = ").Append(value).Append('\n');
        var temporary = path + ".tmp";
        try
        {
            File.WriteAllText(temporary, text.ToString(), new UTF8Encoding(false));
            File.Move(temporary, path, overwrite: true);
        }
        catch
        {
            try { File.Delete(temporary); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            throw;
        }
    }

    // ----- helpers -----

    static void CheckName(string name)
    {
        if (name.Length == 0 || name.Contains('=') || name.Contains('\n') || name.Contains('\r'))
            throw new ArgumentException($"A tweak name cannot be empty or contain \"=\" or a line break: \"{name}\"");
    }

    void Warn(Action<string>? warn, string key, string text)
    {
        if (warn is not null && warned.Add(key)) warn(text);
    }

    /// <summary>A whole number for an Int (rounded to even, as Blitz converts), 0 or 1 for a switch.</summary>
    static float Shape(TweakKind kind, float value) => kind switch
    {
        TweakKind.Int => MathF.Round(value, MidpointRounding.ToEven),
        TweakKind.Switch => value != 0 ? 1 : 0,
        _ => value,
    };

    static float? Parse(TweakKind kind, string text)
    {
        text = text.Trim();
        if (kind == TweakKind.Switch)
            switch (text.ToLowerInvariant())
            {
                case "on" or "true" or "yes": return 1;
                case "off" or "false" or "no": return 0;
            }
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && float.IsFinite(v) ? Shape(kind, v) : null;
    }

    static string Text(float value) => value.ToString(CultureInfo.InvariantCulture);

    static string Describe(TweakKind kind, float value, float low, float high) => kind switch
    {
        TweakKind.Switch => $"a switch with default {(value != 0 ? "on" : "off")}",
        TweakKind.Int => $"a whole number with default {Text(value)}, range {Text(low)} to {Text(high)}",
        _ => $"a number with default {Text(value)}, range {Text(low)} to {Text(high)}",
    };

    /// <summary>The <c>name = value</c> lines of a file; null when it cannot be read. Blank lines, lines without "=" and
    /// lines that start with # or ; are skipped; name and value are trimmed.</summary>
    static Dictionary<string, string>? Read(string path)
    {
        string text;
        try
        {
            if (!System.IO.File.Exists(path)) return null;
            text = System.IO.File.ReadAllText(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] is '#' or ';') continue;
            var equals = line.IndexOf('=');
            if (equals <= 0) continue;
            var name = line[..equals].Trim();
            if (name.Length > 0) values[name] = line[(equals + 1)..].Trim();
        }
        return values;
    }
}
