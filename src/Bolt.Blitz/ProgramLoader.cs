using System.Text;
using System.Text.RegularExpressions;

namespace Bolt.Blitz;

/// <summary>A program with its Include files spliced in; <paramref name="Files"/> lists every file loaded, main file first.</summary>
public sealed record ParsedProgram(string MainFile, IReadOnlyList<Deferred> Statements, IReadOnlyList<string> Files);

/// <summary>Reads a Blitz program and splices its Include files in where the Include statements stand.</summary>
public static partial class ProgramLoader
{
    public static ParsedProgram Load(string mainFile)
    {
        var full = Path.GetFullPath(mainFile);
        if (!File.Exists(full)) throw new FileNotFoundException($"Unable to open main file '{full}'", full);
        var mainDir = Path.GetDirectoryName(full)!;

        // The main file's folder first, then the including file's folder.
        IEnumerable<string> Candidates(string path, string includingKey) =>
            new[] { mainDir, Path.GetDirectoryName(includingKey)! }
                .Select(dir => Path.GetFullPath(Path.Combine(dir, path)))
                .Distinct(StringComparer.OrdinalIgnoreCase);

        static string? Read(string key) => File.Exists(key) ? Encoding.Latin1.GetString(File.ReadAllBytes(key)) : null;

        return new Session(full, Read(full)!, Candidates, Read).Run();
    }

    /// <param name="fileName">The name the main source is known by in positions and in <see cref="ParsedProgram.Files"/>.</param>
    /// <param name="readInclude">Returns the text of an include path (separators normalised to '/'), or null when there is none.</param>
    public static ParsedProgram LoadFromText(string fileName, string source, Func<string, string?>? readInclude = null) =>
        new Session(fileName, source, (path, _) => [path], key => readInclude?.Invoke(key)).Run();

    [GeneratedRegex("(?<![A-Za-z0-9_])include[ \t]*\"([^\"\r\n]*)\"", RegexOptions.IgnoreCase)]
    private static partial Regex IncludePattern();

    static string Normalize(string path) => path.Replace('\\', '/');

    sealed class Session(string mainKey, string mainText,
        Func<string, string, IEnumerable<string>> candidates, Func<string, string?> read)
    {
        readonly Dictionary<string, string?> texts = new(StringComparer.OrdinalIgnoreCase) { [mainKey] = mainText };
        readonly HashSet<string> included = new(StringComparer.OrdinalIgnoreCase) { mainKey };
        readonly Dictionary<SourcePosition, IReadOnlyList<Deferred>> expanded = [];
        readonly List<string> files = [mainKey];
        IReadOnlySet<string> arrayNames = new HashSet<string>();

        public ParsedProgram Run()
        {
            arrayNames = GatherArrayNames();
            var statements = BlitzGrammar.ParseProgram(mainKey, mainText, arrayNames, ExpanderFor(mainKey));
            return new ParsedProgram(mainKey, statements, files);
        }

        /// <summary>The first existing candidate, or null; stops with <paramref name="alreadyDone"/> when a candidate is in <paramref name="done"/>.</summary>
        (string Key, string Text)? Find(string path, string includingKey, HashSet<string> done, out bool alreadyDone)
        {
            alreadyDone = false;
            IEnumerable<string> keys;
            try { keys = candidates(Normalize(path), includingKey).ToList(); }
            catch (Exception e) when (IsBadPath(e)) { return null; } // a path the file system rejects is a file that cannot be opened
            foreach (var key in keys)
            {
                if (done.Contains(key)) { alreadyDone = true; return null; }
                if (!texts.TryGetValue(key, out var text))
                {
                    try { text = read(key); }
                    catch (Exception e) when (IsBadPath(e)) { text = null; }
                    texts[key] = text;
                }
                if (text is not null) return (key, text);
            }
            return null;
        }

        static bool IsBadPath(Exception e) =>
            e is ArgumentException or IOException or NotSupportedException or UnauthorizedAccessException or System.Security.SecurityException;

        // Dim names from the main file and every file reachable by Include, before anything is parsed.
        IReadOnlySet<string> GatherArrayNames()
        {
            var names = new HashSet<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { mainKey };
            var queue = new Queue<(string Key, string Text)>();
            queue.Enqueue((mainKey, mainText));
            while (queue.Count > 0)
            {
                var (key, text) = queue.Dequeue();
                var normalized = BlitzGrammar.NormalizeLineEndings(text);
                names.UnionWith(DimScanner.Scan(normalized));
                foreach (var path in IncludePaths(normalized))
                {
                    // A missing file is reported later, with a position, by the parse.
                    var found = Find(path, key, seen, out _);
                    if (found is { } f && seen.Add(f.Key)) queue.Enqueue(f);
                }
            }
            return names;
        }

        static IEnumerable<string> IncludePaths(string text)
        {
            foreach (var raw in text.Split('\n'))
            {
                var line = StripComment(raw);
                foreach (Match m in IncludePattern().Matches(line))
                    if (line.AsSpan(0, m.Index).Count('"') % 2 == 0)
                        yield return m.Groups[1].Value;
            }
        }

        static string StripComment(string line)
        {
            var inString = false;
            for (var i = 0; i < line.Length; i++)
            {
                if (line[i] == '"') inString = !inString;
                else if (line[i] == ';' && !inString) return line[..i];
            }
            return line;
        }

        Func<string, SourcePosition, IReadOnlyList<Deferred>> ExpanderFor(string includingKey) => (path, position) =>
        {
            // The grammar may parse the same Include more than once while backtracking; expand each site once.
            if (expanded.TryGetValue(position, out var done)) return done;
            var found = Find(path, includingKey, included, out var alreadyIncluded);
            if (found is null && !alreadyIncluded)
                throw new BlitzCompileException($"Unable to open include file '{path}'", position);
            IReadOnlyList<Deferred> result = [];
            if (found is { } f)
            {
                included.Add(f.Key);
                files.Add(f.Key);
                result = BlitzGrammar.ParseProgram(f.Key, f.Text, arrayNames, ExpanderFor(f.Key));
            }
            return expanded[position] = result;
        };
    }
}
