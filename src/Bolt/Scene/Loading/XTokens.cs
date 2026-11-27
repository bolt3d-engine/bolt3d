namespace Bolt.Scene.Loading;

/// <summary>The kinds of token both forms of a <c>.x</c> file come down to. Keywords (<c>template</c>, <c>array</c>,
/// <c>DWORD</c>...) are <see cref="Name"/> tokens in both forms: the binary keyword tokens are given their text.</summary>
internal enum XTokenKind
{
    End,
    Name,
    Integer,
    Float,
    String,
    Guid,
    OBrace,
    CBrace,
    OBracket,
    CBracket,
    Semicolon,
    Comma,
    Dot,
    Other,
}

/// <summary>One token. <see cref="Position"/> is the line (text form) or the byte offset (binary form) where it
/// starts; <see cref="Start"/> and <see cref="Length"/> are its bytes (text form only: a number used as a name).
/// A number token has both values: an integer token its value as a double, a float token its value truncated.</summary>
internal readonly record struct XToken(XTokenKind Kind, int Position, string? Text = null, long Integer = 0, double Float = 0,
    Guid Guid = default, int Start = 0, int Length = 0)
{
    public bool IsValue => Kind is XTokenKind.Integer or XTokenKind.Float or XTokenKind.String;

    public bool IsSeparator => Kind is XTokenKind.Semicolon or XTokenKind.Comma;

    public bool IsName(string keyword) =>
        Kind == XTokenKind.Name && string.Equals(Text, keyword, StringComparison.OrdinalIgnoreCase);

    public override string ToString() => Kind switch
    {
        XTokenKind.Name => $"'{Text}'",
        XTokenKind.String => $"\"{Text}\"",
        XTokenKind.Integer => Integer.ToString(System.Globalization.CultureInfo.InvariantCulture),
        XTokenKind.Float => Float.ToString(System.Globalization.CultureInfo.InvariantCulture),
        XTokenKind.End => "the end of the file",
        XTokenKind.OBrace => "'{'",
        XTokenKind.CBrace => "'}'",
        XTokenKind.OBracket => "'['",
        XTokenKind.CBracket => "']'",
        XTokenKind.Semicolon => "';'",
        XTokenKind.Comma => "','",
        XTokenKind.Dot => "'.'",
        XTokenKind.Guid => "a GUID",
        _ => "an unexpected token",
    };
}

/// <summary>A broken file: the message names the line or offset. Caught by <see cref="XFile.Parse"/>.</summary>
internal sealed class XFormatException(string message) : Exception(message);

/// <summary>Reads the tokens of one form, with one token of look-ahead.</summary>
internal abstract class XTokenizer
{
    XToken? _peeked;

    public XToken Next()
    {
        if (_peeked is { } token)
        {
            _peeked = null;
            return token;
        }
        return Read();
    }

    public XToken Peek() => _peeked ??= Read();

    protected abstract XToken Read();

    /// <summary>"line 12" or "offset 345".</summary>
    public abstract string Where(int position);

    public string Where(XToken token) => Where(token.Position);

    /// <summary>The text between two byte offsets (text form only).</summary>
    public virtual string Slice(int start, int end) => "";

    /// <summary>A number or name token's text as written (text form), or its <see cref="XToken.Text"/>.</summary>
    public virtual string TextOf(XToken token) => token.Text ?? "";

    public XFormatException Error(XToken at, string message) => new($"{message} at {Where(at)}");
}
