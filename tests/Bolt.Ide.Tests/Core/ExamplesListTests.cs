using Bolt.Ide.Core;

namespace Bolt.Ide.Tests.Core;

public class ExamplesListTests : IDisposable
{
    readonly string root = Path.Combine(Path.GetTempPath(), "bolt-ide-examples-" + Guid.NewGuid().ToString("N"));

    public ExamplesListTests() => Directory.CreateDirectory(root);

    public void Dispose() => Directory.Delete(root, true);

    string Write(string text)
    {
        var path = Path.Combine(root, "examples.md");
        File.WriteAllText(path, text);
        return path;
    }

    [Fact]
    public void ParsesGroupsAndEntries()
    {
        var md = Write("""
            # Examples

            ## Tutorials
            - [First window](tutorials/first.bb): Opens a window. (help: tutorials/01-first-window)

            ## Examples
            - [Bounce](bounce.bb): Shapes, colours: and timing.
            * [Island](island/island.bb): A tour

            ## Demos
            - [Plain](plain.bb)
            """);
        var list = ExamplesList.Load(md, root);
        Assert.Equal(4, list.Count);
        Assert.Equal(new ExampleEntry("Tutorials", "First window", Path.Combine(root, "tutorials", "first.bb"),
            "Opens a window.", "tutorials/01-first-window"), list[0]);
        Assert.Equal(new ExampleEntry("Examples", "Bounce", Path.Combine(root, "bounce.bb"), "Shapes, colours: and timing.", null), list[1]);
        Assert.Equal(Path.Combine(root, "island", "island.bb"), list[2].Path);
        Assert.Equal(new ExampleEntry("Demos", "Plain", Path.Combine(root, "plain.bb"), "", null), list[3]);
    }

    [Fact]
    public void MalformedLinesAreSkipped()
    {
        var md = Write("""
            - [Before any group](a.bb): skipped
            ## Examples
            - no link here
            - [Broken(b.bb): skipped
            - [](c.bb): empty title
            - [Good](good.bb): fine
            text
            """);
        var list = ExamplesList.Load(md, root);
        var entry = Assert.Single(list);
        Assert.Equal("Good", entry.Title);
    }

    [Fact]
    public void MissingFile_Empty()
    {
        Assert.Empty(ExamplesList.Load(Path.Combine(root, "nope.md"), root));
        Assert.Empty(ExamplesList.Load(null, null));
    }

    [Fact]
    public void RepositoryList_EveryPathExists()
    {
        var repo = ScannerTests.RepoRoot();
        var folder = Path.Combine(repo, "samples", "blitz");
        var list = ExamplesList.Load(Path.Combine(repo, "docs", "help", "examples.md"), folder);
        // The counts follow the file: the groups the file has are the known ones, each with entries; Tutorials, Examples
        // and Demos are always there (Games appears when its first game is listed).
        var groups = list.Select(e => e.Group).Distinct().ToList();
        Assert.All(groups, g => Assert.Contains(g, new[] { "Tutorials", "Examples", "Games", "Demos" }));
        Assert.Contains("Tutorials", groups);
        Assert.Contains("Examples", groups);
        Assert.Contains("Demos", groups);
        Assert.All(groups, g => Assert.Contains(list, e => e.Group == g));
        foreach (var entry in list)
        {
            Assert.True(File.Exists(entry.Path), entry.Path);
            Assert.False(string.IsNullOrWhiteSpace(entry.Description), entry.Title);
        }
    }

    [Fact]
    public void GamesIsAGroupLikeTheOthers()
    {
        var md = Write("""
            ## Demos
            - [Island](island/island.bb): A tour. (help: examples/island)

            ## Games
            - [Gems](games/gems.bb): Collect them. (help: examples/gems)
            """);
        var list = ExamplesList.Load(md, root);
        Assert.Equal(["Demos", "Games"], list.Select(e => e.Group));
        Assert.Equal("examples/gems", list[1].HelpPageId);
    }
}
