using System.Globalization;
using Sprache;

namespace Bolt.Blitz;

/// <summary>Character-level parsers. Lexical details follow Blitz3D's compiler/toker.cpp.</summary>
internal static class Lexical
{
    public static readonly IReadOnlySet<string> Keywords = new HashSet<string>(
        ("dim goto gosub return exit if then else endif elseif while wend for to step next function type each " +
         "local global field const select case default repeat until forever data read restore abs sgn mod pi true " +
         "false int float str include new delete first last insert before after null object handle and or xor " +
         "not shl shr sar").Split(' '));

    // A lone CR is blank (toker.cpp's isspace), not a line end: Blitz3D's getline splits only on LF and its text-mode read turns CRLF into LF.
    static readonly Parser<char> Blank = Parse.Chars(' ', '\t', '\r');
    static readonly Parser<char> Letter = Parse.Char(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z', "letter");
    static readonly Parser<char> Digit = Parse.Char(c => c is >= '0' and <= '9', "digit");
    static readonly Parser<char> IdentChar = Parse.Char(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_', "letter, digit or '_'");
    static readonly Parser<char> HexDigit = Parse.Char(Uri.IsHexDigit, "hex digit");
    static readonly Parser<char> BinDigit = Parse.Chars('0', '1');

    static readonly Parser<string> Comment = Parse.Char(';').Then(_ => Parse.CharExcept("\n").Many().Text());

    /// <summary>Spaces, tabs, CRs and a ';' comment up to the line end. Never consumes a line end; may match nothing.</summary>
    public static readonly Parser<string> Ws =
        from blanks in Blank.Many().Text()
        from comment in Comment.Optional()
        select blanks + comment.GetOrElse("");

    public static readonly Parser<string> LineEnd =
        Parse.Char('\n').Once().Text();

    public static Parser<T> Token<T>(Parser<T> parser) =>
        from value in parser
        from _ in Ws
        select value;

    /// <summary>Case-insensitive word, not followed by a letter, digit or '_'. A space in the word matches exactly one space, as in toker.cpp: End  If or End<tab>If are two words (confirmed on Blitz3D 1.98).</summary>
    public static Parser<string> Keyword(string word)
    {
        var parts = word.Split(' ');
        var gap = Parse.Char(' ');
        Parser<string> sequence = Parse.IgnoreCase(parts[0]).Text();
        for (var i = 1; i < parts.Length; i++)
        {
            var next = parts[i];
            sequence = from head in sequence
                       from _ in gap
                       from tail in Parse.IgnoreCase(next).Text()
                       select head + " " + tail;
        }
        return from matched in sequence
               from _ in Parse.Not(IdentChar)
               select word.ToLowerInvariant();
    }

    /// <summary>Letter, then letters, digits and '_'; lower-cased; a whole-word keyword is not an identifier.</summary>
    public static readonly Parser<string> Identifier =
        (from first in Letter
         from rest in IdentChar.Many().Text()
         select (first + rest).ToLowerInvariant())
        .Where(name => !Keywords.Contains(name));

    // toker.cpp reads '%' followed by 0/1 as a binary literal and '$' followed by a hex digit as a hex literal,
    // wherever they appear, so those never act as type tags.
    internal static readonly Parser<TypeTag> IntTag =
        from _ in Parse.Char('%') from __ in Parse.Not(BinDigit) select TypeTag.Int;
    internal static readonly Parser<TypeTag> FloatTag =
        Parse.Char('#').Return(TypeTag.Float);
    internal static readonly Parser<TypeTag> StringTag =
        from _ in Parse.Char('$') from __ in Parse.Not(HexDigit) select TypeTag.String;
    internal static readonly Parser<TypeTag> ObjectTag =
        from _ in Parse.Char('.') from name in Identifier select TypeTag.Object(name);

    /// <summary>Optional '%' '#' '$' or '.' Identifier; none gives TypeTag.None.</summary>
    public static readonly Parser<TypeTag> Tag =
        IntTag.Or(FloatTag).Or(StringTag).Or(ObjectTag).Or(Parse.Return(TypeTag.None));

    static readonly Parser<int> Decimal =
        Digit.AtLeastOnce().Select(digits => digits.Aggregate(0, (n, c) => unchecked((n * 10) + (c - '0'))));

    static readonly Parser<int> Hex =
        from _ in Parse.Char('$')
        from digits in HexDigit.AtLeastOnce()
        select digits.Aggregate(0, (n, c) => unchecked((n << 4) | Convert.ToInt32(c.ToString(), 16)));

    static readonly Parser<int> Binary =
        from _ in Parse.Char('%')
        from digits in BinDigit.AtLeastOnce()
        select digits.Aggregate(0, (n, c) => unchecked((n << 1) | (c - '0')));

    /// <summary>Decimal, '$' hex or '%' binary; hex and binary wrap to 32 bits as in Blitz3D.</summary>
    public static readonly Parser<int> IntLiteral = Hex.Or(Binary).Or(Decimal);

    /// <summary>digits '.' digits, '.' digits or digits '.'.</summary>
    public static readonly Parser<float> FloatLiteral =
        (from whole in Digit.AtLeastOnce().Text()
         from dot in Parse.Char('.')
         from frac in Digit.Many().Text()
         select whole + "." + frac)
        .Or(from dot in Parse.Char('.')
            from frac in Digit.AtLeastOnce().Text()
            select "0." + frac)
        .Select(text => float.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture));

    /// <summary>"..." with no escapes; may not span lines. A missing closing quote is accepted and the string runs to the line
    /// end, but as in parser.cpp (which cuts the token with substr(1, size-2) whether or not a quote closes it) the last
    /// character is dropped: Print "abc prints ab. Confirmed on Blitz3D 1.98, also at the end of a file with no line end.</summary>
    public static readonly Parser<string> StringLiteral =
        from open in Parse.Char('"')
        from body in Parse.CharExcept("\"\n").Many().Text()
        from close in Parse.Char('"').Optional()
        select close.IsDefined || body.Length == 0 ? body : body[..^1];
}
