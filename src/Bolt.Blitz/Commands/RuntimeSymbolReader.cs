using System.Text;
using System.Text.RegularExpressions;

namespace Bolt.Blitz;

/// <summary>Reads the Blitz3D runtime's rtSym("...") command declarations.</summary>
internal static partial class RuntimeSymbolReader
{
    // A call at the start of a line: rtSym( "<string with \-escapes>" ,   (declarations and comments do not match)
    [GeneratedRegex("""^[ \t]*rtSym[ \t]*\([ \t]*"((?:[^"\\\r\n]|\\.)*)"[ \t]*,""", RegexOptions.Multiline)]
    private static partial Regex SymbolCall();

    static bool IsTag(char c) => c is '%' or '#' or '$';

    static TypeTag TagOf(char c) => c switch
    {
        '%' => TypeTag.Int,
        '#' => TypeTag.Float,
        '$' => TypeTag.String,
        _ => TypeTag.None,
    };

    /// <summary>Parses one rtSym string such as "%LoadImage$bmpfile" or "Text%x%y$txt%centre_x=0".</summary>
    public static CommandSignature Parse(string symbol)
    {
        var i = 0;
        var ret = TypeTag.Int;
        if (symbol.Length > 0 && IsTag(symbol[0]))
            ret = TagOf(symbol[i++]);

        var start = i;
        while (i < symbol.Length && !IsTag(symbol[i]))
            i++;
        var name = symbol[start..i];
        if (name.Length == 0)
            throw new ArgumentException($"Runtime symbol '{symbol}' has no name.", nameof(symbol));

        var parameters = new List<CommandParameter>();
        while (i < symbol.Length)
        {
            var tag = TagOf(symbol[i++]);
            start = i;
            while (i < symbol.Length && !IsTag(symbol[i]) && symbol[i] != '=')
                i++;
            var pname = symbol[start..i];
            string? def = null;
            if (i < symbol.Length && symbol[i] == '=')
            {
                i++;
                start = i;
                if (i < symbol.Length && symbol[i] == '"')
                {
                    i++;
                    while (i < symbol.Length && symbol[i] != '"')
                        i++;
                    if (i < symbol.Length)
                        i++;
                }
                else
                {
                    while (i < symbol.Length && !IsTag(symbol[i]))
                        i++;
                }
                def = symbol[start..i];
            }
            parameters.Add(new CommandParameter(pname, tag, def));
        }
        return new CommandSignature(name, ret, parameters);
    }

    /// <summary>Every public rtSym("...") string in the *.cpp files of the directory, unescaped, in file order;
    /// names starting with _ are internal and skipped.</summary>
    public static IReadOnlyList<string> ReadSymbols(string bbruntimeDirectory)
    {
        var found = new List<string>();
        foreach (var file in Directory.EnumerateFiles(bbruntimeDirectory, "*.cpp").Order(StringComparer.Ordinal))
        {
            var text = File.ReadAllText(file, Encoding.Latin1);
            foreach (Match m in SymbolCall().Matches(text))
            {
                var symbol = Unescape(m.Groups[1].Value);
                if (!symbol.StartsWith('_'))
                    found.Add(symbol);
            }
        }
        return found;
    }

    /// <summary>Every public rtSym("...") in the *.cpp files of the directory; names starting with _ are internal and skipped.</summary>
    public static CommandTable ReadFrom(string bbruntimeDirectory) =>
        new(ReadSymbols(bbruntimeDirectory).Select(Parse));

    static string Unescape(string s) => s.Contains('\\') ? Regex.Replace(s, @"\\(.)", "$1") : s;
}
