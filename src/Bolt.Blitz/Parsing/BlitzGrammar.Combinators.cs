using Sprache;

namespace Bolt.Blitz;

/// <summary>The Blitz3D grammar over characters. This part: the generic parser combinators and text helpers the statement grammar is built from.</summary>
internal sealed partial class BlitzGrammar
{
    // ----- small combinators -----

    static Parser<string> Kw(string word) => Lexical.Token(Lexical.Keyword(word));

    static Parser<bool> Lookahead<T>(Parser<T> parser) => input => Result.Success(parser(input).WasSuccessful, input);

    /// <summary>Decides by lookahead: when <paramref name="start"/> matches here, <paramref name="then"/> must succeed (its error is the
    /// error); otherwise <paramref name="otherwise"/>. Unlike Sprache's Or, a failure after the start is never retried another way.</summary>
    static Parser<T> IfAhead<TStart, T>(Parser<TStart> start, Parser<T> then, Parser<T> otherwise) =>
        from present in Lookahead(start)
        from result in present ? then : otherwise
        select result;

    /// <summary>A failing parser reports "Expecting {what}" at the start of the attempt.</summary>
    static Parser<T> Expecting<T>(Parser<T> parser, string what) => input =>
    {
        var result = parser(input);
        return result.WasSuccessful ? result : Result.Failure<T>(input, "unexpected input", [what]);
    };

    // Only LF ends a line: a lone CR is a blank, as in Blitz3D (see NormalizeLineEndings).
    static bool IsNewline(char c) => c == '\n';

    /// <summary>True at a statement separator (':' or a line end) or at the end of input; consumes nothing.</summary>
    static readonly Parser<bool> IsTerm =
        input => Result.Success(input.AtEnd || input.Current == ':' || IsNewline(input.Current), input);

    static readonly Parser<bool> IsLineEnd = input => Result.Success(input.AtEnd || IsNewline(input.Current), input);

    static Parser<bool> MustBe(Parser<bool> parser, string what) => Expecting(parser.Where(b => b), what);

    /// <summary>Skips blanks and comments, ':' (when <paramref name="colons"/>) and line ends (when <paramref name="newlines"/>).</summary>
    static IInput SkipSeparators(IInput input, bool colons, bool newlines)
    {
        while (true)
        {
            input = Lexical.Ws(input).Remainder;
            if (!input.AtEnd && ((colons && input.Current == ':') || (newlines && IsNewline(input.Current))))
                input = input.Advance();
            else
                return input;
        }
    }

    static Parser<string> Skip(bool colons, bool newlines) =>
        input => Result.Success("", SkipSeparators(input, colons, newlines));

    /// <summary>The lower-cased run of letters, digits and '_' starting at index i (empty when it does not start with a letter).</summary>
    static string WordAt(string s, int i)
    {
        if (i >= s.Length || !char.IsAsciiLetter(s[i])) return "";
        var j = i;
        while (j < s.Length && (char.IsAsciiLetterOrDigit(s[j]) || s[j] == '_')) j++;
        return s[i..j].ToLowerInvariant();
    }

    /// <summary>The word after <paramref name="first"/> and at least one blank, from index i (the end of that first word).</summary>
    static string SecondWord(string s, int i)
    {
        // toker.cpp joins two words only across exactly one space.
        return i < s.Length && s[i] == ' ' ? WordAt(s, i + 1) : "";
    }

    /// <summary>The lookahead from parseStmtSeq: with '(' after the statement name, do the parentheses enclose the whole argument list?</summary>
    static bool ParenWrapsArguments(string s, int i)
    {
        var depth = 0;
        for (; i < s.Length; i++)
        {
            var c = s[i];
            if (c == '"')
            {
                for (i++; i < s.Length && s[i] != '"' && !IsNewline(s[i]); i++) { }
                if (i >= s.Length || IsNewline(s[i])) return false;
            }
            else if (c == '(') depth++;
            else if (c == ')' && --depth == 0)
            {
                var j = i + 1;
                while (j < s.Length && s[j] is ' ' or '\t') j++;
                return j >= s.Length || s[j] is ':' or ';' || IsNewline(s[j]);
            }
            else if (c == ':' || c == ';' || IsNewline(c)) return false; // "Mismatched brackets" in parser.cpp
        }
        return false;
    }

    /// <summary>Runs <paramref name="item"/> for as long as <paramref name="starts"/> says one begins; a failing item fails the whole.</summary>
    static Parser<List<T>> RepeatCommitted<T>(Parser<bool> starts, Parser<T> item) => input =>
    {
        var list = new List<T>();
        while (starts(input).Value)
        {
            var result = item(input);
            if (!result.WasSuccessful) return Result.Failure<List<T>>(result.Remainder, result.Message, result.Expectations);
            list.Add(result.Value);
            input = result.Remainder;
        }
        return Result.Success(list, input);
    };
}
