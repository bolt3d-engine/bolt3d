using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Bolt.Blitz.Tests.Commands;

/// <summary>Writes docs/reports/command-coverage.md when BOLT_WRITE_CORPUS_REPORT is 1 (otherwise next to the test assembly):
/// every Blitz3D command, the bbruntime file that declares it, whether it is implemented, and how many bundled programs use it.</summary>
public partial class CommandCoverageReport
{
    [GeneratedRegex("""^[ \t]*rtSym[ \t]*\([ \t]*"((?:[^"\\\r\n]|\\.)*)"[ \t]*,""", RegexOptions.Multiline)]
    private static partial Regex SymbolCall();

    static Dictionary<string, string> ModuleFiles()
    {
        var modules = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Corpus.Root, "bbruntime"), "*.cpp").Order(StringComparer.Ordinal))
            foreach (Match m in SymbolCall().Matches(File.ReadAllText(file, Encoding.Latin1)))
            {
                var symbol = m.Groups[1].Value;
                if (symbol.StartsWith('_')) continue;
                modules.TryAdd(RuntimeSymbolReader.Parse(Regex.Replace(symbol, @"\\(.)", "$1")).Name, Path.GetFileName(file));
            }
        return modules;
    }

    [Fact] public void Write()
    {
        var root = CorpusParseReport.RepositoryRoot();
        var inventory = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "docs", "reports", "command-inventory.json")));
        var uses = inventory.RootElement.GetProperty("commands").EnumerateArray()
            .ToDictionary(c => c.GetProperty("name").GetString()!, c => c.GetProperty("programs").GetInt32(), StringComparer.OrdinalIgnoreCase);
        var implemented = new CommandRegistry(CommandRegistry.BuiltInClasses).All
            .Select(c => c.Signature.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var modules = ModuleFiles();

        var rows = CommandTable.Blitz3D.Names
            .Select(n => (Name: n, Module: modules.GetValueOrDefault(n, "?"), Done: implemented.Contains(n), Uses: uses.GetValueOrDefault(n)))
            .OrderByDescending(r => r.Uses).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var used = rows.Where(r => r.Uses > 0).ToList();

        var sb = new StringBuilder();
        sb.AppendLine("# Command coverage").AppendLine();
        sb.AppendLine($"Blitz3D commit `{Corpus.Commit}`.").AppendLine();
        sb.AppendLine($"- Commands in the runtime table: {rows.Count}");
        sb.AppendLine($"- Implemented: {rows.Count(r => r.Done)}");
        sb.AppendLine($"- Commands used by at least one bundled program: {used.Count}, of which implemented: {used.Count(r => r.Done)}").AppendLine();
        sb.AppendLine("| Command | Module | Implemented | Programs using it |").AppendLine("|---|---|---|---:|");
        foreach (var r in rows)
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"| {r.Name} | {r.Module} | {(r.Done ? "yes" : "no")} | {r.Uses} |"));

        var outFile = Environment.GetEnvironmentVariable(CorpusParseReport.WriteVariable) == "1"
            ? Path.Combine(root, "docs", "reports", "command-coverage.md")
            : Path.Combine(AppContext.BaseDirectory, "command-coverage.md");
        Directory.CreateDirectory(Path.GetDirectoryName(outFile)!);
        File.WriteAllText(outFile, sb.ToString());
    }
}
