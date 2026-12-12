namespace Bolt.Ide.Tests.Ui;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Bolt.Ide.Core;

public class ShellTests
{
    [AvaloniaFact]
    public void WindowConstructs_WithMissingContent()
    {
        using var ide = new TestIde();
        var window = ide.Show();

        var tab = Assert.Single(window.Documents.Tabs);
        Assert.Same(tab, window.Documents.Active);
        Assert.Equal("untitled-1.bb", tab.Title);
        Assert.Null(tab.Path);
        Assert.False(tab.IsModified);
        Assert.NotNull(window.ExamplesHost);
        Assert.NotNull(window.HelpHost);
        Assert.NotNull(window.OutputHost);
    }

    [AvaloniaFact]
    public async Task NewOpenSave()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print \"café\"\r\n");
        var window = ide.Show();

        var tab = await window.Documents.Open(path);
        Assert.NotNull(tab);
        Assert.Same(tab, window.Documents.Active);
        Assert.Equal("prog.bb", tab.Title);
        Assert.Equal("Print \"café\"\r\n", tab.Text);
        Assert.False(tab.IsModified);
        Assert.DoesNotContain(window.Documents.Tabs, t => t.Path is null);    // the empty untitled tab made way

        TestIde.FocusEditor(window);
        TestIde.Type(window, "; ");
        Assert.True(tab.IsModified);
        Assert.Equal("prog.bb *", tab.Header);

        Assert.True(await window.Documents.Save(tab));
        Assert.False(tab.IsModified);
        Assert.Equal("prog.bb", tab.Header);
        Assert.Equal("; Print \"café\"\r\n", ide.ReadFile("prog.bb"));
        Assert.Contains(path, ide.Services.Settings.RecentFiles);

        var untitled = window.Documents.New();
        Assert.Equal("untitled-1.bb", untitled.Title);
        Assert.Same(untitled, window.Documents.Active);
        TestIde.FocusEditor(window);
        TestIde.Type(window, "End");
        var newPath = Path.Combine(ide.Folder, "new.bb");
        ide.Dialogs.SaveAnswers.Enqueue(newPath);
        Assert.True(await window.Documents.Save(untitled));
        Assert.Equal(["untitled-1.bb"], ide.Dialogs.SaveSuggestions);
        Assert.Equal(newPath, untitled.Path);
        Assert.Equal("new.bb", untitled.Title);
        Assert.Equal("End", ide.ReadFile("new.bb"));
    }

    [AvaloniaFact]
    public async Task OpeningTheSameFileTwice_SelectsTheTab()
    {
        using var ide = new TestIde();
        var a = ide.WriteFile("a.bb", "Print 1");
        var b = ide.WriteFile("b.bb", "Print 2");
        var window = ide.Show();

        var tabA = await window.Documents.Open(a);
        await window.Documents.Open(b);
        var again = await window.Documents.Open(a.ToUpperInvariant());

        Assert.Same(tabA, again);
        Assert.Same(tabA, window.Documents.Active);
        Assert.Equal(2, window.Documents.Tabs.Count);
    }

    [AvaloniaFact]
    public async Task ClosingModifiedTab_Asks()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print 1");
        var window = ide.Show();

        var tab = (await window.Documents.Open(path))!;
        TestIde.FocusEditor(window);
        TestIde.Type(window, "x");

        ide.Dialogs.SaveChangesAnswers.Enqueue(SaveChoice.Cancel);
        Assert.False(await window.Documents.Close(tab));
        Assert.Contains(tab, window.Documents.Tabs);
        Assert.Equal(["prog.bb"], ide.Dialogs.SaveChangesAsked);

        ide.Dialogs.SaveChangesAnswers.Enqueue(SaveChoice.Discard);
        Assert.True(await window.Documents.Close(tab));
        Assert.DoesNotContain(tab, window.Documents.Tabs);
        Assert.Equal("Print 1", ide.ReadFile("prog.bb"));

        tab = (await window.Documents.Open(path))!;
        TestIde.FocusEditor(window);
        TestIde.Type(window, "y");
        ide.Dialogs.SaveChangesAnswers.Enqueue(SaveChoice.Save);
        Assert.True(await window.Documents.Close(tab));
        Assert.DoesNotContain(tab, window.Documents.Tabs);
        Assert.Equal("yPrint 1", ide.ReadFile("prog.bb"));

        // An unmodified tab closes without asking.
        tab = (await window.Documents.Open(path))!;
        Assert.True(await window.Documents.Close(tab));
        Assert.Equal(3, ide.Dialogs.SaveChangesAsked.Count);
    }

    [AvaloniaFact]
    public async Task ClosingTheWindow_WithModifiedTab_CanBeCancelled()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print 1");
        var window = ide.Show();
        var tab = (await window.Documents.Open(path))!;
        TestIde.FocusEditor(window);
        TestIde.Type(window, "x");

        ide.Dialogs.SaveChangesAnswers.Enqueue(SaveChoice.Cancel);
        window.Close();
        TestIde.Pump();
        Assert.True(window.IsVisible);
        Assert.Contains(tab, window.Documents.Tabs);
        Assert.True(tab.IsModified);
        Assert.False(File.Exists(ide.SettingsPath));

        ide.Dialogs.SaveChangesAnswers.Enqueue(SaveChoice.Discard);
        window.Close();
        TestIde.Pump();
        Assert.False(window.IsVisible);
        Assert.Equal("Print 1", ide.ReadFile("prog.bb"));
        Assert.True(File.Exists(ide.SettingsPath));
    }

    [AvaloniaFact]
    public async Task FailedSave_KeepsTabModified_AndReportsError()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile(Path.Combine("gone", "prog.bb"), "Print 1");
        var window = ide.Show();
        var tab = (await window.Documents.Open(path))!;
        TestIde.FocusEditor(window);
        TestIde.Type(window, "x");
        Directory.Delete(Path.Combine(ide.Folder, "gone"), recursive: true);

        Assert.False(await window.Documents.Save(tab));
        Assert.True(tab.IsModified);
        Assert.Single(ide.Dialogs.Messages);
    }

    [AvaloniaFact]
    public async Task BuiltInExample_IsReadOnly_AndSaveCopyMakesItEditable()
    {
        using var ide = new TestIde();
        const string text = "Graphics 640,480\r\nWaitKey\r\n";
        var example = ide.WriteFile("examples/demo/main.bb", text);
        ide.WriteFile("examples/demo/src/level.bb", "Print 1\r\n");
        ide.WriteFile("examples/demo/media/ship/ship.png", "ship");
        ide.WriteFile("examples/other/main.bb", "End\r\n");
        var window = ide.Show(ide.NewServices(ide.Services.Settings, examplesFolder: Path.Combine(ide.Folder, "examples")));

        var tab = (await window.Documents.Open(example, builtInExample: true))!;
        Assert.True(tab.IsReadOnly);
        Assert.True(tab.IsBuiltInExample);
        Assert.True(tab.ExampleBar.IsVisible);
        TestIde.FocusEditor(window);
        TestIde.Type(window, "x");
        Assert.Equal(text, tab.Text);
        Assert.False(tab.IsModified);
        Assert.DoesNotContain(example, ide.Services.Settings.RecentFiles);

        var place = Directory.CreateDirectory(Path.Combine(ide.Folder, "mine")).FullName;
        var copyPath = Path.Combine(place, "demo", "main.bb");
        ide.Dialogs.FolderAnswers.Enqueue(place);
        var index = window.Documents.Tabs.ToList().IndexOf(tab);
        tab.SaveCopyButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        TestIde.Pump();

        var copy = window.Documents.Active!;
        Assert.NotSame(tab, copy);
        Assert.DoesNotContain(tab, window.Documents.Tabs);
        Assert.Same(copy, window.Documents.Tabs[index]);
        Assert.Equal(copyPath, copy.Path);
        Assert.False(copy.IsReadOnly);
        Assert.False(copy.IsBuiltInExample);
        Assert.False(copy.ExampleBar.IsVisible);
        Assert.Equal(File.ReadAllBytes(example), File.ReadAllBytes(copyPath));
        Assert.Equal("Print 1\r\n", ide.ReadFile("mine/demo/src/level.bb"));
        Assert.Equal("ship", ide.ReadFile("mine/demo/media/ship/ship.png"));
        Assert.Equal([Path.Combine(place, "demo")], Directory.GetFileSystemEntries(place));
        Assert.Equal(Path.Combine(place, "demo"), window.ProjectPane.Folder);
        Assert.True(window.ProjectPane.CanChange);
        Assert.Equal(Path.Combine(place, "demo"), ide.Services.Settings.ProjectFolder);
        Assert.Same(window.ProjectTab, window.SideTabs.SelectedItem);
        Assert.Contains(copyPath, ide.Services.Settings.RecentFiles);

        TestIde.FocusEditor(window);
        TestIde.Type(window, "x");
        Assert.True(copy.IsModified);
    }

    [AvaloniaFact]
    public async Task NonLatin1Input_IsRefused()
    {
        using var ide = new TestIde();
        var window = ide.Show();
        var tab = window.Documents.Active!;
        TestIde.FocusEditor(window);

        TestIde.Type(window, "a");
        Assert.Equal("", window.StatusMessage.Text ?? "");
        TestIde.Type(window, "Ж");
        Assert.Equal("a", tab.Text);
        Assert.Equal("Only Latin-1 characters can be used in a .bb file", window.StatusMessage.Text);

        // Pasted text keeps its Latin-1 characters only.
        await window.Clipboard!.SetTextAsync("bЖcé");
        TestIde.Press(window, Key.V, TestIde.Cmd);
        Assert.Equal("abcé", tab.Text);
    }

    [AvaloniaFact]
    public void Settings_SavedOnClose_AndRestored()
    {
        using var ide = new TestIde();
        var window = ide.Show();
        TestIde.FocusEditor(window);
        Assert.Equal(14, window.Documents.Active!.Editor.FontSize);

        TestIde.Press(window, Key.OemPlus, TestIde.Cmd);
        TestIde.Press(window, Key.OemPlus, TestIde.Cmd);
        TestIde.Press(window, Key.OemPlus, TestIde.Cmd);
        TestIde.Press(window, Key.OemMinus, TestIde.Cmd);
        var second = window.Documents.New();
        Assert.Equal(16, window.Documents.Tabs[0].Editor.FontSize);
        Assert.Equal(16, second.Editor.FontSize);

        // Cmd+wheel (Ctrl+wheel off macOS) over the editor changes it too.
        var editor = second.Editor;
        var centre = editor.TranslatePoint(new Point(editor.Bounds.Width / 2, editor.Bounds.Height / 2), window)!.Value;
        window.MouseWheel(centre, new Vector(0, 1), TestIde.Cmd);
        TestIde.Pump();
        Assert.Equal(17, second.Editor.FontSize);

        window.ReleaseButton.IsChecked = true;
        Assert.Equal("Release", window.ModeText.Text);
        window.Close();
        TestIde.Pump();

        var loaded = Settings.Load(ide.SettingsPath);
        Assert.Equal(17, loaded.FontSize);
        Assert.True(loaded.Release);

        var again = ide.Show(ide.NewServices(loaded));
        Assert.Equal(17, again.Documents.Active!.Editor.FontSize);
        Assert.True(again.ReleaseButton.IsChecked);
        Assert.Equal("Release", again.ModeText.Text);
    }

    [AvaloniaFact]
    public async Task GoTo_OpensFileAndPlacesCaret()
    {
        using var ide = new TestIde();
        var first = ide.WriteFile("first.bb", "a\r\nb\r\nPrint 123\r\nd\r\n");
        var other = ide.WriteFile("other.bb", "Print 2");
        var window = ide.Show();

        window.GoTo(first, 3, 4);
        TestIde.Pump();
        var tab = window.Documents.Active!;
        Assert.Equal(first, tab.Path);
        Assert.Equal(3, tab.Editor.TextArea.Caret.Line);
        Assert.Equal(4, tab.Editor.TextArea.Caret.Column);
        Assert.True(tab.Editor.TextArea.IsKeyboardFocusWithin);

        await window.Documents.Open(other);
        window.GoTo(first, 2, 1);
        TestIde.Pump();
        Assert.Same(tab, window.Documents.Active);
        Assert.Equal(2, window.Documents.Tabs.Count);
        Assert.Equal(2, tab.Editor.TextArea.Caret.Line);
    }

    [AvaloniaFact]
    public async Task CtrlG_AsksForALine()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "a\r\nb\r\nc\r\n");
        var window = ide.Show();
        var tab = (await window.Documents.Open(path))!;
        TestIde.FocusEditor(window);

        TestIde.Press(window, Key.G, TestIde.Cmd);
        Assert.True(window.GoToLineBar.IsVisible);
        TestIde.Type(window, "3\n");
        Assert.False(window.GoToLineBar.IsVisible);
        Assert.Equal(3, tab.Editor.TextArea.Caret.Line);
        Assert.True(tab.Editor.TextArea.IsKeyboardFocusWithin);
    }

    /// <summary>AltGr arrives as Ctrl+Alt on Windows: AltGr+O or AltGr+G types a character on some layouts, and must not
    /// be taken for a shortcut.</summary>
    [AvaloniaFact]
    public async Task CtrlAlt_IsNotCtrl()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "a\r\nb\r\n");
        var window = ide.Show();
        await window.Documents.Open(path);
        TestIde.FocusEditor(window);
        ide.Dialogs.OpenAnswers.Enqueue(path);

        TestIde.Press(window, Key.O, RawInputModifiers.Control | RawInputModifiers.Alt);
        TestIde.Press(window, Key.G, RawInputModifiers.Control | RawInputModifiers.Alt);

        Assert.Single(ide.Dialogs.OpenAnswers);   // no open dialog was asked
        Assert.False(window.GoToLineBar.IsVisible);
        Assert.Single(window.Documents.Tabs);
    }

    [AvaloniaFact]
    public void Keys_NewNextTabAndClose()
    {
        using var ide = new TestIde();
        var window = ide.Show();
        var first = window.Documents.Active!;
        TestIde.FocusEditor(window);

        TestIde.Press(window, Key.N, TestIde.Cmd);
        Assert.Equal(2, window.Documents.Tabs.Count);
        var second = window.Documents.Active!;
        Assert.NotSame(first, second);

        TestIde.Press(window, Key.Tab, RawInputModifiers.Control);
        Assert.Same(first, window.Documents.Active);

        TestIde.Press(window, Key.W, TestIde.Cmd);
        Assert.Equal([second], window.Documents.Tabs);

        TestIde.FocusEditor(window);
        TestIde.Press(window, Key.F, TestIde.Cmd);
        Assert.True(second.Editor.SearchPanel.IsOpened);
        Assert.False(second.Editor.SearchPanel.IsReplaceMode);
        // Replace: Cmd+Option+F on macOS (Cmd+H hides the app there), Ctrl+H elsewhere.
        if (OperatingSystem.IsMacOS())
            TestIde.Press(window, Key.F, RawInputModifiers.Meta | RawInputModifiers.Alt);
        else
            TestIde.Press(window, Key.H, RawInputModifiers.Control);
        Assert.True(second.Editor.SearchPanel.IsReplaceMode);
    }

    /// <summary>On macOS Ctrl+letter moves the caret (Ctrl+A, Ctrl+E, Ctrl+F…), so the IDE's shortcuts are on Cmd only.</summary>
    [AvaloniaFact]
    public void Ctrl_IsNotTheShortcutKey_OnMacOS()
    {
        if (!OperatingSystem.IsMacOS()) return;
        using var ide = new TestIde();
        var window = ide.Show();
        var tab = window.Documents.Active!;
        TestIde.FocusEditor(window);

        TestIde.Press(window, Key.N, RawInputModifiers.Control);
        TestIde.Press(window, Key.G, RawInputModifiers.Control);
        TestIde.Press(window, Key.OemPlus, RawInputModifiers.Control);

        Assert.Single(window.Documents.Tabs);
        Assert.False(window.GoToLineBar.IsVisible);
        Assert.Equal(14, tab.Editor.FontSize);
    }

    [AvaloniaFact]
    public void MenuAndToolbar_ShowThePlatformsKeys()
    {
        using var ide = new TestIde();
        var window = ide.Show();
        var items = window.MainMenu.GetLogicalDescendants().OfType<MenuItem>().Where(i => i.InputGesture is not null)
            .ToDictionary(i => (string)i.Header!, i => i.InputGesture);
        var mac = OperatingSystem.IsMacOS();
        var cmd = mac ? KeyModifiers.Meta : KeyModifiers.Control;

        Assert.Equal(new KeyGesture(Key.N, cmd), items["_New"]);
        Assert.Equal(new KeyGesture(Key.S, cmd | KeyModifiers.Shift), items["Save _As…"]);
        Assert.Equal(new KeyGesture(Key.V, cmd), items["_Paste"]);
        Assert.Equal(mac ? new KeyGesture(Key.Z, cmd | KeyModifiers.Shift) : new KeyGesture(Key.Y, cmd), items["_Redo"]);
        Assert.Equal(mac ? new KeyGesture(Key.F, cmd | KeyModifiers.Alt) : new KeyGesture(Key.H, cmd), items["R_eplace…"]);
        Assert.Equal(new KeyGesture(Key.F5), window.RunMenuItem.InputGesture);
        Assert.Equal(mac ? "New (Cmd+N)" : "New (Ctrl+N)", ToolTip.GetTip(window.NewButton));
        Assert.Equal(mac ? "Save (Cmd+S)" : "Save (Ctrl+S)", ToolTip.GetTip(window.SaveButton));
    }

    [AvaloniaFact]
    public async Task ViewMenu_TogglesPanes_AndFileMenuListsRecentFiles()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print 1");
        var window = ide.Show();
        Assert.True(window.HelpHost.IsVisible);
        Assert.True(window.ShowHelpItem.IsChecked);

        window.ShowHelpItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        TestIde.Pump();
        Assert.False(window.HelpHost.IsVisible);
        Assert.False(window.ShowHelpItem.IsChecked);
        Assert.False(ide.Services.Settings.ShowHelp);
        Assert.Equal(0, window.MainGrid.ColumnDefinitions[4].Width.Value);

        window.ShowPane(Pane.Output, false);
        Assert.False(window.OutputHost.IsVisible);
        window.ShowPane(Pane.Help, true);
        Assert.True(window.HelpHost.IsVisible);
        Assert.True(window.ShowHelpItem.IsChecked);
        Assert.True(window.MainGrid.ColumnDefinitions[4].Width.Value > 0);

        Assert.False(window.RecentMenu.IsEnabled);
        await window.Documents.Open(path);
        var recent = Assert.Single(window.RecentMenu.Items.OfType<MenuItem>());
        Assert.Equal(path, Assert.IsType<TextBlock>(recent.Header).Text);
    }

    [AvaloniaFact]
    public void Editor_KeepsIndentation_AndTabs()
    {
        using var ide = new TestIde();
        var window = ide.Show();
        var tab = window.Documents.Active!;
        TestIde.FocusEditor(window);

        TestIde.Type(window, "If 1\n");
        TestIde.Press(window, Key.Tab);
        TestIde.Type(window, "Print 1\nEnd");
        var nl = Environment.NewLine;
        Assert.Equal($"If 1{nl}\tPrint 1{nl}\tEnd", tab.Text);
        Assert.True(tab.Editor.ShowLineNumbers);
        Assert.True(tab.Editor.Options.HighlightCurrentLine);
        Assert.False(tab.Editor.Options.ConvertTabsToSpaces);
    }
}
