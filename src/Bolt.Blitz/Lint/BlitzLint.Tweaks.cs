using System.Globalization;

namespace Bolt.Blitz;

/// <summary>A call of Tweak, TweakInt or TweakOn found in a program's source: where it is, its name when that is text in
/// quotes (null otherwise), and its default and range as written (Low and High are null for TweakOn).</summary>
public sealed record TweakSite(string File, int Line, int Column, string? Name, TweakKind Kind, string Default, string? Low, string? High);

public static partial class BlitzLint
{
    public const string TweakNameNotLiteral = "BOLT108", TweakDefaultOutsideRange = "BOLT109", TweakDeclaredTwice = "BOLT110";

    /// <summary>The tweaks a program made of these source files declares (bolt check --tweaks), in file and line order.</summary>
    public static IReadOnlyList<TweakSite> Tweaks(IEnumerable<string> files, Func<string, string?>? read = null)
    {
        read ??= f => File.Exists(f) ? File.ReadAllText(f) : null;
        var sources = new List<Source>();
        foreach (var file in files.Distinct(StringComparer.OrdinalIgnoreCase))
            if (read(file) is { } text)
                sources.Add(new Source(file, Tokenize(text)));
        return Sites(sources);
    }

    /// <summary>The tweaks of one program given as text (no includes).</summary>
    public static IReadOnlyList<TweakSite> TweaksText(string file, string text) => Sites([new Source(file, Tokenize(text))]);

    static readonly (string Command, TweakKind Kind)[] TweakCommandNames =
        [("Tweak", TweakKind.Float), ("TweakInt", TweakKind.Int), ("TweakOn", TweakKind.Switch)];

    static List<TweakSite> Sites(List<Source> sources)
    {
        var statements = sources.SelectMany(s => s.Statements.Select(st => (s.File, Tokens: st))).ToList();
        // A program's own function of the same name wins over the command: its calls are not tweaks.
        var own = TweakCommandNames.Where(c => statements.Any(s => s.Tokens.Count > 1 && s.Tokens[0].IsWord("Function") && s.Tokens[1].IsWord(c.Command)))
            .Select(c => c.Command).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var sites = new List<TweakSite>();
        foreach (var (file, tokens) in statements)
            for (var i = 0; i + 1 < tokens.Count; i++)
            {
                if (tokens[i].Kind != TokenKind.Word || tokens[i + 1].Text != "(") continue;
                var command = TweakCommandNames.FirstOrDefault(c => tokens[i].IsWord(c.Command) && !own.Contains(c.Command));
                if (command.Command is null) continue;
                var args = CallArguments(tokens, i + 2);
                if (args.Count == 0) continue;
                var name = args[0] is [{ Kind: TokenKind.String } literal] ? literal.Text : null;
                string Arg(int n) => n < args.Count ? string.Concat(args[n].Select(t => t.Kind == TokenKind.String ? "\"" + t.Text + "\"" : t.Text)) : "";
                sites.Add(command.Kind == TweakKind.Switch
                    ? new TweakSite(file, tokens[i].Line, tokens[i].Column, name, command.Kind, Arg(1), null, null)
                    : new TweakSite(file, tokens[i].Line, tokens[i].Column, name, command.Kind, Arg(1), Arg(2), Arg(3)));
            }
        return sites;
    }

    /// <summary>The comma-separated arguments of a call whose "(" is just before <paramref name="from"/>, up to its ")".</summary>
    static List<List<Token>> CallArguments(List<Token> tokens, int from)
    {
        var args = new List<List<Token>>();
        var current = new List<Token>();
        var depth = 0;
        for (var i = from; i < tokens.Count; i++)
        {
            var t = tokens[i];
            if (t.Text == ")" && depth == 0) break;
            if (t.Text == "(") depth++;
            if (t.Text == ")") depth--;
            if (t.Text == "," && depth == 0)
            {
                args.Add(current);
                current = [];
                continue;
            }
            current.Add(t);
        }
        if (current.Count > 0 || args.Count > 0) args.Add(current);
        return args;
    }

    static IEnumerable<BlitzDiagnostic> TweakWarnings(List<Source> sources)
    {
        var sites = Sites(sources);
        var first = new Dictionary<string, TweakSite>(StringComparer.OrdinalIgnoreCase);
        var warnedTwice = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var site in sites)
        {
            if (site.Name is null)
            {
                yield return new BlitzDiagnostic(site.File, site.Line, site.Column, TweakNameNotLiteral,
                    $"The name of this {CommandOf(site.Kind)} is not text in quotes, so bolt check --tweaks cannot list it. Write it as \"group/name\".");
                continue;
            }
            if (Number(site.Default) is { } value && Number(site.Low) is { } low && Number(site.High) is { } high)
            {
                if (low > high) (low, high) = (high, low);
                if (value < low || value > high)
                    yield return new BlitzDiagnostic(site.File, site.Line, site.Column, TweakDefaultOutsideRange,
                        $"{CommandOf(site.Kind)} \"{site.Name}\" has default {site.Default}, outside its range {site.Low} to {site.High}.");
            }
            if (!first.TryGetValue(site.Name, out var earlier))
                first[site.Name] = site;
            else if (!Same(earlier, site) && warnedTwice.Add(site.Name))
                yield return new BlitzDiagnostic(site.File, site.Line, site.Column, TweakDeclaredTwice,
                    $"\"{site.Name}\" is asked for here as {CommandOf(site.Kind)} with default {site.Default}" +
                    (site.Low is null ? "" : $", range {site.Low} to {site.High}") +
                    $", but first at line {earlier.Line} of {Path.GetFileName(earlier.File)} with default {earlier.Default}" +
                    (earlier.Low is null ? "" : $", range {earlier.Low} to {earlier.High}") +
                    ". The first one asked for at run time is used; give every call the same values.");
        }
    }

    static bool Same(TweakSite a, TweakSite b) => a.Kind == b.Kind && SameText(a.Default, b.Default) && SameText(a.Low, b.Low) && SameText(a.High, b.High);

    static bool SameText(string? a, string? b) =>
        Number(a) is { } x && Number(b) is { } y ? x == y : string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    static double? Number(string? text) =>
        text is not null && double.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v) ? v : null;

    static string CommandOf(TweakKind kind) => kind switch { TweakKind.Int => "TweakInt", TweakKind.Switch => "TweakOn", _ => "Tweak" };
}
