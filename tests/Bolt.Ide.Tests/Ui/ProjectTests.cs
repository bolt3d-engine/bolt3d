namespace Bolt.Ide.Tests.Ui;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Bolt.Ide.Core;

/// <summary>The project pane: which folder it shows, the tree, what is made, renamed and deleted in it, and dragging both
/// ways.</summary>
public class ProjectTests
{
    /// <summary>A game's folder: main.bb, which includes src/enemy.bb, and two pictures.</summary>
    static string Game(TestIde ide)
    {
        ide.WriteFile("game/main.bb", "Include \"src/enemy.bb\"\r\n");
        ide.WriteFile("game/src/enemy.bb", "Print 1\r\n");
        ide.WriteFile("game/media/ship.png", "ship");
        ide.WriteFile("game/media/rock.png", "rock");
        ide.WriteFile("game/.hidden", "");
        return Path.Combine(ide.Folder, "game");
    }

    static async Task<MainWindow> ShowGame(TestIde ide)
    {
        var window = ide.Show();
        ide.Dialogs.FolderAnswers.Enqueue(Game(ide));
        await window.OpenFolder();
        TestIde.Pump();
        return window;
    }

    static async Task WaitFor(Func<bool> condition)
    {
        for (var i = 0; i < 1000 && !condition(); i++)
        {
            await Task.Delay(10);
            TestIde.Pump();
        }
        Assert.True(condition());
    }

    static Point Centre(MainWindow window, Visual of) =>
        of.TranslatePoint(new Point(of.Bounds.Width / 2, of.Bounds.Height / 2), window)!.Value;

    static TextBlock Row(ProjectPane pane, string name) =>
        pane.Tree.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == name);

    static ProjectEntry Entry(ProjectPane pane, string path)
    {
        Assert.True(pane.Select(path));
        return pane.Selected!;
    }

    // ---- Which folder --------------------------------------------------------------------------------------------

    [AvaloniaFact]
    public void NoFolder_SaysSo_AndExamplesAreInFront()
    {
        using var ide = new TestIde();
        var window = ide.Show();

        Assert.Null(window.ProjectPane.Folder);
        Assert.True(window.ProjectPane.EmptyPanel.IsVisible);
        Assert.False(window.ProjectPane.Tree.IsVisible);
        Assert.Same(window.ExamplesTab, window.SideTabs.SelectedItem);
        Assert.False(window.NewScriptItem.IsEnabled);
    }

    [AvaloniaFact]
    public async Task OpenFolder_ShowsTheTree_InFront_EvenWhenTheColumnWasHidden()
    {
        using var ide = new TestIde();
        var window = ide.Show();
        window.ShowPane(Pane.Examples, false);
        ide.Dialogs.FolderAnswers.Enqueue(Game(ide));

        TestIde.Press(window, Key.O, TestIde.Cmd | RawInputModifiers.Shift);
        await WaitFor(() => window.ProjectPane.Folder is not null);

        Assert.Equal(["media", "src", "main.bb"], window.ProjectPane.Rows());
        Assert.Equal("game", window.ProjectPane.FolderName.Text);
        Assert.Same(window.ProjectTab, window.SideTabs.SelectedItem);
        Assert.True(window.ExamplesHost.IsVisible);
        Assert.True(window.ShowProjectItem.IsChecked);
        Assert.False(window.ShowExamplesItem.IsChecked);
    }

    [AvaloniaFact]
    public async Task OpeningAProgram_ShowsItsFolder_AndAnotherProgramDoesNotChangeIt()
    {
        using var ide = new TestIde();
        var game = Game(ide);
        var other = ide.WriteFile("other/other.bb", "End");
        var window = ide.Show();

        await window.OpenDocument(Path.Combine(game, "main.bb"));
        Assert.Equal(game, window.ProjectPane.Folder);
        Assert.Same(window.ProjectTab, window.SideTabs.SelectedItem);

        await window.OpenDocument(other);
        Assert.Equal(game, window.ProjectPane.Folder);
    }

    [AvaloniaFact]
    public async Task OpeningAnIncludeOfASubfolder_ShowsTheProgramsFolder()
    {
        using var ide = new TestIde();
        var game = Game(ide);
        var window = ide.Show();
        await window.OpenDocument(Path.Combine(game, "src", "enemy.bb"));
        Assert.Equal(game, window.ProjectPane.Folder);
    }

    /// <summary>Built-in examples: bounce.bb beside a game in a folder of its own, games/roll.</summary>
    static MainWindow ShowWithExamples(TestIde ide, Settings settings)
    {
        ide.WriteFile("examples/bounce.bb", "End");
        ide.WriteFile("examples/games/roll/main.bb", "Include \"src/ball.bb\"");
        ide.WriteFile("examples/games/roll/src/ball.bb", "Print 1");
        var examples = Path.Combine(ide.Folder, "examples");
        ExampleEntry[] entries =
        [
            new("Games", "Roll", Path.Combine(examples, "games", "roll", "main.bb"), "A ball.", null),
            new("Examples", "Bounce", Path.Combine(examples, "bounce.bb"), "A bounce.", null),
        ];
        return ide.Show(ide.NewServices(settings, entries, examplesFolder: examples));
    }

    [AvaloniaFact]
    public async Task OpeningAnExample_ShowsItsFolder_InFront_WithTheProgramSelected()
    {
        using var ide = new TestIde();
        var window = ShowWithExamples(ide, new Settings());
        var pane = window.ProjectPane;

        await window.ExamplesPane.Open(window.ExamplesPane.EntriesOf("Games")[0]);
        TestIde.Pump();
        Assert.Equal(Path.Combine(ide.Folder, "examples", "games", "roll"), pane.Folder);
        Assert.Equal(["src", "main.bb"], pane.Rows());
        Assert.Equal("main.bb", pane.Selected?.Name);
        Assert.Equal("roll/main.bb", window.Documents.Active!.Header);     // every example is called main.bb
        Assert.Equal("main.bb", window.Documents.Active.Title);
        Assert.Same(window.ProjectTab, window.SideTabs.SelectedItem);
        Assert.False(window.NewScriptItem.IsEnabled);
        Assert.Equal(window.FocusManager?.GetFocusedElement(), window.Documents.Active!.Editor.TextArea);

        await window.ExamplesPane.Open(window.ExamplesPane.EntriesOf("Examples")[0]);
        Assert.Equal(Path.Combine(ide.Folder, "examples"), pane.Folder);
        Assert.Equal("bounce.bb", pane.Selected?.Name);

        // Opened again while its tab is open already: the folder still follows.
        await window.ExamplesPane.Open(window.ExamplesPane.EntriesOf("Games")[0]);
        Assert.Equal("roll", pane.FolderName.Text);
    }

    [AvaloniaFact]
    public async Task AnExampleOpenedFromTheTree_LeavesTheTreeAsItIs()
    {
        using var ide = new TestIde();
        var window = ShowWithExamples(ide, new Settings());
        var pane = window.ProjectPane;
        await window.ExamplesPane.Open(window.ExamplesPane.EntriesOf("Examples")[0]);

        await pane.OpenEntry(Entry(pane, Path.Combine(ide.Folder, "examples", "games", "roll", "main.bb")));
        Assert.Equal("main.bb", window.Documents.Active?.Title);
        Assert.Equal(Path.Combine(ide.Folder, "examples"), pane.Folder);
    }

    [AvaloniaFact]
    public async Task AnExamplesFolder_DoesNotReplaceTheUsersOwn()
    {
        using var ide = new TestIde();
        var game = Game(ide);
        var settings = new Settings { ProjectFolder = game };
        var window = ShowWithExamples(ide, settings);
        var pane = window.ProjectPane;
        var roll = window.ExamplesPane.EntriesOf("Games")[0];

        // Remembered for the next start, and back with Close Folder.
        await window.ExamplesPane.Open(roll);
        Assert.Equal("roll", pane.FolderName.Text);
        Assert.Equal(game, settings.ProjectFolder);
        window.CloseFolderItem.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Equal(game, pane.Folder);
        Assert.True(window.NewScriptItem.IsEnabled);

        // Back, too, when a program of the user's own is opened.
        await window.ExamplesPane.Open(roll);
        await window.OpenDocument(Path.Combine(game, "main.bb"));
        Assert.Equal(game, pane.Folder);
    }

    [AvaloniaFact]
    public async Task WithNoFolderOfTheirOwn_AProgramOpenedAfterAnExample_BringsItsFolder()
    {
        using var ide = new TestIde();
        var game = Game(ide);
        var settings = new Settings();
        var window = ShowWithExamples(ide, settings);
        await window.ExamplesPane.Open(window.ExamplesPane.EntriesOf("Games")[0]);
        Assert.Null(settings.ProjectFolder);

        await window.OpenDocument(Path.Combine(game, "main.bb"));
        Assert.Equal(game, window.ProjectPane.Folder);
        Assert.Equal(game, settings.ProjectFolder);
    }

    [AvaloniaFact]
    public async Task TheFirstSave_SetsTheFolder_AndASaveAfterCloseFolderDoesNot()
    {
        using var ide = new TestIde();
        var window = ide.Show();
        ide.Dialogs.SaveAnswers.Enqueue(Path.Combine(ide.Folder, "new.bb"));
        TestIde.Press(window, Key.S, TestIde.Cmd);
        await WaitFor(() => window.ProjectPane.Folder == ide.Folder);

        window.CloseFolderItem.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Null(window.ProjectPane.Folder);
        TestIde.Press(window, Key.S, TestIde.Cmd);
        TestIde.Pump();
        Assert.Null(window.ProjectPane.Folder);
    }

    [AvaloniaFact]
    public async Task TheFolderAndTheTab_AreRemembered()
    {
        using var ide = new TestIde();
        var window = await ShowGame(ide);
        window.Close();
        await WaitFor(() => File.Exists(ide.SettingsPath));

        var again = ide.Show(ide.NewServices(Settings.Load(ide.SettingsPath)));
        Assert.Equal(window.ProjectPane.Folder, again.ProjectPane.Folder);
        Assert.Same(again.ProjectTab, again.SideTabs.SelectedItem);

        var gone = ide.Show(ide.NewServices(new Settings { ProjectFolder = Path.Combine(ide.Folder, "gone") }));
        Assert.Null(gone.ProjectPane.Folder);
    }

    // ---- The tree ------------------------------------------------------------------------------------------------

    [AvaloniaFact]
    public async Task ChangesOnDisk_AreShown_AndExpansionAndSelectionStay()
    {
        using var ide = new TestIde();
        var window = await ShowGame(ide);
        var pane = window.ProjectPane;
        Entry(pane, Path.Combine(pane.Folder!, "media", "ship.png"));
        Assert.Equal(["media", "  rock.png", "  ship.png", "src", "main.bb"], pane.Rows());

        ide.WriteFile("game/media/alien.png", "");
        File.Delete(Path.Combine(pane.Folder!, "media", "rock.png"));
        await WaitFor(() => pane.Rows().SequenceEqual(["media", "  alien.png", "  ship.png", "src", "main.bb"]));
        Assert.Equal("ship.png", pane.Selected?.Name);

        Directory.Delete(pane.Folder!, recursive: true);
        pane.Refresh();
        Assert.True(pane.EmptyPanel.IsVisible);
        Assert.Contains("not there any more", pane.EmptyText.Text);

        Game(ide);
        pane.Refresh();
        Assert.Equal(["media", "  rock.png", "  ship.png", "src", "main.bb"], pane.Rows());
    }

    [AvaloniaFact]
    public async Task EnterAndDoubleClick_OpenAScript_AndOnlyNameAnotherFile()
    {
        using var ide = new TestIde();
        var window = await ShowGame(ide);
        var pane = window.ProjectPane;
        Entry(pane, Path.Combine(pane.Folder!, "main.bb"));
        ((TreeViewItem)pane.Tree.SelectedItem!).Focus();
        TestIde.Press(window, Key.Enter);
        await WaitFor(() => window.Documents.Active?.Title == "main.bb");

        Entry(pane, Path.Combine(pane.Folder!, "src", "enemy.bb"));
        TestIde.Pump();
        var row = Row(pane, "enemy.bb");
        row.RaiseEvent(new TappedEventArgs(InputElement.DoubleTappedEvent, null!) { Source = row });
        await WaitFor(() => window.Documents.Active?.Title == "enemy.bb");

        await pane.OpenEntry(Entry(pane, Path.Combine(pane.Folder!, "media", "ship.png")));
        Assert.Equal("enemy.bb", window.Documents.Active?.Title);
        Assert.Equal("ship.png\nImage, 4 bytes", pane.DescriptionText.Text);
    }

    // ---- Making, renaming, deleting --------------------------------------------------------------------------------

    [AvaloniaFact]
    public async Task NewScript_GoesToTheSelectedFolder_AndOpens()
    {
        using var ide = new TestIde();
        var window = await ShowGame(ide);
        var pane = window.ProjectPane;
        Entry(pane, Path.Combine(pane.Folder!, "src", "enemy.bb"));
        ide.Dialogs.NameAnswers.Enqueue("boss");

        TestIde.Press(window, Key.N, TestIde.Cmd | RawInputModifiers.Shift);
        await WaitFor(() => window.Documents.Active?.Title == "boss.bb");

        Assert.Equal(Path.Combine(pane.Folder!, "src", "boss.bb"), window.Documents.Active!.Path);
        Assert.Equal(ProjectFolder.StarterScript, window.Documents.Active.Text);
        Assert.Equal("boss.bb", pane.Selected?.Name);
        Assert.Equal(["New script in src"], ide.Dialogs.Asked);
    }

    [AvaloniaFact]
    public async Task NewFolder_IsMadeAndSelected()
    {
        using var ide = new TestIde();
        var window = await ShowGame(ide);
        window.ProjectPane.Tree.SelectedItem = null;
        ide.Dialogs.NameAnswers.Enqueue("sounds");
        await window.ProjectPane.NewFolder();
        Assert.True(Directory.Exists(Path.Combine(window.ProjectPane.Folder!, "sounds")));
        Assert.Equal("sounds", window.ProjectPane.Selected?.Name);
    }

    [AvaloniaFact]
    public async Task RenamingAFolder_TakesTheOpenTabsAlong_WithTheirChanges()
    {
        using var ide = new TestIde();
        var window = await ShowGame(ide);
        var pane = window.ProjectPane;
        var tab = (await window.OpenDocument(Path.Combine(pane.Folder!, "src", "enemy.bb")))!;
        tab.Editor.Document.Insert(0, "; mine\r\n");
        var entry = Entry(pane, Path.Combine(pane.Folder!, "src"));
        ((TreeViewItem)pane.Tree.SelectedItem!).IsExpanded = true;

        ide.Dialogs.NameAnswers.Enqueue("Source");
        await pane.Rename(entry);

        var moved = Path.Combine(pane.Folder!, "Source", "enemy.bb");
        Assert.Equal(moved, tab.Path);
        Assert.True(tab.IsModified);
        Assert.Contains(moved, window.Services.Settings.RecentFiles);
        Assert.Equal(["media", "Source", "  enemy.bb", "main.bb"], pane.Rows());
        Assert.True(await window.Documents.Save(tab));
        Assert.Equal("; mine\r\nPrint 1\r\n", ide.ReadFile("game/Source/enemy.bb"));
    }

    [AvaloniaFact]
    public async Task Rename_CanChangeTheCaseOnly()
    {
        using var ide = new TestIde();
        var window = await ShowGame(ide);
        var pane = window.ProjectPane;
        var tab = (await window.OpenDocument(Path.Combine(pane.Folder!, "main.bb")))!;
        ide.Dialogs.NameAnswers.Enqueue("Main.bb");
        await pane.Rename(Entry(pane, Path.Combine(pane.Folder!, "main.bb")));
        ide.Dialogs.NameAnswers.Enqueue("Media");
        await pane.Rename(Entry(pane, Path.Combine(pane.Folder!, "media")));

        Assert.Equal(["Media", "src", "Main.bb"], pane.Rows());
        Assert.Equal("Main.bb", tab.Title);
        Assert.Empty(ide.Dialogs.Messages);
    }

    [AvaloniaFact]
    public async Task Delete_Asks_ThenMovesToTheTrash_AndClosesOnlyUnmodifiedTabs()
    {
        using var ide = new TestIde();
        var window = await ShowGame(ide);
        var pane = window.ProjectPane;
        var main = (await window.OpenDocument(Path.Combine(pane.Folder!, "main.bb")))!;
        var enemy = (await window.OpenDocument(Path.Combine(pane.Folder!, "src", "enemy.bb")))!;
        enemy.Editor.Document.Insert(0, "; mine\r\n");

        ide.Dialogs.ConfirmAnswers.Enqueue(false);
        await pane.Delete(Entry(pane, main.Path!));
        Assert.True(File.Exists(main.Path));

        ide.Dialogs.ConfirmAnswers.Enqueue(true);
        Entry(pane, main.Path!);
        ((TreeViewItem)pane.Tree.SelectedItem!).Focus();
        TestIde.Press(window, OperatingSystem.IsMacOS() ? Key.Back : Key.Delete, OperatingSystem.IsMacOS() ? RawInputModifiers.Meta : RawInputModifiers.None);
        await WaitFor(() => !File.Exists(main.Path));
        Assert.True(File.Exists(Path.Combine(ide.Folder, ".trash", "main.bb")));
        Assert.DoesNotContain(main, window.Documents.Tabs);

        ide.Dialogs.ConfirmAnswers.Enqueue(true);
        await pane.Delete(Entry(pane, Path.Combine(pane.Folder!, "src")));
        Assert.Contains(enemy, window.Documents.Tabs);
        Assert.Contains("unsaved changes", ide.Dialogs.Asked[^1]);
        Assert.Equal(["media"], pane.Rows());
    }

    [AvaloniaFact]
    public async Task Delete_WithNoTrash_SaysWhy_AndDeletesNothing()
    {
        using var ide = new TestIde();
        var window = await ShowGame(ide);
        var pane = window.ProjectPane;
        ide.Trash.Refusal = "No trash here.";
        ide.Dialogs.ConfirmAnswers.Enqueue(true);
        await pane.Delete(Entry(pane, Path.Combine(pane.Folder!, "main.bb")));
        Assert.Equal(["No trash here."], ide.Dialogs.Messages);
        Assert.Contains("main.bb", pane.Rows());
    }

    [AvaloniaFact]
    public async Task TheBuiltInExamples_CannotBeChanged()
    {
        using var ide = new TestIde();
        var game = Game(ide);
        var window = ide.Show(ide.NewServices(new Settings { ProjectFolder = game }, examplesFolder: game));
        var pane = window.ProjectPane;

        Assert.False(pane.NewScriptButton.IsEnabled);
        await pane.NewScript();
        await pane.Delete(Entry(pane, Path.Combine(game, "main.bb")));
        await pane.CopyIn([ide.WriteFile("in/a.png", "a")], game);

        Assert.Equal(3, ide.Dialogs.Messages.Count);
        Assert.Equal(["media", "src", "main.bb"], pane.Rows());
    }

    // ---- Dropping files in -----------------------------------------------------------------------------------------

    static async Task<DataTransfer> Files(MainWindow window, params string[] paths)
    {
        var data = new DataTransfer();
        foreach (var path in paths)
            data.Add(DataTransferItem.CreateFile((await window.StorageProvider.TryGetFileFromPathAsync(path))!));
        return data;
    }

    [AvaloniaFact]
    public async Task FilesDroppedOnARow_GoToItsFolder_AndBelowTheRowsToTheProject()
    {
        using var ide = new TestIde();
        var window = await ShowGame(ide);
        var pane = window.ProjectPane;
        var data = await Files(window, ide.WriteFile("in/alien.png", "alien"));

        var row = Row(pane, "media");
        window.DragDrop(Centre(window, row), RawDragEventType.DragEnter, data, DragDropEffects.Copy);
        window.DragDrop(Centre(window, row), RawDragEventType.DragOver, data, DragDropEffects.Copy);
        Assert.Contains("dropTarget", row.FindAncestorOfType<TreeViewItem>()!.Classes);
        window.DragDrop(Centre(window, row), RawDragEventType.Drop, data, DragDropEffects.Copy);
        await WaitFor(() => pane.Selected?.Name == "alien.png");
        Assert.Equal("alien", ide.ReadFile("game/media/alien.png"));
        Assert.Equal(["media", "  alien.png", "  rock.png", "  ship.png", "src", "main.bb"], pane.Rows());
        Assert.DoesNotContain("dropTarget", row.FindAncestorOfType<TreeViewItem>()!.Classes);

        var below = pane.Tree.TranslatePoint(new Point(50, pane.Tree.Bounds.Height - 10), window)!.Value;
        window.DragDrop(below, RawDragEventType.DragEnter, data, DragDropEffects.Copy);
        window.DragDrop(below, RawDragEventType.Drop, data, DragDropEffects.Copy);
        await WaitFor(() => File.Exists(Path.Combine(pane.Folder!, "alien.png")));
    }

    [AvaloniaFact]
    public async Task EachClash_Asks_AndCancelCopiesNothing()
    {
        using var ide = new TestIde();
        var window = await ShowGame(ide);
        var pane = window.ProjectPane;
        var media = Path.Combine(pane.Folder!, "media");
        string[] dropped = [ide.WriteFile("in/alien.png", "new"), ide.WriteFile("in/rock.png", "new"), ide.WriteFile("in/ship.png", "new")];

        ide.Dialogs.ReplaceAnswers.Enqueue(ReplaceChoice.Replace);
        ide.Dialogs.ReplaceAnswers.Enqueue(ReplaceChoice.Cancel);
        await pane.CopyIn(dropped, media);
        Assert.Equal("rock", ide.ReadFile("game/media/rock.png"));
        Assert.False(File.Exists(Path.Combine(media, "alien.png")));

        ide.Dialogs.ReplaceAnswers.Enqueue(ReplaceChoice.Replace);
        ide.Dialogs.ReplaceAnswers.Enqueue(ReplaceChoice.Skip);
        await pane.CopyIn(dropped, media);
        Assert.Equal("new", ide.ReadFile("game/media/alien.png"));
        Assert.Equal("new", ide.ReadFile("game/media/rock.png"));
        Assert.Equal("ship", ide.ReadFile("game/media/ship.png"));
        Assert.Equal("rock.png in media", ide.Dialogs.Asked[^2]);
    }

    [AvaloniaFact]
    public async Task AFileOpenInATab_IsNotReplaced()
    {
        using var ide = new TestIde();
        var window = await ShowGame(ide);
        var pane = window.ProjectPane;
        await window.OpenDocument(Path.Combine(pane.Folder!, "main.bb"));
        await pane.CopyIn([ide.WriteFile("in/main.bb", "End")], pane.Folder!);
        Assert.StartsWith("main.bb is open in a tab", Assert.Single(ide.Dialogs.Messages));
        Assert.StartsWith("Include", ide.ReadFile("game/main.bb"));
    }

    // ---- Dragging a file out ---------------------------------------------------------------------------------------

    /// <summary>Drops the file on the first line of the active tab, at its left edge or past its end.</summary>
    static void DropOnEditor(MainWindow window, ProjectEntry asset, bool pastEnd)
    {
        var view = window.Documents.Active!.Editor.TextArea.TextView;
        var at = view.TranslatePoint(new Point(pastEnd ? view.Bounds.Width - 20 : 1, 8), window)!.Value;
        var data = ProjectPane.DragData(asset);
        window.DragDrop(at, RawDragEventType.DragEnter, data, DragDropEffects.Copy);
        window.DragDrop(at, RawDragEventType.DragOver, data, DragDropEffects.Copy);
        window.DragDrop(at, RawDragEventType.Drop, data, DragDropEffects.Copy);
        TestIde.Pump();
    }

    [AvaloniaFact]
    public async Task AnAssetDroppedInTheEditor_InsertsItsPath_RelativeToTheProgram()
    {
        using var ide = new TestIde();
        var window = await ShowGame(ide);
        var pane = window.ProjectPane;
        var ship = Entry(pane, Path.Combine(pane.Folder!, "media", "ship.png"));

        var main = (await window.OpenDocument(Path.Combine(pane.Folder!, "main.bb")))!;
        main.Editor.Document.Text = "img = LoadImage ";
        TestIde.Pump();
        DropOnEditor(window, ship, pastEnd: true);
        Assert.Equal("img = LoadImage \"media/ship.png\"", main.Text);
        Assert.Equal(main.Text.Length, main.Editor.CaretOffset);
        main.Editor.Undo();
        Assert.Equal("img = LoadImage ", main.Text);
        Assert.True(await window.Documents.Save(main));
        await window.Documents.Close(main);

        // In src/, the path is still from the folder of main.bb, where the program runs; main.bb need not be open.
        File.WriteAllText(Path.Combine(pane.Folder!, "main.bb"), "Include \"src/enemy.bb\"");
        var enemy = (await window.OpenDocument(Path.Combine(pane.Folder!, "src", "enemy.bb")))!;
        TestIde.Pump();
        DropOnEditor(window, ship, pastEnd: false);
        Assert.StartsWith("\"media/ship.png\"Print 1", enemy.Text);

        // A tab never saved: from the project's folder.
        var untitled = window.Documents.New();
        TestIde.Pump();
        DropOnEditor(window, ship, pastEnd: false);
        Assert.Equal("\"media/ship.png\"", untitled.Text);
    }

    [AvaloniaFact]
    public async Task AnAssetAProgramCannotName_AndAReadOnlyTab_InsertNothing()
    {
        using var ide = new TestIde();
        var window = await ShowGame(ide);
        var pane = window.ProjectPane;
        ide.WriteFile("game/media/корабель.png", "");
        pane.Refresh();
        var tab = window.Documents.New();
        TestIde.Pump();
        DropOnEditor(window, Entry(pane, Path.Combine(pane.Folder!, "media", "корабель.png")), pastEnd: false);
        Assert.Equal("", tab.Text);
        Assert.Contains("Latin-1", window.StatusMessage.Text);

        var example = (await window.Documents.Open(ide.WriteFile("demo.bb", "End"), builtInExample: true))!;
        TestIde.Pump();
        DropOnEditor(window, Entry(pane, Path.Combine(pane.Folder!, "media", "ship.png")), pastEnd: false);
        Assert.Equal("End", example.Text);
    }

    // ---- The name question -----------------------------------------------------------------------------------------

    [AvaloniaFact]
    public void NameDialog_SaysWhatIsWrong_AndOffersOkOnlyForAGoodName()
    {
        var dialog = WindowDialogs.BuildName("Rename ship.png", "ship.png", t => t == "bad" ? "No." : t.Length == 0 ? "Type a name." : null);
        dialog.Show();
        TestIde.Pump();
        var box = dialog.GetVisualDescendants().OfType<TextBox>().Single();
        var ok = dialog.GetVisualDescendants().OfType<Button>().First(b => b.Content is "OK");
        var why = dialog.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Classes.Contains("dialogProblem"));
        Assert.Equal("ship", box.SelectedText);

        box.Text = "bad";
        TestIde.Pump();
        Assert.False(ok.IsEnabled);
        Assert.Equal("No.", why.Text);
        box.Text = "";
        TestIde.Pump();
        Assert.False(ok.IsEnabled);
        Assert.Equal("", why.Text);
        box.Text = "good";
        TestIde.Pump();
        Assert.True(ok.IsEnabled);
        dialog.Close();
    }
}
