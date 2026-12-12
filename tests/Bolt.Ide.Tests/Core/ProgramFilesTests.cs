using System.Text;
using Bolt.Ide.Core;

namespace Bolt.Ide.Tests.Core;

public class ProgramFilesTests
{
    static readonly string Root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "bolt-ide-programfiles"));
    static string P(string name) => Path.Combine(Root, name);

    [Fact]
    public void OpenTabThatIncludesIt_Wins()
    {
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [P("a.bb")] = "Include \"w.bb\"",
            [P("b.bb")] = "Print 1",
            [P("w.bb")] = "",
        };
        var main = ProgramFiles.MainFileFor(P("w.bb"), [P("w.bb"), P("b.bb"), P("a.bb")], f => files.GetValueOrDefault(f), _ => []);
        Assert.Equal(P("a.bb"), main);
    }

    [Fact]
    public void FileInTheFolderAboveThatIncludesIt()
    {
        var island = Path.Combine(ScannerTests.RepoRoot(), "samples", "blitz", "island");
        var world = Path.Combine(island, "src", "world.bb");
        var main = ProgramFiles.MainFileFor(world, [world],
            f => File.Exists(f) ? Encoding.Latin1.GetString(File.ReadAllBytes(f)) : null,
            dir => Directory.GetFiles(dir, "*.bb"));
        Assert.Equal(Path.Combine(island, "main.bb"), main);
    }

    [Fact]
    public void ASiblingWins_OverTheFolderAbove()
    {
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [P("main.bb")] = "Include \"src/w.bb\"",
            [P("src/z.bb")] = "Include \"w.bb\"",
            [P("src/w.bb")] = "",
        };
        IEnumerable<string> In(string folder) => files.Keys.Where(f => Path.GetDirectoryName(f) == folder);
        Assert.Equal(P("src/z.bb"), ProgramFiles.MainFileFor(P("src/w.bb"), [], f => files.GetValueOrDefault(f), In));
        files.Remove(P("src/z.bb"));
        Assert.Equal(P("main.bb"), ProgramFiles.MainFileFor(P("src/w.bb"), [], f => files.GetValueOrDefault(f), In));
    }

    [Fact]
    public void SiblingWithAnEarlierNameWins_AndTheFileItselfIsNeverItsOwnMain()
    {
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [P("z.bb")] = "Include \"w.bb\"",
            [P("b.bb")] = "Include \"w.bb\"",
            [P("w.bb")] = "Include \"w.bb\"",
        };
        Assert.Equal(P("b.bb"), ProgramFiles.MainFileFor(P("w.bb"), [P("w.bb")], f => files.GetValueOrDefault(f), _ => files.Keys));
    }

    [Fact]
    public void OtherwiseItself()
    {
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [P("a.bb")] = "Print 1",
            [P("w.bb")] = "Print 2",
        };
        Assert.Equal(P("w.bb"), ProgramFiles.MainFileFor(P("w.bb"), [P("w.bb"), P("a.bb")], f => files.GetValueOrDefault(f), _ => files.Keys));
    }

    [Fact]
    public void IncludeCandidates_MainFolderFirst_ThenTheIncludingFile()
    {
        var found = ProgramFiles.IncludeCandidates(P("m"), P("m/lib/u.bb"), "x\\y.bb").ToList();
        Assert.Equal([Path.GetFullPath(P("m/x/y.bb")), Path.GetFullPath(P("m/lib/x/y.bb"))], found);
        Assert.Single(ProgramFiles.IncludeCandidates(P("m"), P("m/u.bb"), "y.bb"));
    }

    [Fact]
    public void BadIncludePathInASibling_DoesNotBreakResolution()
    {
        foreach (var path in new[] { "a\0b.bb", new string('x', 40000) + ".bb" })
        {
            var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [P("a.bb")] = $"Include \"{path}\"",
                [P("b.bb")] = "Include \"w.bb\"",
                [P("w.bb")] = "",
            };
            Assert.Equal(P("b.bb"), ProgramFiles.MainFileFor(P("w.bb"), [P("w.bb")], f => files.GetValueOrDefault(f), _ => files.Keys));
        }
    }
}
