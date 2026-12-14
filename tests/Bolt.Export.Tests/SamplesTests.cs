using Bolt.Blitz;

namespace Bolt.Export.Tests;

/// <summary>Every sample and game prints as one C# file that compiles: once through the public <see cref="BlitzPrinter"/>
/// in release mode, and once in debug mode, which the test suites also run. One row per <c>main.bb</c>, counted from disk,
/// so a failure names the sample and a new sample is covered without a change here.</summary>
public class SamplesTests
{
    public static TheoryData<string> Programs() =>
        new(Directory.GetFiles(Path.Combine(Repo.Root, "samples", "blitz"), "main.bb", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(Repo.Root, p)));

    [Theory, MemberData(nameof(Programs))]
    public void Every_sample_prints_and_compiles(string file)
    {
        var printed = BlitzPrinter.PrintFile(Path.Combine(Repo.Root, file));
        Assert.DoesNotContain(Repo.Root, printed.Code);
        Assert.DoesNotContain(Repo.Root.Replace('\\', '/'), printed.Code);
        Assert.DoesNotContain(Repo.Root.Replace("\\", "\\\\"), printed.Code);   // as a C# string literal escapes it
        Assert.DoesNotContain('\r', printed.Code);   // the same file on every system: lines end with \n
        _ = RoslynBackend.Load(printed.Code);   // throws with the compile errors
    }

    [Theory, MemberData(nameof(Programs))]
    public void Every_sample_prints_and_compiles_in_debug(string file)
    {
        var path = Path.Combine(Repo.Root, file);
        var trees = ProgramCompiler.Trees(BlitzProgram.Bind(ProgramLoader.Load(path), new BlitzRunOptions { Debug = true }));
        var code = ProgramPrinter.Print(trees, BlitzPrinter.RelativeTo(path));
        _ = RoslynBackend.CompileAssembly(code);   // throws with the compile errors
    }
}

/// <summary>The repository's root: the folder that holds <c>Bolt.sln</c>, found by walking up from the test assembly's folder.</summary>
internal static class Repo
{
    public static string Root { get; } = Find();

    static string Find()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "Bolt.sln"))) root = Path.GetDirectoryName(root)!;
        return root;
    }
}
