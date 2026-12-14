using System.Text;
using Bolt.Blitz;

namespace Bolt.Cli;

/// <summary><c>bolt help &lt;topic&gt;</c>: a command's signature and help page, a category's commands, a language page,
/// or one of the guides (agents, cli, differences, export), read from the help folder that ships with Bolt.</summary>
static class CliHelp
{
    /// <summary>The guides that are not under docs/help: the topic word, the file name, and its folder in the repository.</summary>
    static readonly (string Topic, string File, string RepoFolder)[] guides =
    [
        ("agents", "AGENTS.md", ""),
        ("cli", "bolt-cli.md", "docs"),
        ("differences", "blitz-differences.md", "docs"),
    ];

    /// <summary>The variable that names the help folder (docs/help) when it is not found beside Bolt.Cli.</summary>
    public const string HelpVariable = "BOLT_HELP";

    /// <summary>Writes the help for <paramref name="topic"/>. 0 when found, 64 (usage) when nothing matches.</summary>
    public static int Write(string topic, TextWriter stdout, TextWriter stderr, Func<string, string?> environment)
    {
        var help = FindHelpFolder(environment);
        if (help is null)
        {
            stderr.WriteLine($"bolt: the help folder was not found; set {HelpVariable} to the folder that holds commands/ and categories/");
            return BoltCli.ExitUsage;
        }
        var commands = Commands.Value;

        if (string.Equals(topic, "topics", StringComparison.OrdinalIgnoreCase))
        {
            WriteTopics(help, stdout);
            return BoltCli.ExitOk;
        }

        var categoryOnly = topic.StartsWith("category:", StringComparison.OrdinalIgnoreCase);
        if (categoryOnly) topic = topic["category:".Length..];
        var slug = topic.ToLowerInvariant().Replace(' ', '-');
        var category = Path.Combine(help, "categories", slug + ".md");

        if (!categoryOnly && commands.TryGetValue(topic, out var command))
        {
            stdout.WriteLine(command.Signature);
            stdout.WriteLine(command.Implemented
                ? command.Bolt ? "Bolt's own command (not in Blitz3D)." : "Blitz3D command."
                : "Blitz3D command, not implemented in Bolt: it compiles and stops with an error when called.");
            var page = Path.Combine(help, "commands", command.Name + ".md");
            if (File.Exists(page))
            {
                stdout.WriteLine();
                stdout.WriteLine(File.ReadAllText(page).TrimEnd());
            }
            if (File.Exists(category))
            {
                stdout.WriteLine();
                stdout.WriteLine($"{command.Name} is also a category: bolt help category {slug}");
            }
            return BoltCli.ExitOk;
        }

        if (File.Exists(category))
        {
            stdout.WriteLine(File.ReadAllText(category).TrimEnd());
            var members = commands.Values.Where(c => c.Category == slug).OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList();
            if (members.Count > 0)
            {
                stdout.WriteLine();
                stdout.WriteLine("## Commands");
                stdout.WriteLine();
                foreach (var c in members)
                    stdout.WriteLine("  " + c.Signature);
            }
            return BoltCli.ExitOk;
        }

        foreach (var folder in new[] { "language", "tutorials", "cookbook", "guides" })
        {
            var dir = Path.Combine(help, folder);
            if (!Directory.Exists(dir)) continue;
            var match = Directory.EnumerateFiles(dir, "*.md").Order(StringComparer.Ordinal)
                .FirstOrDefault(f => PageWord(f).Equals(slug, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                stdout.WriteLine(File.ReadAllText(match).TrimEnd());
                return BoltCli.ExitOk;
            }
        }

        foreach (var (word, file, repoFolder) in guides)
            if (string.Equals(topic, word, StringComparison.OrdinalIgnoreCase))
            {
                var path = FindGuide(help, file, repoFolder);
                if (path is null)
                {
                    stderr.WriteLine($"bolt: {file} was not found beside the help folder");
                    return BoltCli.ExitUsage;
                }
                stdout.WriteLine(File.ReadAllText(path).TrimEnd());
                return BoltCli.ExitOk;
            }

        var similar = commands.Values.Where(c => c.Name.Contains(topic, StringComparison.OrdinalIgnoreCase))
            .Select(c => c.Name).Order(StringComparer.OrdinalIgnoreCase).Take(20).ToList();
        if (similar.Count == 0)
            similar = commands.Values.Select(c => (c.Name, Distance: Distance(c.Name.ToLowerInvariant(), topic.ToLowerInvariant())))
                .Where(c => c.Distance <= 2).OrderBy(c => c.Distance).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                .Take(5).Select(c => c.Name).ToList();
        stderr.WriteLine($"bolt: no help for '{topic}'");
        if (similar.Count > 0)
            stderr.WriteLine("did you mean: " + string.Join(", ", similar));
        stderr.WriteLine("bolt help topics lists the categories, language pages, tutorials, recipes and guides");
        return BoltCli.ExitUsage;
    }

    /// <summary>The edit distance between two words (insertions, deletions and changes of one letter).</summary>
    static int Distance(string a, string b)
    {
        var row = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++) row[j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            var diagonal = row[0];
            row[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var above = row[j];
                row[j] = Math.Min(Math.Min(row[j] + 1, row[j - 1] + 1), diagonal + (a[i - 1] == b[j - 1] ? 0 : 1));
                diagonal = above;
            }
        }
        return row[b.Length];
    }

    /// <summary>The word a language, tutorial or guide page answers to: its file name without a leading number ("01-first-window"
    /// answers to "first-window").</summary>
    static string PageWord(string file)
    {
        var name = Path.GetFileNameWithoutExtension(file);
        var dash = name.IndexOf('-');
        return dash > 0 && name[..dash].All(char.IsAsciiDigit) ? name[(dash + 1)..] : name;
    }

    static void WriteTopics(string help, TextWriter stdout)
    {
        stdout.WriteLine("bolt help <Command>     a command's signature and page, for example: bolt help EntityBody");
        void List(string title, string folder)
        {
            var dir = Path.Combine(help, folder);
            if (!Directory.Exists(dir)) return;
            var words = Directory.EnumerateFiles(dir, "*.md").Select(PageWord).Order(StringComparer.Ordinal);
            stdout.WriteLine();
            stdout.WriteLine(title + ":");
            stdout.WriteLine("  " + string.Join(" ", words));
        }
        List("Categories (the page and its commands; bolt help category <name> for graphics, input, string, text)", "categories");
        List("Language", "language");
        List("Tutorials", "tutorials");
        List("Cookbook", "cookbook");
        stdout.WriteLine();
        stdout.WriteLine("Guides:");
        stdout.WriteLine("  agents (writing and checking programs as a coding agent), cli (every option of bolt),");
        stdout.WriteLine("  differences (what Bolt does differently from Blitz3D, and the rules of Bolt's own commands),");
        stdout.WriteLine("  export (making an app of a game: the tools, what goes in, saves, signing, licences)");
    }

    /// <summary>The help folder: <see cref="HelpVariable"/>, else help/ beside Bolt.Cli (the installed app), else docs/help
    /// in a folder above it (a build in the repository).</summary>
    public static string? FindHelpFolder(Func<string, string?> environment)
    {
        if (environment(HelpVariable) is { Length: > 0 } named)
            return Directory.Exists(named) ? named : null;
        var beside = Path.Combine(AppContext.BaseDirectory, "help");
        if (Directory.Exists(Path.Combine(beside, "commands")))
            return beside;
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var docs = Path.Combine(dir.FullName, "docs", "help");
            if (Directory.Exists(Path.Combine(docs, "commands")))
                return docs;
        }
        return null;
    }

    /// <summary>A guide: agent/ beside the help folder (the installed app), else its place in the repository above docs/help.</summary>
    static string? FindGuide(string help, string file, string repoFolder)
    {
        var parent = Path.GetDirectoryName(Path.GetFullPath(help).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (parent is null) return null;
        var installed = Path.Combine(parent, "agent", file);
        if (File.Exists(installed)) return installed;
        // docs/help → the repository root is two folders up.
        var root = Path.GetDirectoryName(parent);
        if (root is null) return null;
        var inRepo = Path.Combine(root, repoFolder, file);
        return File.Exists(inRepo) ? inRepo : null;
    }

    internal sealed record CommandHelp(string Name, string Signature, bool Implemented, bool Bolt, string Category);

    static readonly Lazy<Dictionary<string, CommandHelp>> Commands = new(Build);

    /// <summary>Every command Bolt knows: Blitz3D's table merged with the commands Bolt implements, as the IDE's catalog does.</summary>
    static Dictionary<string, CommandHelp> Build()
    {
        var implementations = new CommandRegistry(CommandRegistry.BuiltInClasses);
        var merged = CommandTable.Blitz3D.Merge(implementations.All.Select(c => c.Signature));
        var result = new Dictionary<string, CommandHelp>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in merged.Names)
        {
            merged.TryGet(name, out var signature);
            bool implemented, returns;
            string category;
            if (implementations.TryGet(name, out var bound))
            {
                implemented = true;
                returns = bound.Method.ReturnType != typeof(void);
                category = CategoryOf(bound.Method.DeclaringType!.Name);
            }
            else
            {
                // Stop is built by the compiler itself.
                implemented = string.Equals(name, "Stop", StringComparison.OrdinalIgnoreCase);
                returns = signature!.ReturnTag.Kind != BlitzKind.Unspecified;
                category = implemented ? "system" : "not-implemented";
            }
            var bolt = !CommandTable.Blitz3D.TryGet(name, out _);
            result[name] = new CommandHelp(signature!.Name, SignatureOf(signature, returns), implemented, bolt, category);
        }
        return result;
    }

    /// <summary>The help category of a command class: the IDE's category title (Bolt.Ide.Core Categories), as the file name
    /// of its page in docs/help/categories.</summary>
    internal static string CategoryOf(string className)
    {
        var title = className switch
        {
            "World3DCommands" => "3d-world",
            "CameraEffectCommands" => "camera-effects",
            "MathCommands" => "maths",
            "BodyCommands" => "physics-2d",
            "PhysicsCommands" or "JointCommands" => "physics-3d",
            _ => className.EndsWith("Commands", StringComparison.Ordinal) ? className[..^"Commands".Length] : className,
        };
        return title.ToLowerInvariant();
    }

    /// <summary>The signature as the IDE shows it: <c>Graphics width,height[,depth=0,mode=0]</c>, <c>LoadImage(bmpfile$)</c>.</summary>
    static string SignatureOf(CommandSignature c, bool returnsValue)
    {
        var text = new StringBuilder(c.Name);
        if (returnsValue) text.Append(Marker(c.ReturnTag));
        var firstOptional = c.Parameters.Count;
        while (firstOptional > 0 && c.Parameters[firstOptional - 1].DefaultText is not null)
            firstOptional--;
        text.Append(returnsValue ? "(" : c.Parameters.Count > 0 ? " " : "");
        for (var i = 0; i < c.Parameters.Count; i++)
        {
            var p = c.Parameters[i];
            if (i == firstOptional) text.Append(i == 0 ? "[" : "[,");
            else if (i > 0) text.Append(',');
            text.Append(p.Name).Append(Marker(p.Tag));
            if (p.DefaultText is not null) text.Append('=').Append(p.DefaultText);
        }
        if (firstOptional < c.Parameters.Count) text.Append(']');
        if (returnsValue) text.Append(')');
        return text.ToString();
    }

    static string Marker(TypeTag tag) => tag.Kind switch
    {
        BlitzKind.Float => "#",
        BlitzKind.String => "$",
        _ => "",
    };
}
