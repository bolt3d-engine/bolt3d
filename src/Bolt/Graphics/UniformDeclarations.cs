using System.Globalization;
using System.Text.RegularExpressions;

namespace Bolt;

/// <summary>Reads the declared sizes of uniform arrays from GLSL source, so they do not depend on what the driver keeps active.</summary>
internal static partial class UniformDeclarations
{
    [GeneratedRegex(@"//[^\n]*|/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comments();

    [GeneratedRegex(@"^[ \t]*#[ \t]*define[ \t]+(\w+)[ \t]+(\d+)[ \t]*$", RegexOptions.Multiline)]
    private static partial Regex Defines();

    [GeneratedRegex(@"\bconst\s+(?:int|uint)\s+(\w+)\s*=\s*(\d+)\s*;")]
    private static partial Regex Constants();

    [GeneratedRegex(@"\buniform\s+(?:(?:highp|mediump|lowp)\s+)?\w+\s+(\w+)\s*\[\s*(\w+)\s*\]")]
    private static partial Regex Arrays();

    /// <summary>Declared element counts by uniform name (the largest when an array is declared more than once); arrays whose
    /// size is not a literal or a simple define/const are left out.</summary>
    public static Dictionary<string, int> ArraySizes(params string[] sources)
    {
        var result = new Dictionary<string, int>();
        foreach (var raw in sources)
        {
            var source = Comments().Replace(raw, " ");
            var names = new Dictionary<string, int>();
            foreach (Match m in Defines().Matches(source)) names[m.Groups[1].Value] = Parse(m.Groups[2].Value);
            foreach (Match m in Constants().Matches(source)) names[m.Groups[1].Value] = Parse(m.Groups[2].Value);
            foreach (Match m in Arrays().Matches(source))
            {
                string size = m.Groups[2].Value;
                int n;
                if (char.IsDigit(size[0])) n = Parse(size);
                else if (!names.TryGetValue(size, out n)) continue;
                // Declared more than once (in #if branches, or in both stages): the largest, so that no valid Set throws.
                result[m.Groups[1].Value] = result.TryGetValue(m.Groups[1].Value, out int known) ? Math.Max(known, n) : n;
            }
        }
        return result;
    }

    /// <summary>Elements available from <paramref name="name"/> ("a" or "a[k]") on, or -1 when the declaration is unknown.</summary>
    public static int DeclaredLength(Dictionary<string, int> sizes, string name)
    {
        if (sizes.TryGetValue(name, out int size)) return size;
        int open = name.LastIndexOf('[');
        if (open > 0 && name.EndsWith(']')
            && int.TryParse(name.AsSpan(open + 1, name.Length - open - 2), NumberStyles.None, CultureInfo.InvariantCulture, out int index)
            && sizes.TryGetValue(name[..open], out size))
            return Math.Max(0, size - index);
        return -1;
    }

    private static int Parse(string s) => int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out int v) ? v : int.MaxValue;
}
