using System.Text;
using Bolt.Blitz;
using Bolt.Ide.Core;

namespace Bolt.Ide.Tests.Core;

public sealed class CompileCheckTests : IDisposable
{
    readonly string root = Path.Combine(Path.GetTempPath(), "bolt-ide-diag-" + Guid.NewGuid().ToString("N"));

    public CompileCheckTests() => Directory.CreateDirectory(root);

    public void Dispose() => Directory.Delete(root, true);

    string Write(string name, string text)
    {
        var path = Path.Combine(root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, Encoding.Latin1.GetBytes(text));
        return path;
    }

    static BlitzCompileException LoadError(string main) =>
        Assert.Throws<BlitzCompileException>(() => BlitzProgram.Load(main));

    [Fact]
    public void SameErrorAsLoad_SingleFile()
    {
        var main = Write("main.bb", "Graphics 640,480\nWhile\n");
        var expected = LoadError(main);
        var d = Assert.Single(CompileCheck.Check(main, CompileCheck.ReadDisk, CancellationToken.None));
        Assert.Equal(DiagnosticSeverity.Error, d.Severity);
        Assert.Equal(expected.Text, d.Text);
        Assert.Equal(expected.Position.File, d.File);
        Assert.Equal(expected.Position.Line, d.Line);
        Assert.Equal(expected.Position.Column, d.Column);
    }

    [Fact]
    public void SameErrorAsLoad_NestedInclude()
    {
        var main = Write("main.bb", "Include \"sub/a.bb\"\nPrint 1\n");
        Write("sub/a.bb", "Include \"b.bb\"\n");
        var b = Write("b.bb", "Print 1\nWhile\n");
        var expected = LoadError(main);
        var d = Assert.Single(CompileCheck.Check(main, CompileCheck.ReadDisk, CancellationToken.None));
        Assert.Equal(expected.Text, d.Text);
        Assert.Equal(expected.Position.Line, d.Line);
        Assert.Equal(expected.Position.Column, d.Column);
        Assert.Equal(expected.Position.File, d.File);
        Assert.Equal(b, d.File, ignoreCase: true);
    }

    [Fact]
    public void TabTextReplacesDisk()
    {
        var main = Write("main.bb", "Include \"b.bb\"\n");
        var b = Write("b.bb", "While\n");
        string? Tab(string fixedText, string path) => path.Equals(b, StringComparison.OrdinalIgnoreCase) ? fixedText : CompileCheck.ReadDisk(path);
        Assert.Empty(CompileCheck.Check(main, p => Tab("Print 1\n", p), CancellationToken.None));

        File.WriteAllText(b, "Print 1\n");
        var d = Assert.Single(CompileCheck.Check(main, p => Tab("While\n", p), CancellationToken.None));
        Assert.Equal(DiagnosticSeverity.Error, d.Severity);
        Assert.Equal(b, d.File, ignoreCase: true);
    }

    [Fact]
    public void MissingInclude()
    {
        var main = Write("main.bb", "Print 1\nInclude \"nope.bb\"\n");
        var d = Assert.Single(CompileCheck.Check(main, CompileCheck.ReadDisk, CancellationToken.None));
        Assert.Equal("Unable to open include file 'nope.bb'", d.Text);
        Assert.Equal(2, d.Line);
        Assert.Equal(LoadError(main).Position.Column, d.Column);
    }

    [Fact]
    public void MissingMainFile()
    {
        var main = Path.Combine(root, "absent.bb");
        var d = Assert.Single(CompileCheck.Check(main, CompileCheck.ReadDisk, CancellationToken.None));
        Assert.Equal(DiagnosticSeverity.Error, d.Severity);
        Assert.Equal(1, d.Line);
        Assert.Equal(0, d.Column);
        Assert.Contains("absent.bb", d.Text);
    }

    [Fact]
    public void NotImplementedCallSites()
    {
        var main = Write("main.bb", "RuntimeStats\nPrint 1\nRuntimeStats\nPrint \"RuntimeStats\" ; RuntimeStats\n");
        var found = CompileCheck.Check(main, CompileCheck.ReadDisk, CancellationToken.None);
        Assert.Equal(2, found.Count);
        Assert.All(found, d => Assert.Equal(DiagnosticSeverity.NotImplemented, d.Severity));
        Assert.Equal([1, 3], found.Select(d => d.Line));
        Assert.All(found, d => Assert.Equal(1, d.Column));
        Assert.All(found, d => Assert.Equal(main, d.File, ignoreCase: true));
    }

    [Fact]
    public void NotImplementedInInclude_NamesTheIncludedFile()
    {
        var main = Write("main.bb", "Include \"b.bb\"\n");
        var b = Write("b.bb", "Print 1\n  RuntimeStats\n");
        var d = Assert.Single(CompileCheck.Check(main, CompileCheck.ReadDisk, CancellationToken.None));
        Assert.Equal(b, d.File, ignoreCase: true);
        Assert.Equal(2, d.Line);
        Assert.Equal(3, d.Column);
    }

    [Fact]
    public void EverySampleAndTutorialIsClean()
    {
        var all = Directory.GetFiles(Path.Combine(ScannerTests.RepoRoot(), "samples", "blitz"), "*.bb", SearchOption.AllDirectories)
            .Select(Path.GetFullPath).ToList();
        var included = ProgramLoader.IncludedFilesOf(all);
        var mains = all.Where(f => !included.Contains(f)).ToList();
        Assert.NotEmpty(mains);
        foreach (var main in mains)
            Assert.True(CompileCheck.Check(main, CompileCheck.ReadDisk, CancellationToken.None).Count == 0, main);
    }

    [Fact]
    public void IncludeOnlyFile_CheckedThroughItsMain()
    {
        var island = Path.Combine(ScannerTests.RepoRoot(), "samples", "blitz", "island");
        var world = Path.Combine(island, "src", "world.bb");
        var main = ProgramFiles.MainFileFor(world, [world], CompileCheck.ReadDisk, dir => Directory.GetFiles(dir, "*.bb"));
        Assert.NotEqual(world, main);
        Assert.Empty(CompileCheck.Check(main, CompileCheck.ReadDisk, CancellationToken.None));
    }

    [Fact]
    public void CancelledBeforeStart_ReturnsEmpty()
    {
        var main = Write("main.bb", "While\n");
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Empty(CompileCheck.Check(main, CompileCheck.ReadDisk, cts.Token));
    }

    [Fact]
    public void NeverRuns()
    {
        var main = Write("main.bb", "RuntimeError \"ran\"\n");
        Assert.Empty(CompileCheck.Check(main, CompileCheck.ReadDisk, CancellationToken.None));
    }

    [Fact]
    public void ReadDisk_MatchesExistingCase_AndIsNullWhenAbsent()
    {
        var path = Write("Mixed.bb", "Print \"\u00e9\"");
        Assert.Equal("Print \"\u00e9\"", CompileCheck.ReadDisk(path.Replace("Mixed", "mIXED")));
        Assert.Null(CompileCheck.ReadDisk(Path.Combine(root, "none.bb")));
    }

    [Fact]
    public void MissingMainFile_BothLoadersThrowTheSameException()
    {
        var full = Path.Combine(root, "absent.bb");
        var expected = $"Unable to open main file '{full}'";
        Assert.Equal(expected, Assert.Throws<FileNotFoundException>(() => BlitzProgram.Load(full)).Message);
        Assert.Equal(expected, Assert.Throws<FileNotFoundException>(() => BlitzProgram.LoadWith(full, CompileCheck.ReadDisk)).Message);
    }

    [Fact]
    public void WrongCaseMainFile_LoadStringStillThrowsWhereNamesAreCaseSensitive()
    {
        var main = Write("main.bb", "Print 1\n");
        var wrong = Path.Combine(root, "MAIN.bb");
        // Windows and macOS (by default) ignore case: there MAIN.bb is main.bb and the load succeeds.
        if (File.Exists(wrong)) return;
        Assert.Throws<FileNotFoundException>(() => BlitzProgram.Load(wrong));
    }

    [Fact]
    public void OtherCompilerException_IsAnInternalError()
    {
        var main = Write("main.bb", "Include \"b.bb\"\n");
        var d = Assert.Single(CompileCheck.Check(main, p => p.EndsWith("b.bb", StringComparison.OrdinalIgnoreCase)
            ? throw new InvalidOperationException("boom") : CompileCheck.ReadDisk(p), CancellationToken.None));
        Assert.Equal(DiagnosticSeverity.Error, d.Severity);
        Assert.Equal(1, d.Line);
        Assert.Equal(0, d.Column);
        Assert.Equal("Internal compiler error: InvalidOperationException: boom", d.Text);
    }

    [Fact]
    public void CancelledDuringCompile_ReturnsEmpty()
    {
        var main = Write("main.bb", "While\n"); // would be an error
        using var cts = new CancellationTokenSource();
        Assert.Empty(CompileCheck.Check(main, p => { cts.Cancel(); return CompileCheck.ReadDisk(p); }, cts.Token));
    }
}
