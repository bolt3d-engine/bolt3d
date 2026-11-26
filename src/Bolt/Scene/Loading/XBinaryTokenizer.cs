using System.Buffers.Binary;
using System.Text;

namespace Bolt.Scene.Loading;

/// <summary>
/// The tokens of the binary form (DirectX File Format): a little-endian WORD token code, then for NAME (1) and
/// STRING (2) a DWORD length and the characters, for INTEGER (3) a DWORD, for GUID (5) 16 bytes, for INTEGER_LIST (6)
/// and FLOAT_LIST (7) a DWORD count and the values (DWORDs; floats of the header's size). Lists are handed out one
/// value at a time, so a data object's members may be split over lists in any way. Keyword tokens (TEMPLATE 31,
/// WORD 40 ... ARRAY 52) become name tokens with the keyword's text.
/// </summary>
/// <remarks>Checked against mariorun.x, teapot.x and Eye.x: a STRING token is followed by its own SEMICOLON or COMMA
/// token (not part of the STRING token); data objects hold their values in INTEGER_LIST and FLOAT_LIST tokens
/// (an AnimationKey's keys as INTEGER_LIST [time, n], FLOAT_LIST [values], repeated).</remarks>
internal sealed class XBinaryTokenizer : XTokenizer
{
    readonly byte[] _data;
    readonly int _floatSize;
    int _pos;
    long _listLeft;
    bool _listOfFloats;

    public XBinaryTokenizer(byte[] data, int start, int floatSize)
    {
        _data = data;
        _pos = start;
        _floatSize = floatSize;
    }

    public override string Where(int position) => $"offset {position}";

    static readonly string[] keywords =
        ["WORD", "DWORD", "FLOAT", "DOUBLE", "CHAR", "UCHAR", "SWORD", "SDWORD", "VOID", "LPSTR", "UNICODE", "CSTRING", "array"];

    uint Dword(int tokenAt)
    {
        if (_data.Length - _pos < 4)
            throw new XFormatException($"unexpected end of file in the token at offset {tokenAt}");
        var value = BinaryPrimitives.ReadUInt32LittleEndian(_data.AsSpan(_pos));
        _pos += 4;
        return value;
    }

    string Chars(int tokenAt)
    {
        var length = Dword(tokenAt);
        if (length > (uint)(_data.Length - _pos))
            throw new XFormatException($"a name or string of {length} characters runs past the end of the file at offset {tokenAt}");
        var text = Encoding.Latin1.GetString(_data, _pos, (int)length);
        _pos += (int)length;
        return text;
    }

    protected override XToken Read()
    {
        while (true)
        {
            if (_listLeft > 0)
            {
                _listLeft--;
                var at = _pos;
                if (!_listOfFloats)
                {
                    var integer = BinaryPrimitives.ReadUInt32LittleEndian(_data.AsSpan(_pos));
                    _pos += 4;
                    return new XToken(XTokenKind.Integer, at, Integer: integer, Float: integer);
                }
                double value;
                if (_floatSize == 64)
                    value = BinaryPrimitives.ReadDoubleLittleEndian(_data.AsSpan(_pos));
                else
                    value = BinaryPrimitives.ReadSingleLittleEndian(_data.AsSpan(_pos));
                _pos += _floatSize / 8;
                return new XToken(XTokenKind.Float, at, Integer: XTextTokenizer.Truncate(value), Float: value);
            }

            var start = _pos;
            if (_pos >= _data.Length)
                return new XToken(XTokenKind.End, start);
            if (_data.Length - _pos < 2)
                throw new XFormatException($"unexpected end of file in the token at offset {start}");
            var code = BinaryPrimitives.ReadUInt16LittleEndian(_data.AsSpan(_pos));
            _pos += 2;
            switch (code)
            {
                case 1: return new XToken(XTokenKind.Name, start, Chars(start));
                case 2: return new XToken(XTokenKind.String, start, Chars(start));
                case 3:
                    var integer = Dword(start);
                    return new XToken(XTokenKind.Integer, start, Integer: integer, Float: integer);
                case 5:
                    if (_data.Length - _pos < 16)
                        throw new XFormatException($"unexpected end of file in the GUID at offset {start}");
                    var guid = new Guid(_data.AsSpan(_pos, 16));
                    _pos += 16;
                    return new XToken(XTokenKind.Guid, start, Guid: guid);
                case 6 or 7:
                    var count = Dword(start);
                    var size = code == 6 ? 4 : _floatSize / 8;
                    if (count * (long)size > _data.Length - _pos)
                        throw new XFormatException($"a list of {count} values runs past the end of the file at offset {start}");
                    _listLeft = count;
                    _listOfFloats = code == 7;
                    continue;
                case 10: return new XToken(XTokenKind.OBrace, start);
                case 11: return new XToken(XTokenKind.CBrace, start);
                case 12 or 13 or 16 or 17: return new XToken(XTokenKind.Other, start);
                case 14: return new XToken(XTokenKind.OBracket, start);
                case 15: return new XToken(XTokenKind.CBracket, start);
                case 18: return new XToken(XTokenKind.Dot, start);
                case 19: return new XToken(XTokenKind.Comma, start);
                case 20: return new XToken(XTokenKind.Semicolon, start);
                case 31: return new XToken(XTokenKind.Name, start, "template");
                case >= 40 and <= 52: return new XToken(XTokenKind.Name, start, keywords[code - 40]);
                default: throw new XFormatException($"unknown token {code} at offset {start}");
            }
        }
    }
}
