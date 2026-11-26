using System.Globalization;
using System.Text;

namespace Bolt.Scene.Loading;

/// <summary>
/// The tokens of the text form. Words (runs of characters that are not white space or punctuation) are numbers when
/// they read as one and names otherwise; strings are in double quotes (no escapes), GUIDs in angle brackets; comments
/// run from <c>//</c> or <c>#</c> to the end of the line. Lines end with LF, CRLF or a lone CR (exporters wrote all
/// three); tabs and other control characters are white space.
/// </summary>
/// <remarks>Numbers as the Microsoft C runtime printed NaN and infinity (<c>1.#QNAN0</c>, <c>-1.#IND00</c>,
/// <c>1.#INF00</c>) are read as NaN and infinity. A <c>#</c> inside a word is therefore not a comment.</remarks>
internal sealed class XTextTokenizer : XTokenizer
{
    readonly byte[] _data;
    int _pos;
    int _line = 1;

    public XTextTokenizer(byte[] data, int start)
    {
        _data = data;
        _pos = start;
    }

    public override string Where(int position) => $"line {position}";

    public override string Slice(int start, int end) => Encoding.Latin1.GetString(_data, start, end - start);

    public override string TextOf(XToken token) =>
        token.Kind is XTokenKind.Integer or XTokenKind.Float ? Slice(token.Start, token.Start + token.Length) : token.Text ?? "";

    static bool IsDelimiter(byte c) =>
        c <= (byte)' ' || c is (byte)'{' or (byte)'}' or (byte)'[' or (byte)']' or (byte)';' or (byte)',' or (byte)'"'
            or (byte)'<' or (byte)'>' or (byte)'(' or (byte)')';

    void SkipToLineEnd()
    {
        while (_pos < _data.Length && _data[_pos] is not ((byte)'\n' or (byte)'\r'))
            _pos++;
    }

    protected override XToken Read()
    {
        while (_pos < _data.Length)
        {
            var c = _data[_pos];
            if (c == '\n')
            {
                _line++;
                _pos++;
            }
            else if (c == '\r')
            {
                _line++;
                _pos++;
                if (_pos < _data.Length && _data[_pos] == '\n')
                    _pos++;
            }
            else if (c <= ' ')
                _pos++;
            else if (c == '#' || (c == '/' && _pos + 1 < _data.Length && _data[_pos + 1] == '/'))
                SkipToLineEnd();
            else
                break;
        }
        if (_pos >= _data.Length)
            return new XToken(XTokenKind.End, _line);

        var start = _pos;
        var line = _line;
        switch (_data[_pos])
        {
            case (byte)'{': _pos++; return new XToken(XTokenKind.OBrace, line, Start: start, Length: 1);
            case (byte)'}': _pos++; return new XToken(XTokenKind.CBrace, line, Start: start, Length: 1);
            case (byte)'[': _pos++; return new XToken(XTokenKind.OBracket, line);
            case (byte)']': _pos++; return new XToken(XTokenKind.CBracket, line);
            case (byte)';': _pos++; return new XToken(XTokenKind.Semicolon, line);
            case (byte)',': _pos++; return new XToken(XTokenKind.Comma, line);
            case (byte)'(' or (byte)')' or (byte)'>': _pos++; return new XToken(XTokenKind.Other, line);
            case (byte)'"': return ReadString(line);
            case (byte)'<': return ReadGuid(line);
        }

        while (_pos < _data.Length && !IsDelimiter(_data[_pos])
               && !(_data[_pos] == '/' && _pos + 1 < _data.Length && _data[_pos + 1] == '/'))
            _pos++;
        var word = _data.AsSpan(start, _pos - start);
        if (word[0] is (>= (byte)'0' and <= (byte)'9') or (byte)'-' or (byte)'+' or (byte)'.' && ReadNumber(word, line, start) is { } number)
            return number;
        return new XToken(XTokenKind.Name, line, Encoding.Latin1.GetString(word));
    }

    XToken ReadString(int line)
    {
        var end = Array.IndexOf(_data, (byte)'"', _pos + 1);
        if (end < 0)
            throw new XFormatException($"unterminated string at line {line}");
        for (var i = _pos + 1; i < end; i++)
            if (_data[i] == '\n' || (_data[i] == '\r' && _data[i + 1] != '\n'))
                _line++;
        var text = Encoding.Latin1.GetString(_data, _pos + 1, end - _pos - 1);
        _pos = end + 1;
        return new XToken(XTokenKind.String, line, text);
    }

    XToken ReadGuid(int line)
    {
        var end = Array.IndexOf(_data, (byte)'>', _pos + 1);
        if (end < 0 || end - _pos > 80)
            throw new XFormatException($"unterminated GUID at line {line}");
        var text = Encoding.Latin1.GetString(_data, _pos + 1, end - _pos - 1).Trim();
        if (!Guid.TryParse(text, out var guid))
            throw new XFormatException($"bad GUID <{text}> at line {line}");
        _pos = end + 1;
        return new XToken(XTokenKind.Guid, line, Guid: guid);
    }

    static XToken? ReadNumber(ReadOnlySpan<byte> word, int line, int start)
    {
        var hash = word.IndexOf((byte)'#');
        if (hash >= 0)
        {
            // The C runtime's 1.#QNAN0, -1.#IND00, 1.#INF00, -1.#INF00 (written by exporters for NaN and infinity).
            var mantissa = word[..hash];
            if (mantissa.Length > 0 && mantissa[^1] == '.')
                mantissa = mantissa[..^1];
            if (!double.TryParse(mantissa, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                return null;
            var negative = word[0] == '-';
            var suffix = word[(hash + 1)..];
            var value = suffix.Length >= 3 && (suffix[0] | 0x20) == 'i' && (suffix[1] | 0x20) == 'n' && (suffix[2] | 0x20) == 'f'
                ? negative ? double.NegativeInfinity : double.PositiveInfinity
                : double.NaN;
            return new XToken(XTokenKind.Float, line, Float: value, Start: start, Length: word.Length);
        }
        var integral = true;
        for (var i = word[0] is (byte)'-' or (byte)'+' ? 1 : 0; i < word.Length; i++)
            integral &= word[i] is >= (byte)'0' and <= (byte)'9';
        if (integral && word.Length > (word[0] is (byte)'-' or (byte)'+' ? 1 : 0)
            && long.TryParse(word, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var integer))
            return new XToken(XTokenKind.Integer, line, Integer: integer, Float: integer, Start: start, Length: word.Length);
        if (double.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
            return new XToken(XTokenKind.Float, line, Integer: Truncate(number), Float: number, Start: start, Length: word.Length);
        return null;
    }

    /// <summary>A double truncated toward zero to a long, saturating (NaN gives 0).</summary>
    internal static long Truncate(double value) =>
        double.IsNaN(value) ? 0 : value >= 9.2233720368547758E18 ? long.MaxValue : value <= -9.2233720368547758E18 ? long.MinValue : (long)value;
}
