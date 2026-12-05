using Bolt.Blitz;

namespace Bolt.Ide.Core;

/// <summary>Cuts one line of Blitz source into tokens. It accepts any text (broken programs included), never throws, and
/// is written as one loop with no regular expressions because it runs on every keystroke for every visible line.</summary>
public static class Scanner
{
    /// <param name="line">One line without its line end. Blanks produce no token.</param>
    public static IReadOnlyList<Token> ScanLine(string line)
    {
        var tokens = new List<Token>();
        var i = 0;
        // True when the next token starts a statement: the line start, or just after ':'.
        var statementStart = true;
        while (i < line.Length)
        {
            var c = line[i];
            if (c is ' ' or '\t' or '\r' or '\f' or '\v' or '\u00A0') { i++; continue; }

            var start = i;
            var previous = tokens.Count > 0 ? tokens[^1] : default;
            var touchesWord = tokens.Count > 0 && previous.Start + previous.Length == i
                && previous.Kind is TokenKind.Identifier or TokenKind.Keyword;
            TokenKind kind;

            if (c == ';') { i = line.Length; kind = TokenKind.Comment; }
            else if (c == '"')
            {
                for (i++; i < line.Length && line[i] != '"'; i++) { }
                if (i < line.Length) i++;
                kind = TokenKind.String;
            }
            else if (IsLetter(c))
            {
                i = EndOfWord(line, i);
                kind = IsKeyword(line, start, i) || IsEndOfBlock(line, start, i) ? TokenKind.Keyword : TokenKind.Identifier;
            }
            else if (IsDigit(c) || (c == '.' && i + 1 < line.Length && IsDigit(line[i + 1])))
            {
                i = EndOfDecimal(line, i);
                kind = TokenKind.Number;
            }
            else if (c == '$' && !touchesWord && i + 1 < line.Length && IsHex(line[i + 1]))
            {
                for (i++; i < line.Length && IsHex(line[i]); i++) { }
                kind = TokenKind.Number;
            }
            else if (c == '%' && !touchesWord && i + 1 < line.Length && line[i + 1] is '0' or '1')
            {
                for (i++; i < line.Length && line[i] is '0' or '1'; i++) { }
                kind = TokenKind.Number;
            }
            else if (c is '$' or '%' or '#' && touchesWord) { i++; kind = TokenKind.TypeTag; }
            else if (c == '.' && i + 1 < line.Length && IsLetter(line[i + 1]))
            {
                i = EndOfWord(line, i + 1);
                kind = statementStart && !touchesWord ? TokenKind.Label : TokenKind.TypeTag;
            }
            else if (IsOperator(c))
            {
                i++;
                if (i < line.Length && ((c == '<' && line[i] is '=' or '>') || (c is '>' && line[i] == '='))) i++;
                kind = TokenKind.Operator;
            }
            else { i++; kind = TokenKind.Unknown; }

            tokens.Add(new Token(kind, start, i - start));
            statementStart = kind == TokenKind.Operator && c == ':';
        }
        return tokens;
    }

    static bool IsLetter(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z';
    static bool IsDigit(char c) => c is >= '0' and <= '9';
    static bool IsHex(char c) => IsDigit(c) || c is >= 'a' and <= 'f' or >= 'A' and <= 'F';
    static bool IsOperator(char c) => c is '+' or '-' or '*' or '/' or '^' or '(' or ')' or '[' or ']' or ',' or '=' or '<' or '>'
        or '\\' or ':' or '&' or '|' or '~';

    static int EndOfWord(string line, int i)
    {
        while (i < line.Length && (IsLetter(line[i]) || IsDigit(line[i]) || line[i] == '_')) i++;
        return i;
    }

    /// <summary>Digits, an optional fraction (a '.' with digits or none) and an optional exponent; or '.' and digits.</summary>
    static int EndOfDecimal(string line, int i)
    {
        while (i < line.Length && IsDigit(line[i])) i++;
        if (i < line.Length && line[i] == '.')
            for (i++; i < line.Length && IsDigit(line[i]); i++) { }
        if (i < line.Length && line[i] is 'e' or 'E')
        {
            var j = i + 1;
            if (j < line.Length && line[j] is '+' or '-') j++;
            if (j < line.Length && IsDigit(line[j]))
                for (i = j; i < line.Length && IsDigit(line[i]); i++) { }
        }
        return i;
    }

    // Looked up by span so no string is allocated for each word on each keystroke.
    static readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> KeywordSet =
        new HashSet<string>(Lexical.Keywords, StringComparer.OrdinalIgnoreCase).GetAlternateLookup<ReadOnlySpan<char>>();

    static bool IsKeyword(string line, int start, int end) => KeywordSet.Contains(line.AsSpan(start, end - start));

    /// <summary>"End" is a keyword only as the first word of End If, End Function, End Type or End Select.</summary>
    static bool IsEndOfBlock(string line, int start, int end)
    {
        if (!line.AsSpan(start, end - start).Equals("end", StringComparison.OrdinalIgnoreCase)) return false;
        var next = end;
        while (next < line.Length && line[next] is ' ' or '\t') next++;
        var wordEnd = EndOfWord(line, next);
        var word = line.AsSpan(next, wordEnd - next);
        return word.Equals("if", StringComparison.OrdinalIgnoreCase) || word.Equals("function", StringComparison.OrdinalIgnoreCase)
            || word.Equals("type", StringComparison.OrdinalIgnoreCase) || word.Equals("select", StringComparison.OrdinalIgnoreCase);
    }
}
