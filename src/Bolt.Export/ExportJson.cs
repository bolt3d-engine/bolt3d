using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Bolt.Export.Packaging;

namespace Bolt.Export;

/// <summary>The contents of <c>export.json</c>, checked: the program it belongs to, the game's settings, the icon (null:
/// Bolt's) and what to leave out.</summary>
public sealed record ExportFile(string Program, ExportSettings Settings, string? Icon, IReadOnlyList<string> Exclude);

/// <summary>Reads, checks and writes <c>export.json</c>, the settings file beside the program.</summary>
public static partial class ExportJson
{
    public const string FileName = "export.json";

    static readonly string[] Entries =
        ["program", "id", "name", "version", "icon", "exclude", "compat3d", "pixelLighting", "fullscreen", "refresh"];

    [GeneratedRegex("^[A-Za-z0-9-]+$")]
    private static partial Regex IdPattern();

    [GeneratedRegex(@"^[0-9]+(\.[0-9]+){0,3}$")]
    private static partial Regex VersionPattern();

    /// <summary>The settings a first export writes for <paramref name="programFile"/>: the folder's name for
    /// <c>main.bb</c>, the file's name otherwise; version 1.0; an id from the name plus four random characters; Bolt's
    /// icon (no <c>icon</c> entry); nothing excluded.</summary>
    public static ExportFile Default(string programFile)
    {
        var full = Path.GetFullPath(programFile);
        var name = string.Equals(Path.GetFileName(full), "main.bb", StringComparison.OrdinalIgnoreCase)
            ? Path.GetFileName(Path.GetDirectoryName(full)!)
            : Path.GetFileNameWithoutExtension(full);
        if (string.IsNullOrWhiteSpace(name)) name = "Game";
        return new ExportFile(Path.GetFileName(full), new ExportSettings { Id = NewId(name), Name = name, Version = "1.0" }, null, []);
    }

    /// <summary>An id for a game called <paramref name="name"/>: its Latin letters and digits in lower case, words joined
    /// by <c>-</c>, accents dropped (<c>game</c> when none are left), then <c>-</c> and four random characters.</summary>
    public static string NewId(string name) => Slug(name) + "-" + RandomSuffix();

    /// <summary>The name as letters, digits and <c>-</c>, lower case: "Cargo Hill" gives <c>cargo-hill</c>, "Café 2"
    /// <c>cafe-2</c>, a name without Latin letters or digits <c>game</c>.</summary>
    public static string Slug(string name)
    {
        var text = new StringBuilder();
        foreach (var c in name.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            var lower = char.ToLowerInvariant(c);
            if (lower is >= 'a' and <= 'z' or >= '0' and <= '9') text.Append(lower);
            else if (text.Length > 0 && text[^1] != '-') text.Append('-');
        }
        var slug = text.ToString().Trim('-');
        return slug.Length == 0 ? "game" : slug;
    }

    static string RandomSuffix()
    {
        const string letters = "abcdefghijklmnopqrstuvwxyz0123456789";
        return string.Create(4, 0, (span, _) =>
        {
            for (var i = 0; i < span.Length; i++) span[i] = letters[RandomNumberGenerator.GetInt32(letters.Length)];
        });
    }

    /// <summary>Reads and checks <paramref name="path"/>. An unknown entry, a wrong value or a missing required one
    /// (<c>program</c>, <c>id</c>, <c>name</c>, <c>version</c>) throws <see cref="ExportException"/> naming it.</summary>
    public static ExportFile Read(string path)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(File.ReadAllBytes(path),
                new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        }
        catch (JsonException e)
        {
            throw Wrong($"is not valid JSON (line {(e.LineNumber ?? 0) + 1}): {e.Message}");
        }
        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) throw Wrong("must be one object: { \"program\": \"main.bb\", ... }");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in root.EnumerateObject())
            {
                if (Array.IndexOf(Entries, entry.Name) < 0)
                    throw Wrong($"has an unknown entry \"{entry.Name}\". The entries are: {string.Join(", ", Entries)}");
                if (!seen.Add(entry.Name)) throw Wrong($"has the entry \"{entry.Name}\" twice");
            }

            var program = RequiredString(root, "program");
            if (!program.EndsWith(".bb", StringComparison.OrdinalIgnoreCase) || program.IndexOfAny(['/', '\\']) >= 0)
                throw Wrong($"\"program\" must be the name of a .bb file in this folder, not \"{program}\"");
            var id = RequiredString(root, "id");
            if (!IdPattern().IsMatch(id)) throw Wrong($"\"id\" may have only letters, digits and -, not \"{id}\"");
            var name = RequiredString(root, "name");
            if (name.Any(char.IsControl)) throw Wrong("\"name\" must not have control characters");
            var version = RequiredString(root, "version");
            if (!VersionPattern().IsMatch(version))
                throw Wrong($"\"version\" must be numbers with dots, such as \"1.0\" or \"2.1.3\", not \"{version}\"");

            string? icon = null;
            if (root.TryGetProperty("icon", out var iconValue) && iconValue.ValueKind != JsonValueKind.Null)
            {
                icon = StringValue(iconValue, "icon");
                if (!icon.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    throw Wrong($"\"icon\" must be a .png file, not \"{icon}\"");
                if (Path.IsPathRooted(icon) || icon.Replace('\\', '/').Split('/').Contains(".."))
                    throw Wrong($"\"icon\" must be a file in the program's folder or below, not \"{icon}\"");
            }

            var exclude = new List<string>();
            if (root.TryGetProperty("exclude", out var excludeValue))
            {
                if (excludeValue.ValueKind != JsonValueKind.Array)
                    throw Wrong("\"exclude\" must be a list of names: [\"shots\", \"*.cfg\"]");
                foreach (var item in excludeValue.EnumerateArray())
                {
                    var pattern = item.ValueKind == JsonValueKind.String ? item.GetString()! : throw Wrong("\"exclude\" must list names in quotes");
                    if (pattern.Trim().Length == 0) throw Wrong("\"exclude\" has an empty name");
                    if (Path.IsPathRooted(pattern) || pattern.Replace('\\', '/').Split('/').Contains(".."))
                        throw Wrong($"\"exclude\" names files relative to the program, not \"{pattern}\"");
                    exclude.Add(pattern);
                }
            }

            var settings = new ExportSettings
            {
                Id = id, Name = name, Version = version,
                Compat3D = Bool(root, "compat3d", true),
                PixelLighting = Bool(root, "pixelLighting", false),
            };
            if (root.TryGetProperty("fullscreen", out var fullscreen))
            {
                var value = StringValue(fullscreen, "fullscreen");
                if (value is not ("program" or "always" or "never"))
                    throw Wrong($"\"fullscreen\" must be \"program\", \"always\" or \"never\", not \"{value}\"");
                settings = settings with { Fullscreen = value };
            }
            if (root.TryGetProperty("refresh", out var refresh))
            {
                if (refresh.ValueKind != JsonValueKind.Number || !refresh.TryGetInt32(out var hz) || hz < 0 || hz > 1000)
                    throw Wrong("\"refresh\" must be a whole number of Hz from 0 to 1000 (0 follows the monitor)");
                settings = settings with { Refresh = hz };
            }
            return new ExportFile(program, settings, icon, exclude);
        }
    }

    /// <summary>Why <paramref name="name"/> cannot be a game's name, as <see cref="Read"/> would say it; null when it can.</summary>
    public static string? NameProblem(string name) =>
        name.Trim().Length == 0 ? "The name is empty."
        : name.Any(char.IsControl) ? "The name must not have control characters."
        : null;

    /// <summary>Why <paramref name="version"/> cannot be a game's version; null when it can.</summary>
    public static string? VersionProblem(string version) =>
        VersionPattern().IsMatch(version) ? null : "The version must be numbers with dots, such as 1.0 or 2.1.3.";

    /// <summary><paramref name="file"/> with the three entries the IDE's window shows changed; the id and everything
    /// else kept.</summary>
    public static ExportFile WithShown(ExportFile file, string name, string version, string? icon) =>
        file with { Settings = file.Settings with { Name = name.Trim(), Version = version.Trim() }, Icon = icon };

    /// <summary>Writes <paramref name="file"/> as the <c>export.json</c> of <paramref name="folder"/>.</summary>
    public static void Save(string folder, ExportFile file) =>
        File.WriteAllText(Path.Combine(folder, FileName), Format(file));

    /// <summary>Writes <paramref name="file"/> as <c>export.json</c> text, every entry spelt out (the icon only when it
    /// is the maker's).</summary>
    public static string Format(ExportFile file)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions
        {
            Indented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }))
        {
            var s = file.Settings;
            writer.WriteStartObject();
            writer.WriteString("program", file.Program);
            writer.WriteString("id", s.Id);
            writer.WriteString("name", s.Name);
            writer.WriteString("version", s.Version);
            if (file.Icon is not null) writer.WriteString("icon", file.Icon);
            writer.WriteStartArray("exclude");
            foreach (var pattern in file.Exclude) writer.WriteStringValue(pattern);
            writer.WriteEndArray();
            writer.WriteBoolean("compat3d", s.Compat3D);
            writer.WriteBoolean("pixelLighting", s.PixelLighting);
            writer.WriteString("fullscreen", s.Fullscreen);
            writer.WriteNumber("refresh", s.Refresh);
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray()).Replace("\r\n", "\n") + "\n";
    }

    static string RequiredString(JsonElement root, string entry) =>
        root.TryGetProperty(entry, out var value) ? StringValue(value, entry) : throw Wrong($"needs the entry \"{entry}\"");

    static string StringValue(JsonElement value, string entry)
    {
        if (value.ValueKind != JsonValueKind.String) throw Wrong($"\"{entry}\" must be text in quotes");
        var text = value.GetString()!;
        return text.Trim().Length == 0 ? throw Wrong($"\"{entry}\" is empty") : text;
    }

    static bool Bool(JsonElement root, string entry, bool otherwise)
    {
        if (!root.TryGetProperty(entry, out var value)) return otherwise;
        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw Wrong($"\"{entry}\" must be true or false"),
        };
    }

    static ExportException Wrong(string what) => new($"{FileName} {what}", ExportException.ProgramProblem);
}
