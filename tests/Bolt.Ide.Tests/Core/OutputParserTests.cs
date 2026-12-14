using Bolt.Ide.Core;

namespace Bolt.Ide.Tests.Core;

public class OutputParserTests
{
    [Theory]
    [InlineData(@"C:\a\game.bb(12,5): Expected 'Wend'", @"C:\a\game.bb", 12, 5)]
    [InlineData(@"C:\a\game.bb(7): Array index out of bounds", @"C:\a\game.bb", 7, 0)]
    [InlineData(@"  at update (lib\util.bb(3))", @"C:\work\lib\util.bb", 3, 0)]
    [InlineData(@"C:\My Games (old)\über\a.bb(4,1): x", @"C:\My Games (old)\über\a.bb", 4, 1)]
    [InlineData("Score (12): 5", null, 0, 0)]
    public void Finds(string line, string? file, int ln, int col)
    {
        if (!OperatingSystem.IsWindows())
            return;     // the same shapes with / paths are in Finds_PosixPaths
        var link = OutputParser.Find(line, @"C:\work");
        if (file is null)
            Assert.Null(link);
        else
            Assert.Equal(new SourceLink(file, ln, col), link);
    }

    [Theory]
    [InlineData("/a/game.bb(12,5): Expected 'Wend'", "/a/game.bb", 12, 5)]
    [InlineData("/a/game.bb(7): Array index out of bounds", "/a/game.bb", 7, 0)]
    [InlineData("  at update (lib/util.bb(3))", "/work/lib/util.bb", 3, 0)]
    [InlineData("/My Games (old)/über/a.bb(4,1): x", "/My Games (old)/über/a.bb", 4, 1)]
    [InlineData("Score (12): 5", null, 0, 0)]
    public void Finds_PosixPaths(string line, string? file, int ln, int col)
    {
        if (OperatingSystem.IsWindows())
            return;
        var link = OutputParser.Find(line, "/work");
        if (file is null)
            Assert.Null(link);
        else
            Assert.Equal(new SourceLink(file, ln, col), link);
    }

    [Fact]
    public void Find_IgnoresUpperCaseExtensionAndNonLines()
    {
        Assert.Null(OutputParser.Find("", "."));
        Assert.Null(OutputParser.Find("game.bb(x): no", "."));
        Assert.Null(OutputParser.Find("game.txt(3): no", "."));
        Assert.NotNull(OutputParser.Find("GAME.BB(3): yes", "."));
    }

    [Fact]
    public void OutputBuffer_KeepsLast5000Lines()
    {
        var buffer = new OutputBuffer();
        for (var i = 0; i < 100_000; i++)
            buffer.Add("line " + i, i % 2 == 1);
        Assert.Equal(5000, buffer.Lines.Count);
        Assert.Equal(("line 95000", false), buffer.Lines[0]);
        Assert.Equal(("line 99999", true), buffer.Lines[^1]);
        Assert.Equal(95_000, buffer.Dropped);
        Assert.Equal(5000, buffer.Lines.Count(_ => true));
    }

    [Fact]
    public void OutputBuffer_BelowLimit_KeepsAll()
    {
        var buffer = new OutputBuffer();
        buffer.Add("a", false);
        buffer.Add("b", true);
        Assert.Equal([("a", false), ("b", true)], buffer.Lines.ToArray());
        Assert.Equal(0, buffer.Dropped);
    }

    [Fact]
    public void Arguments()
    {
        Assert.Equal(["run", "f.bb"], RunArguments.For("f.bb", new RunSettings(false, false)));
        Assert.Equal(["run", "f.bb", "--release", "--mute"], RunArguments.For("f.bb", new RunSettings(true, true)));
        Assert.Equal(["run", "f.bb", "--mute"], RunArguments.For("f.bb", new RunSettings(false, true)));
        Assert.Equal(["run", "f.bb", "--release"], RunArguments.For("f.bb", new RunSettings(true, false)));
    }

    [Fact]
    public void ExportArguments()
    {
        Assert.Equal(["export", "main.bb"], RunArguments.ForExport("main.bb", dotnetInside: false, getTools: false));
        Assert.Equal(["export", "main.bb", "--dotnet-inside"], RunArguments.ForExport("main.bb", dotnetInside: true, getTools: false));
        Assert.Equal(["export", "--get-tools"], RunArguments.ForExport("main.bb", dotnetInside: false, getTools: true));
        Assert.Equal(["export", "--get-tools", "--dotnet-inside"], RunArguments.ForExport("main.bb", dotnetInside: true, getTools: true));
    }
}
