namespace Bolt.Ide.Tests.Ui;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Bolt.Ide.Core;

/// <summary>Opening and saving where text could be lost or a file opened the wrong way: another tab's file, the built-in
/// examples, files that are gone or cannot be read.</summary>
public class OpenSaveTests
{
    static MainWindow ShowWithExamples(TestIde ide, out string examples)
    {
        examples = Path.Combine(ide.Folder, "examples");
        Directory.CreateDirectory(examples);
        return ide.Show(ide.NewServices(Settings.Load(ide.SettingsPath), examplesFolder: examples));
    }

    [AvaloniaFact]
    public async Task SaveAs_OntoAFileOpenInAnotherTab_WritesNothing()
    {
        using var ide = new TestIde();
        var a = ide.WriteFile("a.bb", "Print 1\r\n");
        var b = ide.WriteFile("b.bb", "Print 2\r\n");
        var window = ide.Show();
        var tabA = (await window.Documents.Open(a))!;
        var tabB = (await window.Documents.Open(b))!;
        tabB.Editor.Document.Insert(0, "; unsaved\r\n");
        var bytes = File.ReadAllBytes(b);

        ide.Dialogs.SaveAnswers.Enqueue(b);
        Assert.False(await window.Documents.SaveAs(tabA));

        Assert.Equal(["b.bb is open in another tab. Close it or choose another name."], ide.Dialogs.Messages);
        Assert.Equal(bytes, File.ReadAllBytes(b));
        Assert.Equal("; unsaved\r\nPrint 2\r\n", tabB.Text);
        Assert.True(tabB.IsModified);
        Assert.Equal([tabA, tabB], window.Documents.Tabs);
        Assert.Equal(a, tabA.Path);
    }

    [AvaloniaFact]
    public async Task SaveCopyOfExample_WhereAFolderOfThatNameIs_TakesAnotherName_AndLeavesItAlone()
    {
        using var ide = new TestIde();
        var window = ShowWithExamples(ide, out _);
        var example = ide.WriteFile("examples/demo/main.bb", "Print \"demo\"\r\n");
        var mine = ide.WriteFile("mine/demo/main.bb", "Print \"mine\"\r\n");
        var tab = (await window.Documents.Open(example, builtInExample: true))!;

        ide.Dialogs.FolderAnswers.Enqueue(Path.Combine(ide.Folder, "mine"));
        var copy = await window.Documents.SaveCopyOfExample(tab);

        Assert.Equal(Path.Combine(ide.Folder, "mine", "demo-2", "main.bb"), copy!.Path);
        Assert.Equal("Print \"mine\"\r\n", File.ReadAllText(mine));
        Assert.Equal(Path.Combine(ide.Folder, "mine", "demo-2"), window.ProjectPane.Folder);
    }

    [AvaloniaFact]
    public async Task SaveCopyOfExample_FromAnIncludedFile_CopiesTheProgramsFolder_AndOpensThatFile()
    {
        using var ide = new TestIde();
        var window = ShowWithExamples(ide, out _);
        ide.WriteFile("examples/games/demo/main.bb", "Include \"src/level.bb\"\r\n");
        var part = ide.WriteFile("examples/games/demo/src/level.bb", "Print 1\r\n");
        Directory.CreateDirectory(Path.Combine(ide.Folder, "mine"));
        var tab = (await window.Documents.Open(part, builtInExample: true))!;

        ide.Dialogs.FolderAnswers.Enqueue(Path.Combine(ide.Folder, "mine"));
        Assert.True(await window.Documents.Save(tab));

        Assert.Equal(Path.Combine(ide.Folder, "mine", "demo", "src", "level.bb"), window.Documents.Active!.Path);
        Assert.True(File.Exists(Path.Combine(ide.Folder, "mine", "demo", "main.bb")));
        Assert.Equal(Path.Combine(ide.Folder, "mine", "demo"), window.ProjectPane.Folder);
    }

    [AvaloniaFact]
    public async Task SaveCopyOfExample_CancelledOrFailing_LeavesTheExampleOpen_AndNothingBehind()
    {
        using var ide = new TestIde();
        var window = ShowWithExamples(ide, out _);
        var example = ide.WriteFile("examples/demo/main.bb", "Print 1\r\n");
        var tab = (await window.Documents.Open(example, builtInExample: true))!;

        ide.Dialogs.FolderAnswers.Enqueue(null);
        Assert.Null(await window.Documents.SaveCopyOfExample(tab));
        Assert.Empty(ide.Dialogs.Messages);

        ide.Dialogs.FolderAnswers.Enqueue(ide.WriteFile("a-file", ""));    // no folder can be made in a file
        Assert.Null(await window.Documents.SaveCopyOfExample(tab));
        Assert.Single(ide.Dialogs.Messages);
        Assert.Same(tab, window.Documents.Active);
    }

    [AvaloniaFact]
    public async Task OpeningAMissingOrUnreadableFile_SaysWhy_AndOpensNoTab()
    {
        using var ide = new TestIde();
        var window = ide.Show();
        var before = window.Documents.Tabs.ToList();

        Assert.Null(await window.Documents.Open(Path.Combine(ide.Folder, "gone.bb")));
        Assert.Single(ide.Dialogs.Messages);
        Assert.Equal(before, window.Documents.Tabs);

        Directory.CreateDirectory(Path.Combine(ide.Folder, "folder.bb"));   // a folder cannot be read as a file
        Assert.Null(await window.Documents.Open(Path.Combine(ide.Folder, "folder.bb")));
        Assert.Equal(2, ide.Dialogs.Messages.Count);
        Assert.Equal(before, window.Documents.Tabs);
    }

    [AvaloniaFact]
    public async Task CloseAll_AsksForEachModifiedTab_AndACancelClosesNone()
    {
        using var ide = new TestIde();
        var a = ide.WriteFile("a.bb", "Print 1\r\n");
        var b = ide.WriteFile("b.bb", "Print 2\r\n");
        var c = ide.WriteFile("c.bb", "Print 3\r\n");
        var window = ide.Show();
        var tabA = (await window.Documents.Open(a))!;
        var tabB = (await window.Documents.Open(b))!;
        var tabC = (await window.Documents.Open(c))!;
        tabA.Editor.Document.Insert(0, ";");
        tabC.Editor.Document.Insert(0, ";");

        ide.Dialogs.SaveChangesAnswers.Enqueue(SaveChoice.Discard);
        ide.Dialogs.SaveChangesAnswers.Enqueue(SaveChoice.Cancel);
        Assert.False(await window.Documents.CloseAll());

        Assert.Equal(["a.bb", "c.bb"], ide.Dialogs.SaveChangesAsked);
        Assert.Equal([tabA, tabB, tabC], window.Documents.Tabs);
        Assert.True(tabA.IsModified);
        Assert.True(tabC.IsModified);

        ide.Dialogs.SaveChangesAnswers.Enqueue(SaveChoice.Discard);
        ide.Dialogs.SaveChangesAnswers.Enqueue(SaveChoice.Save);
        Assert.True(await window.Documents.CloseAll());
        Assert.Empty(window.Documents.Tabs);
        Assert.Equal("Print 1\r\n", ide.ReadFile("a.bb"));
        Assert.Equal(";Print 3\r\n", ide.ReadFile("c.bb"));
    }

    [AvaloniaFact]
    public async Task SaveOnAReadOnlyBomTab_ReturnsFalse_AndWritesNothing()
    {
        using var ide = new TestIde();
        var path = Path.Combine(ide.Folder, "utf8.bb");
        byte[] bytes = [.. System.Text.Encoding.UTF8.GetPreamble(), .. "Print \"Ж\""u8.ToArray()];
        File.WriteAllBytes(path, bytes);
        var window = ide.Show();
        var tab = (await window.Documents.Open(path))!;
        Assert.True(tab.IsReadOnly);

        Assert.False(await window.Documents.Save(tab));
        Assert.False(await window.Documents.SaveAs(tab));

        Assert.Equal(bytes, File.ReadAllBytes(path));
        Assert.Equal(FileText.NotLatin1Notice, window.StatusMessage.Text);
        Assert.Empty(ide.Dialogs.SaveSuggestions);
    }

    [AvaloniaFact]
    public async Task SaveAs_IntoTheExamplesFolder_IsRefused()
    {
        using var ide = new TestIde();
        var window = ShowWithExamples(ide, out var examples);
        var tab = window.Documents.Active!;
        tab.Editor.Document.Text = "Print 1\r\n";
        var target = Path.Combine(examples, "sub", "mine.bb");

        ide.Dialogs.SaveAnswers.Enqueue(target);
        Assert.False(await window.Documents.SaveAs(tab));

        Assert.Equal(["Choose a folder outside the built-in examples."], ide.Dialogs.Messages);
        Assert.False(File.Exists(target));
        Assert.Null(tab.Path);
    }

    [AvaloniaFact]
    public async Task SaveCopyOfExample_IntoTheExamplesFolder_IsRefused()
    {
        using var ide = new TestIde();
        var window = ShowWithExamples(ide, out var examples);
        var example = ide.WriteFile("examples/demo/main.bb", "Print 1\r\n");
        var tab = (await window.Documents.Open(example, builtInExample: true))!;

        ide.Dialogs.FolderAnswers.Enqueue(examples);
        tab.SaveCopyButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        TestIde.Pump();

        Assert.Equal(["Choose a folder outside the built-in examples."], ide.Dialogs.Messages);
        Assert.Equal([Path.Combine(examples, "demo")], Directory.GetFileSystemEntries(examples));
        Assert.Same(tab, window.Documents.Active);
        Assert.True(tab.IsBuiltInExample);
    }

    [AvaloniaFact]
    public async Task EveryWayOfOpening_OpensAnExampleAsABuiltInExample()
    {
        using var ide = new TestIde();
        var window = ShowWithExamples(ide, out _);
        var example = Path.GetFullPath(ide.WriteFile(Path.Combine("examples", "demo.bb"), "Print 1\r\n"));

        // File > Open (Cmd+O on macOS, Ctrl+O elsewhere)
        ide.Dialogs.OpenAnswers.Enqueue(example);
        TestIde.Press(window, Avalonia.Input.Key.O, TestIde.Cmd);
        TestIde.Pump();
        var tab = window.Documents.Active!;
        Assert.Equal(example, tab.Path);
        Assert.True(tab.IsBuiltInExample);
        Assert.True(tab.IsReadOnly);
        Assert.DoesNotContain(example, ide.Services.Settings.RecentFiles);
        Assert.True(await window.Documents.Close(tab));

        // A recent file
        ide.Services.Settings.AddRecent(example);
        await window.OpenRecent(example);
        Assert.True(window.Documents.Active!.IsBuiltInExample);
        Assert.True(await window.Documents.Close(window.Documents.Active!));

        // The command line
        await window.OpenCommandLine([example]);
        Assert.True(window.Documents.Active!.IsBuiltInExample);
    }

    [AvaloniaFact]
    public async Task CommandLineFileThatDoesNotExist_IsNamedInTheStatusLine()
    {
        using var ide = new TestIde();
        var there = ide.WriteFile("there.bb", "Print 1\r\n");
        var missing = Path.Combine(ide.Folder, "missing.bb");
        var window = ide.Show();

        await window.OpenCommandLine([missing, there]);

        Assert.Equal($"File not found: {missing}", window.StatusMessage.Text);
        Assert.Equal(there, Assert.Single(window.Documents.Tabs).Path);
        Assert.Empty(ide.Dialogs.Messages);
    }

    [AvaloniaFact]
    public async Task FileOpenedFromTheSystem_OpensInAMinimisedWindow_WhichComesBack()
    {
        using var ide = new TestIde();
        var file = ide.WriteFile("double-clicked.bb", "Print 1\r\n");
        var window = ide.Show();
        window.WindowState = Avalonia.Controls.WindowState.Minimized;

        await window.OpenFromSystem([file]);

        Assert.Equal(file, window.Documents.Active!.Path);
        Assert.Equal(Avalonia.Controls.WindowState.Normal, window.WindowState);
    }

    [AvaloniaFact]
    public async Task RecentFileThatNoLongerExists_IsTakenOffTheList()
    {
        using var ide = new TestIde();
        var kept = ide.WriteFile("kept.bb", "Print 1\r\n");
        var gone = ide.WriteFile("gone.bb", "Print 2\r\n");
        var window = ide.Show();
        await window.Documents.Open(kept);
        await window.Documents.Open(gone);
        Assert.True(await window.Documents.CloseAll());
        File.Delete(gone);
        Assert.Equal([gone, kept], ide.Services.Settings.RecentFiles);

        await window.OpenRecent(gone);

        Assert.Single(ide.Dialogs.Messages);   // the failed open says why
        Assert.Equal([kept], ide.Services.Settings.RecentFiles);
        var item = Assert.Single(window.RecentMenu.Items.OfType<MenuItem>());
        Assert.Equal(kept, Assert.IsType<TextBlock>(item.Header).Text);
    }
}
