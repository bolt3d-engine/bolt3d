using System.Text;
using System.Text.RegularExpressions;

namespace Bolt.Blitz.Tests.Commands;

/// <summary>docs/reports/m2-command-scope.md: every command declared in bbruntime/bbblitz3d.cpp, in exactly one of the two
/// lists of Milestone 2 (in scope, or out of scope and left as "not implemented").</summary>
public partial class CommandScopeTests
{
    [GeneratedRegex("""^[ \t]*rtSym[ \t]*\([ \t]*"((?:[^"\\\r\n]|\\.)*)"[ \t]*,""", RegexOptions.Multiline)]
    private static partial Regex SymbolCall();

    [GeneratedRegex(@"^## (In scope|Out of scope) \((\d+)\)\s*$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^- `([A-Za-z0-9_]+)`")]
    private static partial Regex Item();

    static (List<string> In, List<string> Out, int InCount, int OutCount) ReadScope()
    {
        var path = Path.Combine(CorpusParseReport.RepositoryRoot(), "docs", "reports", "m2-command-scope.md");
        List<string> inScope = [], outOfScope = [];
        List<string>? current = null;
        int inCount = -1, outCount = -1;
        foreach (var line in File.ReadAllLines(path))
        {
            if (Heading().Match(line) is { Success: true } h)
            {
                var n = int.Parse(h.Groups[2].Value);
                if (h.Groups[1].Value == "In scope") { current = inScope; inCount = n; }
                else { current = outOfScope; outCount = n; }
            }
            else if (line.StartsWith("## "))
                current = null;
            else if (current is not null && Item().Match(line) is { Success: true } m)
                current.Add(m.Groups[1].Value);
        }
        return (inScope, outOfScope, inCount, outCount);
    }

    static HashSet<string> Blitz3DFileCommands()
    {
        var text = File.ReadAllText(Path.Combine(Corpus.Root, "bbruntime", "bbblitz3d.cpp"), Encoding.Latin1);
        return SymbolCall().Matches(text)
            .Select(m => RuntimeSymbolReader.Parse(Regex.Replace(m.Groups[1].Value, @"\\(.)", "$1")).Name)
            .ToHashSet(StringComparer.Ordinal);
    }

    [Fact]
    public void The_two_lists_hold_every_command_of_bbblitz3d_cpp_once_as_the_command_table_spells_it()
    {
        var (inScope, outOfScope, inCount, outCount) = ReadScope();
        Assert.Equal(inCount, inScope.Count);
        Assert.Equal(outCount, outOfScope.Count);
        var all = inScope.Concat(outOfScope).ToList();
        Assert.Empty(all.GroupBy(n => n, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key));
        foreach (var name in all)
        {
            Assert.True(CommandTable.Blitz3D.TryGet(name, out var signature), $"{name} is not in the command table");
            Assert.Equal(signature.Name, name);
        }
        var declared = Blitz3DFileCommands();
        Assert.Equal(declared.Order(StringComparer.Ordinal), all.Order(StringComparer.Ordinal));
    }

    /// <summary>The groups of the out-of-scope list (its "### " headings) that Milestone 3 implements.</summary>
    static readonly HashSet<string> ImplementedInMilestone3 =
    [
        "Collisions",
        "Picking",
    ];

    /// <summary>The out-of-scope commands outside the groups of <see cref="ImplementedInMilestone3"/>.</summary>
    static List<string> StillOutOfScope()
    {
        var path = Path.Combine(CorpusParseReport.RepositoryRoot(), "docs", "reports", "m2-command-scope.md");
        List<string> names = [];
        bool outOfScope = false, skipped = false;
        foreach (var line in File.ReadAllLines(path))
        {
            if (Heading().Match(line) is { Success: true } h)
                outOfScope = h.Groups[1].Value == "Out of scope";
            else if (line.StartsWith("## "))
                outOfScope = false;
            else if (line.StartsWith("### "))
                skipped = ImplementedInMilestone3.Contains(line[4..].Trim());
            else if (outOfScope && !skipped && Item().Match(line) is { Success: true } m)
                names.Add(m.Groups[1].Value);
        }
        return names;
    }

    [Fact]
    public void No_command_out_of_scope_is_implemented()
    {
        var implemented = new CommandRegistry(CommandRegistry.BuiltInClasses).All
            .Select(c => c.Signature.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var wrongly = StillOutOfScope().Where(implemented.Contains).ToList();
        Assert.True(wrongly.Count == 0, "implemented although out of scope: " + string.Join(", ", wrongly));
    }
}
