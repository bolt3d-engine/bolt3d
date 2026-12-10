using System.Globalization;
using System.Text;

namespace Bolt.Scene.Loading;

/// <summary>One statement of an OBJ or MTL file: the number of its first physical line (for the warning), its keyword
/// (the first word, case as written) and the words after it.</summary>
internal readonly record struct ObjLine(int Number, string Keyword, string[] Fields);

/// <summary>
/// The text layer shared by the <c>.obj</c> and <c>.mtl</c> readers: bytes to text, text to statements, words to
/// numbers. Nothing here throws for a damaged file; what cannot be read is reported to the caller.
/// </summary>
internal static class ObjText
{
    const char CommentStart = '#', Continuation = '\\';
    static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];

    /// <summary>The file as text: UTF-8 (a byte order mark is dropped), or Latin-1 when the bytes are not valid
    /// UTF-8 (older exporters write the system's code page; every byte then means some character, so no file is
    /// refused for its encoding).</summary>
    public static string Decode(byte[] data)
    {
        var start = data.AsSpan().StartsWith(Utf8Bom) ? Utf8Bom.Length : 0;
        try
        {
            return new UTF8Encoding(false, true).GetString(data, start, data.Length - start);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(data, start, data.Length - start);
        }
    }

    /// <summary>The statements of <paramref name="text"/> in order. Lines end with LF, CRLF or a lone CR; a line whose
    /// last character is a backslash goes on in the next one; words are separated by spaces and tabs; empty statements
    /// are left out. The number is that of the statement's first physical line.
    /// <para>Comments: a physical line whose first character that is not a space or tab is <c>#</c> is a comment. In
    /// any other statement a <c>#</c> starts a comment to the end of its physical line, except in a statement whose
    /// keyword <paramref name="carriesName"/> accepts: there <c>#</c> is part of the name (3ds Max names its materials
    /// <c>Material #25</c>, and texture files can have <c>#</c> in their names), so a comment after a name is read as
    /// part of it, as other OBJ readers do.</para></summary>
    public static IEnumerable<ObjLine> Lines(string text, Func<string, bool> carriesName)
    {
        var physical = 0;
        var position = 0;
        var joined = new StringBuilder();
        while (position < text.Length)
        {
            var number = ++physical;
            joined.Clear();
            bool? keepsHash = null;   // decided by the statement's keyword, on its first physical line with a word
            while (true)
            {
                var end = text.AsSpan(position).IndexOfAny('\r', '\n');
                end = end < 0 ? text.Length : position + end;
                var part = text.AsSpan(position, end - position);
                position = end;
                if (position < text.Length)
                    position += text[position] == '\r' && position + 1 < text.Length && text[position + 1] == '\n' ? 2 : 1;

                var content = part.TrimStart(" \t");
                if (content.Length > 0 && content[0] == CommentStart)
                    part = [];
                else if (content.Length > 0 && keepsHash is null)
                {
                    var word = content.IndexOfAny(' ', '\t');
                    keepsHash = carriesName(new string(word < 0 ? content : content[..word]));
                }
                if (keepsHash != true && part.IndexOf(CommentStart) is var comment and >= 0)
                    part = part[..comment];
                var trimmed = part.TrimEnd(" \t");
                var continues = trimmed.Length > 0 && trimmed[^1] == Continuation;
                joined.Append(continues ? trimmed[..^1] : part);
                if (!continues || position >= text.Length)
                    break;
                physical++;
            }
            if (Split(joined.ToString()) is { } line)
                yield return line with { Number = number };
        }
    }

    /// <summary>The words of a statement, or null when it has none.</summary>
    static ObjLine? Split(string statement)
    {
        List<string>? words = null;
        var from = -1;
        for (var k = 0; k <= statement.Length; k++)
        {
            var separator = k == statement.Length || statement[k] is ' ' or '\t';
            if (!separator)
            {
                if (from < 0) from = k;
            }
            else if (from >= 0)
            {
                (words ??= []).Add(statement[from..k]);
                from = -1;
            }
        }
        return words is null ? null : new ObjLine(0, words[0], [.. words.Skip(1)]);
    }

    /// <summary>A finite number in the file's own notation (invariant culture, with or without an exponent). Not a
    /// number, infinity and a value too large for a float are refused.</summary>
    public static bool TryFloat(string s, out float value) =>
        float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && float.IsFinite(value);

    /// <summary>A whole number with an optional sign; <paramref name="value"/> is a <see cref="long"/> so that an index
    /// larger than an <see cref="int"/> is an index out of range, not an unreadable one.</summary>
    public static bool TryIndex(string s, out long value) =>
        long.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
}
