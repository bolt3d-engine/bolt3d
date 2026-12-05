namespace Bolt.Ide.Core;

/// <summary>Collects the declarations of a program and of the files it includes, tolerating text that is half written.</summary>
public static class OutlineBuilder
{
    /// <param name="mainFile">Full path. A main file that cannot be read gives an outline with no symbols.</param>
    /// <param name="readFile">Full path to text; null when there is no such file.</param>
    public static Outline Build(string mainFile, Func<string, string?> readFile)
    {
        var main = Path.GetFullPath(mainFile);
        var collector = new Collector(main, readFile);
        collector.Visit(main, null);
        return new Outline(collector.Symbols, collector.Functions, collector.Files);
    }

    sealed class Collector(string mainFile, Func<string, string?> readFile)
    {
        readonly string mainDir = Path.GetDirectoryName(mainFile)!;
        readonly HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        public List<Symbol> Symbols { get; } = [];
        public List<FunctionRange> Functions { get; } = [];
        public List<string> Files { get; } = [];

        public void Visit(string file, string? text)
        {
            seen.Add(file);
            text ??= Read(file);
            if (text is null)
            {
                if (file == mainFile) Files.Add(file);
                return;
            }
            Files.Add(file);
            ScanFile(file, text);
        }

        string? Read(string file)
        {
            try { return readFile(file); }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        void Include(string includingFile, string path)
        {
            IEnumerable<string> candidates;
            try { candidates = ProgramFiles.IncludeCandidates(mainDir, includingFile, path).ToList(); }
            catch (ArgumentException) { return; }   // a path the file system rejects is a file that cannot be opened
            foreach (var candidate in candidates)
            {
                if (seen.Contains(candidate)) return;
                if (Read(candidate) is { } text)
                {
                    Visit(candidate, text);
                    return;
                }
            }
        }

        void ScanFile(string file, string text)
        {
            var lines = text.Split('\n');
            var lineCount = lines.Length > 1 && lines[^1].Length == 0 ? lines.Length - 1 : lines.Length;
            string? function = null, type = null;
            var functionFirst = 0;

            void CloseFunction(int lastLine)
            {
                if (function is null) return;
                Functions.Add(new FunctionRange(function, file, functionFirst, Math.Max(functionFirst, lastLine)));
                function = null;
            }

            for (var n = 1; n <= lineCount; n++)
            {
                var line = lines[n - 1];
                var tokens = Scanner.ScanLine(line);
                for (var t = 0; t + 1 < tokens.Count; t++)
                    if (tokens[t].Kind == TokenKind.Keyword && Is(line, tokens[t], "include") && tokens[t + 1] is { Kind: TokenKind.String } s
                        && s.Length >= 2 && line[s.Start + s.Length - 1] == '"')
                        Include(file, line.Substring(s.Start + 1, s.Length - 2));

                foreach (var statement in Statements(line, tokens))
                {
                    var k = 0;
                    for (; k < statement.Count && statement[k].Kind == TokenKind.Label; k++)
                        Symbols.Add(new Symbol(SymbolKind.Label, line.Substring(statement[k].Start + 1, statement[k].Length - 1), "", "", file, n, null));
                    if (k >= statement.Count || statement[k].Kind is not (TokenKind.Keyword or TokenKind.Identifier)) continue;
                    var rest = statement.Skip(k + 1).ToList();
                    var first = statement[k];

                    if (Is(line, first, "function"))
                    {
                        if (rest.Count == 0 || rest[0].Kind != TokenKind.Identifier) continue;
                        CloseFunction(n - 1);
                        function = Text(line, rest[0]);
                        functionFirst = n;
                        var tag = TagAfter(line, rest, 0);
                        Symbols.Add(new Symbol(SymbolKind.Function, function, tag, Signature(line, rest), file, n, null));
                        var open = rest.FindIndex(x => x.Kind == TokenKind.Operator && line[x.Start] == '(');
                        if (open >= 0)
                            foreach (var part in Split(rest.Skip(open + 1).ToList(), line, stopAtClose: true))
                                AddDeclaration(SymbolKind.Parameter, part, line, file, n, function.ToLowerInvariant());
                    }
                    else if (Is(line, first, "end") && rest.Count > 0 && Is(line, rest[0], "function")) CloseFunction(n);
                    else if (Is(line, first, "end") && rest.Count > 0 && Is(line, rest[0], "type")) type = null;
                    else if (Is(line, first, "type"))
                    {
                        if (rest.Count == 0 || rest[0].Kind != TokenKind.Identifier) continue;
                        type = Text(line, rest[0]);
                        Symbols.Add(new Symbol(SymbolKind.Type, type, "", "", file, n, null));
                    }
                    else if (Is(line, first, "field") && type is not null)
                        foreach (var part in Split(rest, line, stopAtClose: false))
                            AddDeclaration(SymbolKind.Field, part, line, file, n, type.ToLowerInvariant());
                    else if (Is(line, first, "global"))
                        foreach (var part in Split(rest, line, stopAtClose: false)) AddDeclaration(SymbolKind.Global, part, line, file, n, null);
                    else if (Is(line, first, "const"))
                        foreach (var part in Split(rest, line, stopAtClose: false)) AddDeclaration(SymbolKind.Const, part, line, file, n, null);
                    else if (Is(line, first, "dim"))
                        foreach (var part in Split(rest, line, stopAtClose: false)) AddDeclaration(SymbolKind.Array, part, line, file, n, null);
                    else if (Is(line, first, "local"))
                        foreach (var part in Split(rest, line, stopAtClose: false))
                            AddDeclaration(SymbolKind.Local, part, line, file, n, function?.ToLowerInvariant());
                }
            }
            CloseFunction(lineCount);
        }

        void AddDeclaration(SymbolKind kind, List<Token> part, string line, string file, int n, string? owner)
        {
            if (part.Count == 0 || part[0].Kind != TokenKind.Identifier) return;
            Symbols.Add(new Symbol(kind, Text(line, part[0]), TagAfter(line, part, 0), "", file, n, owner));
        }

        /// <summary>A function's name, tag, parameters and closing bracket as written; to the end of the code if it is not closed.</summary>
        static string Signature(string line, List<Token> afterKeyword)
        {
            var depth = 0;
            var end = afterKeyword[^1];
            foreach (var token in afterKeyword)
            {
                if (token.Kind != TokenKind.Operator) continue;
                if (line[token.Start] == '(') depth++;
                else if (line[token.Start] == ')' && --depth == 0) { end = token; break; }
            }
            return line[afterKeyword[0].Start..(end.Start + end.Length)];
        }
    }

    static bool Is(string line, Token token, string word) =>
        token.Length == word.Length && string.Compare(line, token.Start, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) == 0;

    static string Text(string line, Token token) => line.Substring(token.Start, token.Length);

    /// <summary>The tag written straight after the token at <paramref name="index"/>, or "".</summary>
    static string TagAfter(string line, List<Token> tokens, int index) =>
        index + 1 < tokens.Count && tokens[index + 1] is { Kind: TokenKind.TypeTag } tag
            && tag.Start == tokens[index].Start + tokens[index].Length ? Text(line, tag) : "";

    /// <summary>The tokens of a line cut at each ':' (the colons are dropped); a trailing comment is left out.</summary>
    static IEnumerable<List<Token>> Statements(string line, IReadOnlyList<Token> tokens)
    {
        var current = new List<Token>();
        foreach (var token in tokens)
        {
            if (token.Kind == TokenKind.Operator && line[token.Start] == ':')
            {
                yield return current;
                current = [];
            }
            else if (token.Kind != TokenKind.Comment) current.Add(token);
        }
        yield return current;
    }

    /// <summary>The comma-separated parts of a declaration list, cutting only at commas outside brackets. With
    /// <paramref name="stopAtClose"/> the list ends at the ')' that closes the bracket it was started inside.</summary>
    static IEnumerable<List<Token>> Split(List<Token> tokens, string line, bool stopAtClose)
    {
        var part = new List<Token>();
        var depth = 0;
        foreach (var token in tokens)
        {
            var c = token.Kind == TokenKind.Operator ? line[token.Start] : ' ';
            if (c is '(' or '[') depth++;
            else if (c is ')' or ']')
            {
                if (depth == 0 && stopAtClose) break;
                depth--;
            }
            else if (c == ',' && depth == 0)
            {
                yield return part;
                part = [];
                continue;
            }
            part.Add(token);
        }
        yield return part;
    }
}
