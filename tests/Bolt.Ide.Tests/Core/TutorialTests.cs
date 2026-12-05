using System.Text.RegularExpressions;
using Bolt.Ide.Core;

namespace Bolt.Ide.Tests.Core;

/// <summary>The six tutorials: programs in samples/blitz/tutorials, pages in docs/help/tutorials.</summary>
public sealed partial class TutorialTests
{
    static readonly string repo = ScannerTests.RepoRoot();
    static readonly string samples = Path.Combine(repo, "samples", "blitz");
    static readonly string helpFolder = Path.Combine(repo, "docs", "help");
    static readonly HelpLibrary library = new(helpFolder, samples, CommandCatalog.Default);

    [GeneratedRegex(@"""([^""]*\.(?:png|bmp|jpg|wav|ogg|b3d|x))""", RegexOptions.IgnoreCase)]
    private static partial Regex MediaName();

    static IReadOnlyList<ExampleEntry> Tutorials() =>
        ExamplesList.Load(Path.Combine(helpFolder, "examples.md"), samples).Where(e => e.Group == "Tutorials").ToList();

    static string Normalised(string text) => text.ReplaceLineEndings("\n").TrimEnd('\n', ' ', '\t');

    [Fact]
    public void SixTutorialsListed()
    {
        var tutorials = Tutorials();
        Assert.Equal(6, tutorials.Count);
        foreach (var entry in tutorials)
        {
            Assert.True(File.Exists(entry.Path), entry.Path);
            Assert.NotNull(entry.HelpPageId);
            Assert.Contains(entry.HelpPageId, library.AllPageIds);
            Assert.NotEqual("Not found", library.Get(entry.HelpPageId!).Title);
        }
    }

    [Fact]
    public void TutorialsComeFirstInTheList()
    {
        var all = ExamplesList.Load(Path.Combine(helpFolder, "examples.md"), samples);
        Assert.All(all.Take(6), e => Assert.Equal("Tutorials", e.Group));
    }

    [Fact]
    public void TutorialProgramsCompileClean()
    {
        foreach (var entry in Tutorials())
        {
            var found = CompileCheck.Check(entry.Path, CompileCheck.ReadDisk, CancellationToken.None);
            Assert.True(found.Count == 0, entry.Path + ": " + string.Join("; ", found.Select(d => $"line {d.Line}: {d.Text}")));
        }
    }

    [Fact]
    public void PageEndsWithTheProgramItself()
    {
        foreach (var entry in Tutorials())
        {
            var last = library.Get(entry.HelpPageId!).Blocks.OfType<CodeBlock>()
                .Last(b => b.Info.Split(' ', StringSplitOptions.RemoveEmptyEntries) is ["bb", "run", ..]);
            var program = File.ReadAllText(entry.Path, System.Text.Encoding.Latin1);
            Assert.Equal(Normalised(program), Normalised(last.Text));
        }
    }

    [Fact]
    public void TutorialsUseOnlyExistingMedia()
    {
        var folder = Path.Combine(samples, "tutorials");
        var found = 0;
        foreach (var entry in Tutorials())
            foreach (Match m in MediaName().Matches(File.ReadAllText(entry.Path, System.Text.Encoding.Latin1)))
            {
                found++;
                Assert.True(File.Exists(Path.GetFullPath(Path.Combine(folder, m.Groups[1].Value))), $"{entry.Path}: {m.Groups[1].Value}");
            }
        Assert.True(found >= 3, "the media tutorials name no files");
    }

    [Fact]
    public void NoSoundCommands()
    {
        foreach (var entry in Tutorials())
            Assert.DoesNotMatch(@"\b(PlaySound|PlayMusic|LoadSound|PlayCDTrack|EmitSound|LoadAnimSound)\b", File.ReadAllText(entry.Path, System.Text.Encoding.Latin1));
    }

    [Fact]
    public void EachProgramIsTwentyToSeventyLinesAndEndsOnEsc()
    {
        foreach (var entry in Tutorials())
        {
            var lines = File.ReadAllLines(entry.Path).Length;
            Assert.InRange(lines, 20, 70);
            var text = File.ReadAllText(entry.Path, System.Text.Encoding.Latin1);
            Assert.Matches(@"Graphics(3D)? 800,600,0,2", text);
            if (!text.Contains("WaitKey"))
                Assert.Contains("KeyHit(1)", text);
        }
    }
}
