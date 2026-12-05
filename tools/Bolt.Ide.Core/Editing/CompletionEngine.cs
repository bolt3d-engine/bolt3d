namespace Bolt.Ide.Core;

public enum CompletionKind { Keyword, Command, BoltCommand, UnimplementedCommand, Function, Type, Field, Variable, Constant, Array, Label }

/// <param name="Text">What replaces the typed word, in the case it is declared with.</param>
/// <param name="Signature">The text the editor shows beside the item; "" when there is none.</param>
public sealed record CompletionItem(string Text, CompletionKind Kind, string Signature);

/// <param name="ReplaceStart">Offset in the whole text of the word being typed.</param>
public sealed record CompletionResult(int ReplaceStart, int ReplaceLength, IReadOnlyList<CompletionItem> Items);

/// <summary>Decides what the editor offers at the caret. No UI: the editor shows what it is given.</summary>
public static class CompletionEngine
{
    enum Context { General, Fields, Types, Labels }

    /// <summary>Items for the word ending at <paramref name="caret"/>; null when nothing is offered (inside a string or a
    /// comment, after a number, or no word matches). <paramref name="explicitRequest"/> (Ctrl+Space) offers with an empty
    /// prefix; otherwise a prefix of one or more letters is needed.</summary>
    public static CompletionResult? At(string text, int caret, string file, Outline outline, CommandCatalog catalog, bool explicitRequest)
    {
        caret = Math.Clamp(caret, 0, text.Length);
        var lineStart = caret == 0 ? 0 : text.LastIndexOf('\n', caret - 1) + 1;
        var before = text[lineStart..caret];

        var tokens = Scanner.ScanLine(before);
        if (tokens.Count > 0)
        {
            var last = tokens[^1];
            var touchesCaret = last.Start + last.Length == before.Length;
            if (last.Kind == TokenKind.Comment) return null;
            if (last.Kind == TokenKind.String && (last.Length < 2 || before[last.Start + last.Length - 1] != '"')) return null;
            if (last.Kind == TokenKind.Number && touchesCaret) return null;
        }

        var wordStart = before.Length;
        while (wordStart > 0 && IsWordChar(before[wordStart - 1])) wordStart--;
        var prefix = before[wordStart..];
        if (prefix.Length > 0 && char.IsAsciiDigit(prefix[0])) return null;
        if (prefix.Length == 0 && !explicitRequest) return null;

        var items = Candidates(ContextAt(before, wordStart), text, lineStart, caret, file, outline, catalog)
            .Where(c => c.Text.Contains(prefix, StringComparison.OrdinalIgnoreCase))
            .Select(c => (Candidate: c, Prefix: c.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(c => c.Prefix ? 0 : 1)
            .ThenBy(c => c.Candidate.Rank)
            .ThenBy(c => c.Candidate.Text, StringComparer.OrdinalIgnoreCase)
            .Select(c => c.Candidate.Item)
            .ToList();
        return items.Count == 0 ? null : new CompletionResult(lineStart + wordStart, prefix.Length, items);
    }

    static bool IsWordChar(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_';

    static Context ContextAt(string before, int wordStart)
    {
        if (wordStart > 0 && before[wordStart - 1] == '\\') return Context.Fields;
        if (wordStart > 1 && before[wordStart - 1] == '.' && IsWordChar(before[wordStart - 2])) return Context.Types;

        var tokens = Scanner.ScanLine(before[..wordStart]);
        if (tokens.Count == 0) return Context.General;
        var previous = tokens[^1];
        if (previous.Kind is not (TokenKind.Keyword or TokenKind.Identifier)) return Context.General;
        var word = before.Substring(previous.Start, previous.Length);
        if (previous.Start + previous.Length == wordStart) return Context.General;   // still the same word
        if (IsOneOf(word, "New", "Each", "First", "Last", "Before", "After")) return Context.Types;
        if (IsOneOf(word, "Goto", "Gosub", "Restore")) return Context.Labels;
        return Context.General;
    }

    static bool IsOneOf(string word, params string[] words) => words.Any(w => string.Equals(w, word, StringComparison.OrdinalIgnoreCase));

    /// <summary>A completion item with what orders it: the program's names, then keywords, implemented commands, unimplemented.</summary>
    readonly record struct Candidate(CompletionItem Item, int Rank)
    {
        public string Text => Item.Text;
    }

    static IEnumerable<Candidate> Candidates(Context context, string text, int lineStart, int caret, string file, Outline outline, CommandCatalog catalog)
    {
        var seen = new HashSet<(string, CompletionKind)>();
        IEnumerable<Candidate> Program(IEnumerable<Symbol> symbols, Func<Symbol, CompletionKind> kind) =>
            symbols.Select(s => new Candidate(new CompletionItem(s.Name, kind(s), s.Kind == SymbolKind.Function ? s.Detail : ""), 0))
                .Where(c => seen.Add((c.Text.ToLowerInvariant(), c.Item.Kind)));

        switch (context)
        {
            case Context.Fields:
                return Program(outline.Symbols.Where(s => s.Kind == SymbolKind.Field), _ => CompletionKind.Field).ToList();
            case Context.Types:
                return Program(outline.Symbols.Where(s => s.Kind == SymbolKind.Type), _ => CompletionKind.Type).ToList();
            case Context.Labels:
                return Program(outline.Symbols.Where(s => s.Kind == SymbolKind.Label), _ => CompletionKind.Label).ToList();
        }

        var line = 1;
        for (var i = text.IndexOf('\n'); i >= 0 && i < caret; i = text.IndexOf('\n', i + 1)) line++;
        var function = outline.Functions.FirstOrDefault(f =>
            string.Equals(f.File, file, StringComparison.OrdinalIgnoreCase) && line >= f.FirstLine && line <= f.LastLine)?.Name.ToLowerInvariant();

        var program = Program(outline.Symbols.Where(s => s.Kind switch
        {
            SymbolKind.Function or SymbolKind.Type or SymbolKind.Global or SymbolKind.Const or SymbolKind.Array => true,
            SymbolKind.Parameter or SymbolKind.Local => function is not null && s.Owner == function,
            _ => false,
        }), s => s.Kind switch
        {
            SymbolKind.Function => CompletionKind.Function,
            SymbolKind.Type => CompletionKind.Type,
            SymbolKind.Const => CompletionKind.Constant,
            SymbolKind.Array => CompletionKind.Array,
            _ => CompletionKind.Variable,
        }).ToList();
        var programNames = program.Select(c => c.Text).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var result = new List<Candidate>(program);
        result.AddRange(catalog.Keywords.Select(k => new Candidate(new CompletionItem(KeywordDisplay(k), CompletionKind.Keyword, ""), 1)));
        foreach (var command in catalog.All)
        {
            if (programNames.Contains(command.Name)) continue;
            var kind = !command.Implemented ? CompletionKind.UnimplementedCommand
                : command.Origin == CommandOrigin.Bolt ? CompletionKind.BoltCommand : CompletionKind.Command;
            result.Add(new Candidate(new CompletionItem(command.Name, kind, SignatureText.Of(command)), command.Implemented ? 2 : 3));
        }
        return result;
    }

    /// <summary>How Blitz writes a keyword: first letter upper case, except the two with a second capital.</summary>
    static string KeywordDisplay(string keyword) => keyword switch
    {
        "elseif" => "ElseIf",
        "endif" => "EndIf",
        _ => char.ToUpperInvariant(keyword[0]) + keyword[1..],
    };
}
