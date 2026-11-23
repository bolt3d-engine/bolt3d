using Sprache;

namespace Bolt.Blitz;

/// <summary>
/// Blitz3D decides whether <c>name(...)</c> is an array or a call from the Dim statements already seen. Sprache parsers carry
/// no state, so the names are gathered from the whole text first and handed to <see cref="BlitzGrammar"/>.
/// </summary>
public static class DimScanner
{
    static readonly Parser<char> IdentChar =
        Parse.Char(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_', "identifier character");

    static readonly Parser<string> Word = IdentChar.AtLeastOnce().Text();

    static readonly Parser<string> StringLiteral =
        from open in Parse.Char('"')
        from body in Parse.CharExcept("\"\r\n").Many()
        from close in Parse.Char('"').Optional()
        select "";

    static readonly Parser<string> Comment =
        from open in Parse.Char(';')
        from body in Parse.CharExcept("\r\n").Many()
        select "";

    static readonly Parser<char> Blank = Parse.Chars(' ', '\t');

    static readonly Parser<string> Balanced = BalancedParens();

    static Parser<string> BalancedParens()
    {
        Parser<string> balanced = null!;
        var reference = Parse.Ref(() => balanced);
        var piece = StringLiteral.Or(Parse.CharExcept("()\"\r\n").Once().Return("")).Or(reference);
        balanced = from open in Parse.Char('(')
                   from body in piece.Many()
                   from close in Parse.Char(')')
                   select "";
        return balanced;
    }

    static readonly Parser<string> DimItemName =
        from name in Lexical.Identifier
        from tag in Lexical.Tag
        from _ in Blank.Many()
        from parens in Balanced
        from __ in Blank.Many()
        select name;

    static readonly Parser<IEnumerable<string>> DimStatement =
        from dim in Word.Where(w => w.Equals("dim", StringComparison.OrdinalIgnoreCase))
        from _ in Blank.Many()
        from names in DimItemName.DelimitedBy(Parse.Char(',').Then(c => Blank.Many()))
        select names;

    static readonly Parser<IEnumerable<string>> Document =
        DimStatement
            .Or(StringLiteral.Return(Enumerable.Empty<string>()))
            .Or(Comment.Return(Enumerable.Empty<string>()))
            .Or(Word.Return(Enumerable.Empty<string>()))
            .Or(Parse.AnyChar.Return(Enumerable.Empty<string>()))
            .Many()
            .Select(parts => parts.SelectMany(p => p));

    /// <summary>Lower-cased names declared by Dim anywhere in the text, ignoring comments and string literals.</summary>
    public static IReadOnlySet<string> Scan(string source) =>
        new HashSet<string>(Document.Parse(source).Select(n => n.ToLowerInvariant()));
}
