using System.Globalization;
using System.Text;

namespace Bolt;

/// <summary>A game's saved settings: named text values kept in one file. The file has one <c>key = value</c> line per
/// value, sorted by key, in UTF-8 without a byte order mark. Lines that cannot be read are skipped, and the next save
/// leaves them out. A save writes a temporary file in the same folder and moves it into place, so a crash never leaves
/// half a file. Not thread-safe.</summary>
public sealed class Preferences
{
    static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    readonly SortedDictionary<string, string> values = new(StringComparer.Ordinal);

    Preferences(string path) => Path = path;

    /// <summary>Opens the store saved at <paramref name="path"/>, kept as a full path (a relative one is taken from the
    /// current directory now). A missing file, or one that cannot be read, gives an empty store. Never throws for the
    /// file; throws <see cref="ArgumentException"/> for a null, empty or invalid path.</summary>
    public static Preferences Open(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        path = System.IO.Path.GetFullPath(path);
        var preferences = new Preferences(path);
        string text;
        try
        {
            if (!File.Exists(path))
                return preferences;
            text = File.ReadAllText(path, Utf8);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return preferences;
        }
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.EndsWith('\r') ? rawLine[..^1] : rawLine;
            var equals = line.IndexOf('=');
            if (equals < 0)
                continue;
            var key = line[..equals];
            var value = line[(equals + 1)..];
            if (key.EndsWith(' '))
                key = key[..^1];
            if (value.StartsWith(' '))
                value = value[1..];
            if (key.Length == 0)
                continue;
            preferences.values[key] = value;
        }
        return preferences;
    }

    /// <summary>The full path of the file the store reads from and saves to.</summary>
    public string Path { get; }

    /// <summary>The names that have values, in ordinal order.</summary>
    public IReadOnlyCollection<string> Keys => values.Keys;

    /// <summary>Whether a value changed since the store was opened or last saved.</summary>
    public bool IsDirty { get; private set; }

    /// <summary>Why the last save failed, or null when it did not.</summary>
    public string? LastError { get; private set; }

    /// <summary>The value named <paramref name="key"/>, or <paramref name="fallback"/> when there is none.</summary>
    public string Get(string key, string fallback = "") => values.TryGetValue(key, out var value) ? value : fallback;

    /// <summary>The value named <paramref name="key"/> as a whole number, or <paramref name="fallback"/> when there is
    /// none or it is not one.</summary>
    public int GetInt(string key, int fallback = 0) =>
        values.TryGetValue(key, out var value) && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            ? number : fallback;

    /// <summary>The value named <paramref name="key"/> as a number, or <paramref name="fallback"/> when there is none or
    /// it is not one.</summary>
    public float GetFloat(string key, float fallback = 0f) =>
        values.TryGetValue(key, out var value) && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? number : fallback;

    /// <summary>The value named <paramref name="key"/> as true or false: <c>1</c> and <c>true</c> (any case) are true,
    /// <c>0</c> and <c>false</c> are false. Anything else, or no value, gives <paramref name="fallback"/>.</summary>
    public bool GetBool(string key, bool fallback = false)
    {
        if (!values.TryGetValue(key, out var value))
            return fallback;
        if (value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase))
            return true;
        if (value == "0" || value.Equals("false", StringComparison.OrdinalIgnoreCase))
            return false;
        return fallback;
    }

    /// <summary>Sets the value named <paramref name="key"/>. The name must not be empty or contain <c>=</c> or a line
    /// break; the value must not contain a line break. Setting the value a name already has is not a change.</summary>
    public void Set(string key, string value)
    {
        if (key.Length == 0 || key.AsSpan().IndexOfAny('=', '\r', '\n') >= 0)
            throw new ArgumentException($"A preference name cannot be empty or contain \"=\" or a line break: \"{key}\"");
        if (value.AsSpan().IndexOfAny('\r', '\n') >= 0)
            throw new ArgumentException("A preference value cannot contain a line break");
        if (values.TryGetValue(key, out var old) && old == value)
            return;
        values[key] = value;
        IsDirty = true;
    }

    /// <summary>Sets the value named <paramref name="key"/> to a whole number.</summary>
    public void Set(string key, int value) => Set(key, value.ToString(CultureInfo.InvariantCulture));

    /// <summary>Sets the value named <paramref name="key"/> to a number, written with a dot (<c>0.6</c>) whatever the
    /// system's language.</summary>
    public void Set(string key, float value) => Set(key, value.ToString(CultureInfo.InvariantCulture));

    /// <summary>Sets the value named <paramref name="key"/> to <c>1</c> for true or <c>0</c> for false.</summary>
    public void Set(string key, bool value) => Set(key, value ? "1" : "0");

    /// <summary>Whether <paramref name="key"/> has a value.</summary>
    public bool Contains(string key) => values.ContainsKey(key);

    /// <summary>Removes the value named <paramref name="key"/>. True when there was one.</summary>
    public bool Remove(string key)
    {
        if (!values.Remove(key))
            return false;
        IsDirty = true;
        return true;
    }

    /// <summary>Removes every value. The next save deletes the file.</summary>
    public void Clear()
    {
        if (values.Count == 0)
            return;
        values.Clear();
        IsDirty = true;
    }

    /// <summary>Writes the file now, making its folder if it is missing; an empty store deletes the file instead. True
    /// on success. False when the file could not be written: the values stay, <see cref="IsDirty"/> stays true and
    /// <see cref="LastError"/> says why.</summary>
    public bool Save()
    {
        try
        {
            if (values.Count == 0)
            {
                if (File.Exists(Path))                       // on Windows File.Delete throws when the folder is missing
                    File.Delete(Path);
            }
            else
                Write();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            LastError = e.Message;
            return false;
        }
        IsDirty = false;
        LastError = null;
        return true;
    }

    /// <summary>Saves only when a value changed. True when nothing needed saving or the save worked.</summary>
    public bool SaveIfChanged() => !IsDirty || Save();

    void Write()
    {
        var text = new StringBuilder();
        foreach (var (key, value) in values)
            text.Append(key).Append(" = ").Append(value).Append('\n');

        var folder = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrEmpty(folder))
            Directory.CreateDirectory(folder);
        var temporary = Path + ".tmp-" + Random.Shared.Next().ToString("x8", CultureInfo.InvariantCulture);
        var moved = false;
        try
        {
            File.WriteAllText(temporary, text.ToString(), Utf8);
            File.Move(temporary, Path, overwrite: true);
            moved = true;
        }
        finally
        {
            if (!moved)
                DeleteQuietly(temporary);
        }
    }

    /// <summary>Deletes a temporary file left by a failed save; a failure here must not hide the save's own error.</summary>
    static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
