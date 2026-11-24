namespace Bolt.Blitz;

/// <summary>The Windows-1252 code page ("ANSI" on Western Windows): byte codes 0x80 to 0x9F hold the euro sign, curly
/// quotes, dashes and a few letters; every other code is the Latin-1 character of the same number.</summary>
internal static class Windows1252
{
    // 0x80..0x9F; the five codes Windows-1252 leaves undefined map to the C1 control of the same number.
    private static readonly char[] s_high =
    [
        '€', '\u0081', '‚', 'ƒ', '„', '…', '†', '‡',
        'ˆ', '‰', 'Š', '‹', 'Œ', '\u008D', 'Ž', '\u008F',
        '\u0090', '‘', '’', '“', '”', '•', '–', '—',
        '˜', '™', 'š', '›', 'œ', '\u009D', 'ž', 'Ÿ',
    ];

    /// <summary>The character a Windows-1252 byte stands for.</summary>
    public static char ToChar(byte code) => code is >= 0x80 and <= 0x9F ? s_high[code - 0x80] : (char)code;

    /// <summary>True for the five codes Windows-1252 does not define (0x81, 0x8D, 0x8F, 0x90, 0x9D).</summary>
    public static bool IsUndefined(byte code) => code is 0x81 or 0x8D or 0x8F or 0x90 or 0x9D;
}
