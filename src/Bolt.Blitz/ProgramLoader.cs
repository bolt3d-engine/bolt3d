using System.Text;

namespace Bolt.Blitz;

/// <summary>A program with its Include files spliced in; <paramref name="Files"/> lists every file loaded, main file first.</summary>
internal sealed record ParsedProgram(string MainFile, IReadOnlyList<Deferred> Statements, IReadOnlyList<string> Files);

/// <summary>Reads a Blitz program and splices its Include files in where the Include statements stand.</summary>
internal static class ProgramLoader
{
    public static ParsedProgram Load(string mainFile)
    {
        var full = Path.GetFullPath(mainFile);
        if (!File.Exists(full)) throw new FileNotFoundException($"Unable to open main file '{full}'", full);
        return Load(full, ReadDisk);
    }

    /// <summary>Loads like <see cref="Load(string)"/>, with <paramref name="read"/> standing in for the disk: it gets a full path
    /// (the candidates and file keys are those of the disk loader) and returns the text, or null when there is none. A main file
    /// it returns null for throws <see cref="FileNotFoundException"/>.</summary>
    public static ParsedProgram Load(string mainFile, Func<string, string?> read)
    {
        var full = Path.GetFullPath(mainFile);
        var mainText = read(full);
        if (mainText is null) throw new FileNotFoundException($"Unable to open main file '{full}'", full);
        var mainDir = Path.GetDirectoryName(full)!;
        return new Session(full, mainText, (path, includingKey) => Candidates(mainDir, path, includingKey), read).Run();
    }

    // An Include names its file in any case, as on Windows.
    internal static string? ReadDisk(string key) =>
        FileNames.MatchExistingCase(key) is var file && File.Exists(file) ? Encoding.Latin1.GetString(File.ReadAllBytes(file)) : null;

    /// <summary>The files an Include may name: the main file's folder first, then the including file's folder.</summary>
    static IEnumerable<string> Candidates(string mainDir, string path, string includingKey) =>
        new[] { mainDir, Path.GetDirectoryName(includingKey)! }
            .Select(dir => Path.GetFullPath(Path.Combine(dir, FileNames.FromWindows(path))))
            .Distinct(StringComparer.OrdinalIgnoreCase);

    /// <summary>Which of <paramref name="files"/> (full paths) are included by another of them, found the way <see cref="Load"/>
    /// finds them, with each file as its own main file. Tools and tests use it to tell programs from include-only files.</summary>
    public static IReadOnlySet<string> IncludedFilesOf(IReadOnlyList<string> files)
    {
        var known = new HashSet<string>(files, StringComparer.OrdinalIgnoreCase);
        var included = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            var text = Encoding.Latin1.GetString(File.ReadAllBytes(file));
            foreach (var path in IncludePaths(text))
            {
                var found = Candidates(Path.GetDirectoryName(file)!, Normalize(path), file).FirstOrDefault(known.Contains);
                if (found is not null && !found.Equals(file, StringComparison.OrdinalIgnoreCase)) included.Add(found);
            }
        }
        return included;
    }

    /// <param name="fileName">The name the main source is known by in positions and in <see cref="ParsedProgram.Files"/>.</param>
    /// <param name="readInclude">Returns the text of an include path (separators normalised to '/'), or null when there is none.</param>
    public static ParsedProgram LoadFromText(string fileName, string source, Func<string, string?>? readInclude = null) =>
        new Session(fileName, source, (path, _) => [path], key => readInclude?.Invoke(key)).Run();

    static string Normalize(string path) => path.Replace('\\', '/');

    /// <summary>The paths named by the <c>Include "path"</c> statements of a source text, in order and as written. An Include
    /// inside a string literal or a ';' comment does not count. Any line ending (CRLF, LF, CR) is accepted.</summary>
    public static IReadOnlyList<string> IncludePaths(string source)
    {
        var paths = new List<string>();
        var s = BlitzGrammar.NormalizeLineEndings(source);
        var i = 0;
        while (i < s.Length)
        {
            var c = s[i];
            if (c == '"')
            {
                // A string literal runs to the closing quote or the line end (toker.cpp).
                for (i++; i < s.Length && s[i] != '"' && s[i] != '\n'; i++) { }
                if (i < s.Length && s[i] == '"') i++;
            }
            else if (c == ';')
                for (; i < s.Length && s[i] != '\n'; i++) { }
            else if (char.IsAsciiLetter(c))
            {
                var start = i;
                for (; i < s.Length && (char.IsAsciiLetterOrDigit(s[i]) || s[i] == '_'); i++) { }
                if (!s.AsSpan(start, i - start).Equals("include", StringComparison.OrdinalIgnoreCase)) continue;
                // Include, blanks, then a quoted path closed on the same line; the closing quote is part of the statement.
                var open = i;
                while (open < s.Length && s[open] is ' ' or '\t') open++;
                if (open >= s.Length || s[open] != '"') continue;
                var close = open + 1;
                while (close < s.Length && s[close] != '"' && s[close] != '\n') close++;
                if (close >= s.Length || s[close] != '"') continue;
                paths.Add(s[(open + 1)..close]);
                i = close + 1;
            }
            else i++;
        }
        return paths;
    }

    sealed class Session(string mainKey, string mainText,
        Func<string, string, IEnumerable<string>> candidates, Func<string, string?> read)
    {
        readonly Dictionary<string, string?> texts = new(StringComparer.OrdinalIgnoreCase) { [mainKey] = mainText };
        readonly HashSet<string> included = new(StringComparer.OrdinalIgnoreCase) { mainKey };
        readonly Dictionary<SourcePosition, IReadOnlyList<Deferred>> expanded = [];
        readonly List<string> files = [mainKey];
        // The arrays Dim'd so far, shared by the grammars of every file: an Include is parsed where it stands, so a Dim
        // counts from there on, in the main file and in later includes (parser.cpp arrayDecls).
        readonly HashSet<string> arrays = new(StringComparer.OrdinalIgnoreCase);

        public ParsedProgram Run()
        {
            var statements = BlitzGrammar.ParseProgram(mainKey, mainText, arrays, ExpanderFor(mainKey));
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
                result = BlitzGrammar.ParseProgram(f.Key, f.Text, arrays, ExpanderFor(f.Key));
            }
            return expanded[position] = result;
        };
    }
}
