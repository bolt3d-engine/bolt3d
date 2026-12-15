using System.Globalization;
using System.Reflection;
using System.Text;

namespace Bolt.Cli;

/// <summary><c>bolt new game &lt;folder&gt;</c>: writes the game template embedded in this program (Templates/game, and
/// the agent skill) into a new folder, with the title put in.</summary>
static class GameTemplate
{
    const string Prefix = "template/";

    /// <summary>The template's files: path inside the new folder (with /) and text, before the title is put in.</summary>
    public static IEnumerable<(string Path, string Text)> Files()
    {
        var assembly = typeof(GameTemplate).Assembly;
        foreach (var name in assembly.GetManifestResourceNames().Order(StringComparer.Ordinal))
        {
            if (!name.StartsWith(Prefix, StringComparison.Ordinal)) continue;
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var path = name[Prefix.Length..].Replace('\\', '/');
            // Files that start with a dot are kept under other names in the repository.
            if (path == "gitignore.txt") path = ".gitignore";
            yield return (path, reader.ReadToEnd());
        }
    }

    /// <summary>"my-space_game" → "My Space Game".</summary>
    public static string TitleFrom(string folder)
    {
        var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));
        var words = name.Split(['-', '_', ' ', '.'], StringSplitOptions.RemoveEmptyEntries);
        var title = string.Join(' ', words.Select(w => char.ToUpper(w[0], CultureInfo.InvariantCulture) + w[1..]));
        return title.Length > 0 ? title : "My Game";
    }

    public static int Create(string folder, string? title, TextWriter stdout, TextWriter stderr)
    {
        var target = Path.GetFullPath(folder);
        if (File.Exists(target) || Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any())
        {
            stderr.WriteLine($"bolt: {folder} already exists and is not an empty folder; choose another name");
            return BoltCli.ExitUsage;
        }
        title ??= TitleFrom(folder);
        var count = 0;
        foreach (var (path, text) in Files())
        {
            var file = Path.Combine(target, path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, text.Replace("{{TITLE}}", title));
            count++;
        }
        var main = Path.Combine(folder, "main.bb");
        stdout.WriteLine($"Made \"{title}\" in {folder} ({count} files): a GUI menu, settings kept as preferences, credits, pause,");
        stdout.WriteLine("a small 3D game to replace with your own, and an autotest that plays it.");
        stdout.WriteLine();
        stdout.WriteLine($"  bolt run {main}");
        stdout.WriteLine($"  bolt run {main} --headless --mute --fixed-time --frames 3000 --timeout 60 -- autotest");
        stdout.WriteLine();
        stdout.WriteLine("README.md says how it is laid out and how to check it; AGENTS.md and .claude/skills/bolt3d are for coding agents.");
        return BoltCli.ExitOk;
    }
}
