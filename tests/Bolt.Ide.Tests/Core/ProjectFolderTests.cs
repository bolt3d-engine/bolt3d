using Bolt.Ide.Core;

namespace Bolt.Ide.Tests.Core;

/// <summary>A temp folder deleted at the end of a test.</summary>
public sealed class TempFolder : IDisposable
{
    public string Root { get; } = Directory.CreateTempSubdirectory("bolt-ide-project-").FullName;

    public string P(string name) => Path.Combine([Root, .. name.Split('/')]);

    public string File(string name, string text = "x")
    {
        Directory.CreateDirectory(Path.GetDirectoryName(P(name))!);
        System.IO.File.WriteAllText(P(name), text);
        return P(name);
    }

    public string Folder(string name) => Directory.CreateDirectory(P(name)).FullName;

    public void Dispose() => Directory.Delete(Root, recursive: true);
}

public class ProjectFolderTests
{
    [Fact]
    public void List_FoldersFirst_ByNameIgnoringCase_WithoutHiddenFiles()
    {
        using var t = new TempFolder();
        t.File("zebra.bb");
        t.File("Apple.png");
        t.File("banana.wav");
        t.File(".DS_Store");
        t.Folder("src");
        t.Folder("Media");
        t.Folder(".git");

        var entries = ProjectFolder.List(t.Root);

        Assert.Equal(["Media", "src", "Apple.png", "banana.wav", "zebra.bb"], entries.Select(e => e.Name));
        Assert.Equal([true, true, false, false, false], entries.Select(e => e.IsFolder));
        Assert.Equal(["zebra.bb"], entries.Where(e => e.IsScript).Select(e => e.Name));
    }

    [Fact]
    public void List_OfAFolderThatIsGone_IsEmpty()
    {
        using var t = new TempFolder();
        Assert.Empty(ProjectFolder.List(t.P("gone")));
    }

    [Theory]
    [InlineData("ship.PNG", "Image, 3 bytes")]
    [InlineData("main.bb", "Blitz BASIC program, 3 bytes")]
    [InlineData("hit.wav", "Sound, 3 bytes")]
    [InlineData("car.b3d", "3D model, 3 bytes")]
    [InlineData("data.zip", "ZIP file, 3 bytes")]
    [InlineData("LICENSE", "File, 3 bytes")]
    public void Describe_SaysWhatAFileIs(string name, string expected)
    {
        using var t = new TempFolder();
        Assert.Equal(expected, ProjectFolder.Describe(new ProjectEntry(t.File(name, "abc"), false)));
    }

    [Theory]
    [InlineData(1, "1 byte")]
    [InlineData(1023, "1023 bytes")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(5 * 1024 * 1024, "5 MB")]
    public void SizeText(long bytes, string expected) => Assert.Equal(expected, ProjectFolder.SizeText(bytes));

    [Theory]
    [InlineData("enemy", "enemy.bb")]
    [InlineData(" enemy.bb ", "enemy.bb")]
    [InlineData("enemy.BB", "enemy.BB")]
    [InlineData("v1.2", "v1.2.bb")]
    [InlineData("  ", "")]
    public void ScriptName_AddsTheExtension(string typed, string expected) => Assert.Equal(expected, ProjectFolder.ScriptName(typed));

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("..")]
    [InlineData(".hidden")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("a:b")]
    [InlineData("say \"hi\"")]
    [InlineData("what?")]
    [InlineData("tab\t")]
    [InlineData("end.")]
    [InlineData("end ")]
    [InlineData("con")]
    [InlineData("Com1.bb")]
    public void NameProblem_RefusesNamesSomeSystemCannotHold(string name)
    {
        using var t = new TempFolder();
        Assert.NotNull(ProjectFolder.NameProblem(t.Root, name));
    }

    [Fact]
    public void NameProblem_RefusesANameInUse_InAnyCase_ButLetsARenameChangeTheCase()
    {
        using var t = new TempFolder();
        t.File("Ship.png");
        t.File("other.png");

        Assert.Equal("Ship.png is already there.", ProjectFolder.NameProblem(t.Root, "ship.png"));
        Assert.Null(ProjectFolder.NameProblem(t.Root, "ship.png", current: "Ship.png"));
        Assert.Null(ProjectFolder.NameProblem(t.Root, "Ship.png", current: "Ship.png"));
        Assert.NotNull(ProjectFolder.NameProblem(t.Root, "other.png", current: "Ship.png"));
        Assert.Null(ProjectFolder.NameProblem(t.Root, "new ship (2).png"));
    }

    [Fact]
    public void StarterScript_Compiles()
    {
        var main = Path.GetFullPath("starter.bb");
        Assert.Empty(CompileCheck.Check(main, f => f == main ? ProjectFolder.StarterScript : null, default));
        Assert.DoesNotContain('\n', ProjectFolder.StarterScript.Replace("\r\n", ""));
    }

    [Theory]
    [InlineData("media/ship.png", "", "\"media/ship.png\"")]
    [InlineData("media/ship.png", "img = LoadImage(", "\"media/ship.png\"")]
    [InlineData("media/ship.png", "img = LoadImage(\"", "media/ship.png")]
    [InlineData("media/ship.png", "Print \"a\" + ", "\"media/ship.png\"")]
    [InlineData("media/ship.png", "; say \"", "\"media/ship.png\"")]
    [InlineData("media/ship.png", "Print \"a;", "media/ship.png")]
    public void AssetPath_TextFor(string path, string before, string expected) => Assert.Equal(expected, AssetPath.TextFor(path, before));

    [Fact]
    public void AssetPath_IsRelativeToTheProgram_WithForwardSlashes()
    {
        using var t = new TempFolder();
        Assert.Equal("media/ships/red one.png", AssetPath.Relative(t.Root, t.P("media/ships/red one.png")));
        Assert.Equal("../media/a.png", AssetPath.Relative(t.P("src"), t.P("media/a.png")));
    }

    [Fact]
    public void AssetPath_Problem_WhenAProgramCannotNameTheFile()
    {
        Assert.Null(AssetPath.Problem("media/café.png"));
        Assert.NotNull(AssetPath.Problem("media/корабель.png"));
        Assert.NotNull(AssetPath.Problem("media/a\"b.png"));
    }
}
