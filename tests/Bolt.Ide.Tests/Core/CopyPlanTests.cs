using Bolt.Ide.Core;

namespace Bolt.Ide.Tests.Core;

public class CopyPlanTests
{
    [Fact]
    public void FilesAndFolders_AreCopied_WithoutHiddenFiles()
    {
        using var t = new TempFolder();
        var ship = t.File("in/ship.png", "ship");
        t.File("in/sounds/hit.wav", "hit");
        t.File("in/sounds/deep/boom.wav", "boom");
        t.File("in/sounds/.DS_Store");
        t.Folder("in/sounds/empty");
        var game = t.Folder("game");

        var plan = CopyPlan.For([ship, t.P("in/sounds") + Path.DirectorySeparatorChar], game);
        Assert.False(File.Exists(t.P("game/ship.png")));    // planning writes nothing
        Assert.Empty(plan.Problems);
        Assert.DoesNotContain(plan.Files, f => f.Clash);

        var (copied, failures) = plan.Copy(plan.Files);

        Assert.Equal(3, copied);
        Assert.Empty(failures);
        Assert.Equal("ship", File.ReadAllText(t.P("game/ship.png")));
        Assert.Equal("boom", File.ReadAllText(t.P("game/sounds/deep/boom.wav")));
        Assert.True(Directory.Exists(t.P("game/sounds/empty")));
        Assert.False(File.Exists(t.P("game/sounds/.DS_Store")));
        Assert.True(File.Exists(ship));
    }

    [Fact]
    public void Clashes_AreMarked_AndOnlyTheFilesGivenAreReplaced()
    {
        using var t = new TempFolder();
        var a = t.File("in/a.png", "new a");
        var b = t.File("in/b.png", "new b");
        t.File("game/a.png", "old a");
        t.File("game/b.png", "old b");

        var plan = CopyPlan.For([a, b], t.P("game"));
        Assert.All(plan.Files, f => Assert.True(f.Clash));
        plan.Copy([plan.Files[0]]);

        Assert.Equal("new a", File.ReadAllText(t.P("game/a.png")));
        Assert.Equal("old b", File.ReadAllText(t.P("game/b.png")));
    }

    [Fact]
    public void TwoFilesOfOneDrop_WithTheSameName_Clash()
    {
        using var t = new TempFolder();
        var plan = CopyPlan.For([t.File("one/a.png"), t.File("two/A.png")], t.Folder("game"));
        Assert.Equal([false, true], plan.Files.Select(f => f.Clash));
    }

    [Fact]
    public void AFileDroppedWhereItIs_DoesNothing()
    {
        using var t = new TempFolder();
        var plan = CopyPlan.For([t.File("a.png"), t.Folder("media")], t.Root);
        Assert.Empty(plan.Files);
        Assert.Empty(plan.Folders);
        Assert.Empty(plan.Problems);
    }

    [Fact]
    public void WhatCannotBeCopied_IsNamed()
    {
        using var t = new TempFolder();
        t.File("media/a.png");
        t.Folder("media/deep");
        t.File("in/thing");
        t.Folder("game/thing");
        t.Folder("in2/note");
        t.File("game/note");

        Assert.Equal(["media cannot be copied into itself."], CopyPlan.For([t.P("media")], t.P("media/deep")).Problems);
        Assert.Equal(["gone.png was not found."], CopyPlan.For([t.P("gone.png")], t.Root).Problems);
        var mixed = CopyPlan.For([t.P("in/thing"), t.P("in2/note")], t.P("game"));
        Assert.Equal(2, mixed.Problems.Count);
        Assert.Empty(mixed.Files);
    }

    [Fact]
    public void AFileThatFails_DoesNotStopTheOthers()
    {
        using var t = new TempFolder();
        var gone = t.File("in/a.png");
        var b = t.File("in/b.png");
        var plan = CopyPlan.For([gone, b], t.Folder("game"));
        File.Delete(gone);

        var (copied, failures) = plan.Copy(plan.Files);

        Assert.Equal(1, copied);
        Assert.Single(failures);
        Assert.True(File.Exists(t.P("game/b.png")));
    }
}
