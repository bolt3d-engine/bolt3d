using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Bolt.Blitz;

// dotnet run --project tools/CorpusReport -- <blitz3d-root> <output-folder>
if (args.Length != 2)
{
    Console.Error.WriteLine("usage: CorpusReport <blitz3d-root> <output-folder>");
    return 2;
}

var root = Path.GetFullPath(args[0]);
var outDir = Path.GetFullPath(args[1]);
var release = Path.Combine(root, "_release");
var commands = RuntimeSymbolReader.ReadFrom(Path.Combine(root, "bbruntime"));
var files = Directory.EnumerateFiles(release, "*.bb", SearchOption.AllDirectories)
    .Select(Path.GetFullPath).OrderBy(f => f, StringComparer.Ordinal).ToList();

string Relative(string file) => Path.GetRelativePath(root, file).Replace(Path.DirectorySeparatorChar, '/');

// A program is a file that no other file includes; an include-only file is part of the programs that include it.
var included = IncludedFiles(files);
var covered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
var programs = new List<Entry>();
var notAnalysed = new List<(string Path, string Reason)>();

void Analyse(string file)
{
    try
    {
        var parsed = ProgramLoader.Load(file);
        var bound = ProgramBinder.Bind(parsed, commands);
        foreach (var f in parsed.Files) covered.Add(Path.GetFullPath(f));
        var path = Relative(file);
        programs.Add(new Entry(path, GroupOf(path), bound.CommandsUsed.Select(c => c.ToLowerInvariant()).Distinct().Order(StringComparer.Ordinal).ToList()));
    }
    catch (Exception ex)
    {
        notAnalysed.Add((Relative(file), ex.Message.Replace(root + Path.DirectorySeparatorChar, "").Replace(Path.DirectorySeparatorChar, '/')));
    }
}

foreach (var file in files.Where(f => !included.Contains(f))) Analyse(file);
foreach (var file in files.Where(f => included.Contains(f) && !covered.Contains(f))) Analyse(file);

const string Mak = "samples/mak";
var counts = new Dictionary<string, (int Programs, int Mak)>();
foreach (var p in programs)
    foreach (var c in p.Commands)
    {
        counts.TryGetValue(c, out var n);
        counts[c] = (n.Programs + 1, n.Mak + (p.Group == Mak ? 1 : 0));
    }
var inventory = counts
    .Select(kv => new CommandCount(kv.Key, kv.Value.Programs, kv.Value.Mak))
    .OrderByDescending(c => c.MakPrograms).ThenByDescending(c => c.Programs).ThenBy(c => c.Name, StringComparer.Ordinal)
    .ToList();
var unused = commands.Names.Select(n => n.ToLowerInvariant()).Distinct().Where(n => !counts.ContainsKey(n)).Order(StringComparer.Ordinal).ToList();

var dirName = Path.GetFileName(root.TrimEnd(Path.DirectorySeparatorChar));
var commit = Regex.IsMatch(dirName, "^[0-9a-f]{40}$") ? dirName : "unknown";

Directory.CreateDirectory(outDir);
var json = new
{
    commit,
    programs = programs.OrderBy(p => p.Path, StringComparer.Ordinal).Select(p => new { path = p.Path, group = p.Group, commands = p.Commands }),
    commands = inventory.Select(c => new { name = c.Name, programs = c.Programs, makPrograms = c.MakPrograms }),
};
File.WriteAllText(Path.Combine(outDir, "command-inventory.json"),
    JsonSerializer.Serialize(json, new JsonSerializerOptions { WriteIndented = true }) + "\n");

var mak = programs.Where(p => p.Group == Mak).OrderBy(p => p.Commands.Count).ThenBy(p => p.Path, StringComparer.Ordinal).ToList();
var sb = new StringBuilder();
sb.AppendLine("# Command inventory of the bundled Blitz3D programs").AppendLine();
sb.AppendLine($"Blitz3D commit `{commit}`. {programs.Count} programs analysed, {notAnalysed.Count} not analysed. Include-only files count as part of the programs that include them.").AppendLine();
sb.AppendLine("## Totals").AppendLine();
sb.AppendLine($"- Distinct commands used anywhere: {inventory.Count}");
sb.AppendLine($"- Distinct commands used by `{Mak}` programs: {inventory.Count(c => c.MakPrograms > 0)}");
sb.AppendLine($"- Commands in the runtime table: {unused.Count + inventory.Count}").AppendLine();
sb.AppendLine($"## `{Mak}` programs ({mak.Count}), fewest distinct commands first").AppendLine();
sb.AppendLine("| Program | Distinct commands |").AppendLine("|---|---:|");
foreach (var p in mak) sb.AppendLine($"| {p.Path} | {p.Commands.Count} |");
sb.AppendLine().AppendLine("## All commands used").AppendLine();
sb.AppendLine("Sorted by programs in `samples/mak`, then programs overall, then name.").AppendLine();
sb.AppendLine("| Command | Programs | Mak programs |").AppendLine("|---|---:|---:|");
foreach (var c in inventory) sb.AppendLine($"| {c.Name} | {c.Programs} | {c.MakPrograms} |");
sb.AppendLine().AppendLine($"## Runtime commands no bundled program uses ({unused.Count})").AppendLine();
foreach (var u in unused) sb.AppendLine($"- {u}");
sb.AppendLine().AppendLine("## Not analysed").AppendLine();
if (notAnalysed.Count == 0) sb.AppendLine("None.");
foreach (var (path, reason) in notAnalysed) sb.AppendLine($"- `{path}`: {reason}");
File.WriteAllText(Path.Combine(outDir, "command-inventory.md"), sb.ToString());

Console.WriteLine($"{programs.Count} programs, {inventory.Count} distinct commands, {mak.Count} in {Mak}, {notAnalysed.Count} not analysed.");
return 0;

// The first two folders under _release, e.g. samples/mak or Games/wing_ring.
static string GroupOf(string relativePath)
{
    var parts = relativePath.Split('/').Skip(1).SkipLast(1).Take(2); // drop "_release" and the file name
    return string.Join('/', parts);
}

static HashSet<string> IncludedFiles(IReadOnlyList<string> all)
{
    var include = new Regex("(?<![A-Za-z0-9_])include[ \t]*\"([^\"\r\n]*)\"", RegexOptions.IgnoreCase);
    var known = new HashSet<string>(all, StringComparer.OrdinalIgnoreCase);
    var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach (var file in all)
    {
        var text = Encoding.Latin1.GetString(File.ReadAllBytes(file));
        foreach (var raw in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var semi = raw.IndexOf(';');
            var line = semi >= 0 ? raw[..semi] : raw;
            foreach (Match m in include.Matches(line))
            {
                var full = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, m.Groups[1].Value.Replace("\\", "/")));
                if (known.Contains(full) && !full.Equals(file, StringComparison.OrdinalIgnoreCase)) set.Add(full);
            }
        }
    }
    return set;
}

record Entry(string Path, string Group, IReadOnlyList<string> Commands);
record CommandCount(string Name, int Programs, int MakPrograms);
