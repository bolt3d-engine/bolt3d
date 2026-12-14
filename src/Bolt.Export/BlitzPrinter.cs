using System.Diagnostics.CodeAnalysis;
using Bolt.Blitz;

namespace Bolt.Export;

/// <summary>A Blitz program printed as one C# file: the code, the source files it was printed from (relative to the main
/// program's folder, with <c>/</c>; the main one first), and the commands it calls that Bolt does not implement.</summary>
public sealed record PrintedSource(string Code, IReadOnlyList<string> Files, IReadOnlyCollection<string> CommandsMissing);

/// <summary>Prints Blitz programs as C# that builds against Bolt's libraries and runs as <c>bolt run</c> runs the
/// program, on a runtime that needs no run-time code generation.</summary>
public static class BlitzPrinter
{
    /// <summary>Loads, binds and prints a program and its Include files, in release mode (an exported program is always
    /// release). Throws <see cref="BlitzCompileException"/> as <see cref="BlitzProgram.Load"/> does.</summary>
    /// <param name="options">Only the command classes are used; the program is printed in release mode whatever
    /// <see cref="BlitzRunOptions.Debug"/> says.</param>
    [RequiresDynamicCode(CompilingHalf.Message)]
    [RequiresUnreferencedCode(CompilingHalf.Message)]
    public static PrintedSource PrintFile(string mainFile, BlitzRunOptions? options = null)
    {
        var parsed = ProgramLoader.Load(mainFile);
        var release = new BlitzRunOptions { Debug = false };
        foreach (var commands in options?.Commands ?? []) release.Commands.Add(commands);
        var bound = BlitzProgram.Bind(parsed, release);
        var name = RelativeTo(parsed.MainFile);
        var code = ProgramPrinter.Print(ProgramCompiler.Trees(bound), name, parsed.Files);
        return new PrintedSource(code, parsed.Files.Select(name).ToList(), bound.Program.CommandsMissing.ToList());
    }

    /// <summary>The name a source file is printed by, so that no path of the computer the program was printed on is in
    /// the printed code. A file in <paramref name="mainFile"/>'s folder or below prints relative to that folder, with
    /// <c>/</c>. A file outside it keeps its <c>..</c> parts only while it shares the first folder below the root with the
    /// main file's folder (both under <c>/Users</c>, say, or both under <c>C:\Games</c>); any other file (on another
    /// drive or root, or under another top-level folder such as <c>/Volumes</c>, or any file when the main folder is the
    /// root itself) keeps only its file name.</summary>
    internal static Func<string, string> RelativeTo(string mainFile)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(mainFile))!;
        var root = Path.GetPathRoot(folder);
        var top = TopFolder(folder);
        return file =>
        {
            var full = Path.GetFullPath(file);
            if (!string.Equals(Path.GetPathRoot(full), root, StringComparison.OrdinalIgnoreCase)) return Path.GetFileName(full);
            var relative = Path.GetRelativePath(folder, full).Replace('\\', '/');
            if (relative != ".." && !relative.StartsWith("../", StringComparison.Ordinal)) return relative;
            return top.Length > 0 && string.Equals(TopFolder(full), top, StringComparison.OrdinalIgnoreCase)
                ? relative : Path.GetFileName(full);
        };
    }

    /// <summary>The first folder below a full path's root: <c>Users</c> for <c>/Users/me/game</c>; empty for the root.</summary>
    static string TopFolder(string full)
    {
        var rest = full[(Path.GetPathRoot(full)?.Length ?? 0)..];
        var end = rest.IndexOfAny([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]);
        return end < 0 ? rest : rest[..end];
    }
}
