namespace Bolt.Ide.Tests.Ui;

using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Bolt.Ide.Core;
using AvaloniaButton = Avalonia.Controls.Button;

/// <summary>A help folder and an examples folder inside the test's temp folder, and services over them.</summary>
static class HelpFixture
{
    public static IdeServices Services(TestIde ide, bool withExamplesList = true)
    {
        var help = Path.Combine(ide.Folder, "help");
        var examples = Path.Combine(ide.Folder, "examples");
        ide.WriteFile("help/index.md", "# Bolt help\n\nWelcome. See [loops](language/loops.md).\n");
        ide.WriteFile("help/language/loops.md", "# Loops\n\nA `While` loop ends with `Wend`.\n");
        ide.WriteFile("help/tutorials/01-first.md", "# First window\n\nStep by step.\n");
        ide.WriteFile("help/commands/Flip.md",
            "Flips the buffers. See `Cls` and [the loops](../language/loops.md), the [bounce](example:bounce.bb) example and [a site](https://example.com).\n\n"
            + "```bb run\nGraphics 640,480\nFlip\n```\n");
        ide.WriteFile("examples/bounce.bb", "Print \"bounce\"\r\n");
        ide.WriteFile("examples/tutorials/first.bb", "Print \"first\"\r\n");
        ide.WriteFile("examples/island/island.bb", "Print \"island\"\r\n");
        ide.WriteFile("examples/game.bb", "Print \"game\"\r\n");
        ide.WriteFile("help/examples/island.md", "# The island\n\nA tour.\n");
        if (withExamplesList)
            ide.WriteFile("help/examples.md",
                "# Examples\n\n## Tutorials\n- [First window](tutorials/first.bb): Opens a window. (help: tutorials/01-first)\n\n"
                + "## Examples\n- [Bounce](bounce.bb): A bouncing ball.\n\n## Demos\n- [Island](island/island.bb): An island. (help: examples/island)\n\n"
                + "## Games\n- [Game](game.bb): A game.\n");
        var catalog = CommandCatalog.Default;
        var examplesList = ExamplesList.Load(Path.Combine(help, "examples.md"), examples);
        var services = ide.NewServices(Settings.Load(ide.SettingsPath), examplesList);
        return new IdeServices
        {
            Settings = services.Settings,
            SettingsPath = services.SettingsPath,
            Catalog = catalog,
            Help = new HelpLibrary(help, examples, catalog),
            Examples = examplesList,
            Dialogs = services.Dialogs,
            Launcher = services.Launcher,
            ExecutablePath = services.ExecutablePath,
            ExecutablePrefixArgs = services.ExecutablePrefixArgs,
        };
    }
}

public class HelpTests
{
    static (MainWindow Window, DocumentTab Tab, HelpPane Pane) Start(TestIde ide, string text = "", IdeServices? services = null)
    {
        var window = ide.Show(services ?? HelpFixture.Services(ide));
        window.ProgramModel.Debounce = TimeSpan.Zero;
        var tab = window.Documents.Active!;
        tab.Editor.Document.Text = text;
        tab.Editor.TextArea.Caret.Offset = text.Length;
        TestIde.FocusEditor(window);
        return (window, tab, window.HelpPane);
    }

    static void F1(MainWindow window) => TestIde.Press(window, Key.F1);

    static bool EditorHasFocus(MainWindow window, DocumentTab tab) =>
        window.FocusManager?.GetFocusedElement() == tab.Editor.TextArea;

    static AvaloniaButton ButtonLabelled(HelpPane pane, string label) =>
        pane.GetVisualDescendants().OfType<AvaloniaButton>().First(b => b.Content as string == label);

    static void Click(AvaloniaButton button)
    {
        button.RaiseEvent(new RoutedEventArgs(AvaloniaButton.ClickEvent));
        TestIde.Pump();
    }

    [AvaloniaFact]
    public void F1OnCommand_ShowsItsPage()
    {
        using var ide = new TestIde();
        var (window, tab, pane) = Start(ide, "Flip");

        F1(window);

        Assert.Equal("command:Flip", pane.CurrentPageId);
        Assert.Contains("Flip [vwait=1]", pane.MarkdownView.PlainText);
        Assert.True(EditorHasFocus(window, tab));
    }

    [AvaloniaFact]
    public void F1OnKeyword_ShowsLanguagePage()
    {
        using var ide = new TestIde();
        var (window, _, pane) = Start(ide, "Wend");

        F1(window);

        Assert.Equal("language/loops", pane.CurrentPageId);
        Assert.Contains("A While loop ends with Wend.", pane.MarkdownView.PlainText);
    }

    [AvaloniaFact]
    public async Task F1OnProgramFunction_ShowsDeclaration_AndSourceLinkGoesThere()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Function Spin(a%)\r\nEnd Function\r\n\r\nSpin(1)\r\n");
        var window = ide.Show(HelpFixture.Services(ide));
        var tab = (await window.Documents.Open(path))!;
        TestIde.FocusEditor(window);
        tab.Editor.CaretOffset = tab.Text.LastIndexOf("Spin", StringComparison.Ordinal) + 2;

        F1(window);

        var pane = window.HelpPane;
        Assert.Equal("symbol:Spin", pane.CurrentPageId);
        Assert.Contains("Spin(a%)", pane.MarkdownView.PlainText);
        Assert.Contains("declared in prog.bb, line 1", pane.MarkdownView.PlainText);
        var source = pane.MarkdownView.LinkTargets.Single(t => t.StartsWith("source:", StringComparison.Ordinal));

        tab.Editor.CaretOffset = tab.Text.Length;
        Assert.Equal(5, tab.Editor.TextArea.Caret.Line);
        pane.ActivateLink(source);
        TestIde.Pump();

        Assert.Equal(1, tab.Editor.TextArea.Caret.Line);
        Assert.True(EditorHasFocus(window, tab));
    }

    [AvaloniaFact]
    public void SourceLinkInUnsavedTab_StaysInThatTab()
    {
        using var ide = new TestIde();
        var (window, tab, pane) = Start(ide, "Function Spin(a%)\nEnd Function\n\nSpin(1)");
        tab.Editor.CaretOffset = tab.Text.LastIndexOf("Spin", StringComparison.Ordinal) + 2;
        F1(window);
        var source = pane.MarkdownView.LinkTargets.Single(t => t.StartsWith("source:", StringComparison.Ordinal));

        tab.Editor.CaretOffset = tab.Text.Length;
        pane.ActivateLink(source);
        TestIde.Pump();

        Assert.Single(window.Documents.Tabs);
        Assert.Equal(1, tab.Editor.TextArea.Caret.Line);
        Assert.Empty(ide.Dialogs.Messages);
    }

    [AvaloniaFact]
    public void F1OnNothing_ShowsIndex()
    {
        using var ide = new TestIde();
        var (window, _, pane) = Start(ide, "Flip");
        F1(window);
        Assert.Equal("command:Flip", pane.CurrentPageId);

        TestIde.Type(window, "  ");
        F1(window);

        Assert.Equal("index", pane.CurrentPageId);
        Assert.Contains("Welcome.", pane.MarkdownView.PlainText);
    }

    [AvaloniaFact]
    public void F1OnUnknownWord_ShowsNoHelpPage()
    {
        using var ide = new TestIde();
        var (window, _, pane) = Start(ide, "Flipper");

        F1(window);

        Assert.Equal("No help for 'Flipper'", pane.CurrentPage.Title);
        Assert.Contains("No help for 'Flipper'", pane.MarkdownView.PlainText);
    }

    [AvaloniaFact]
    public void F1OnUnknownWord_ListsSearchResultsAsLinks()
    {
        using var ide = new TestIde();
        var (window, _, pane) = Start(ide, "Fli");

        F1(window);

        Assert.Equal("No help for 'Fli'", pane.CurrentPage.Title);
        Assert.Contains("command:Flip", pane.MarkdownView.LinkTargets);
        pane.ActivateLink("command:Flip");
        Assert.Equal("command:Flip", pane.CurrentPageId);
    }

    [AvaloniaFact]
    public void F1_ShowsPaneIfHidden()
    {
        using var ide = new TestIde();
        var (window, tab, pane) = Start(ide, "Flip");
        window.ShowPane(Pane.Help, false);

        F1(window);

        Assert.True(window.HelpHost.IsVisible);
        Assert.Equal("command:Flip", pane.CurrentPageId);
        Assert.True(EditorHasFocus(window, tab));
    }

    [AvaloniaFact]
    public void LinkNavigates_BackReturns_ForwardAgain()
    {
        using var ide = new TestIde();
        var (_, _, pane) = Start(ide);
        pane.Show("command:Flip");
        Assert.True(pane.CanGoBack);
        Assert.False(pane.CanGoForward);

        pane.ActivateLink("../language/loops.md");
        Assert.Equal("language/loops", pane.CurrentPageId);

        pane.Back();
        Assert.Equal("command:Flip", pane.CurrentPageId);
        Assert.True(pane.CanGoForward);
        pane.Forward();
        Assert.Equal("language/loops", pane.CurrentPageId);
        Assert.False(pane.CanGoForward);

        // Showing the page that is shown already adds nothing, whatever its case.
        pane.Show("LANGUAGE/loops");
        pane.Back();
        Assert.Equal("command:Flip", pane.CurrentPageId);
    }

    [AvaloniaFact]
    public void BackAndForwardButtonsAndAltKeys()
    {
        using var ide = new TestIde();
        var (window, _, pane) = Start(ide);
        pane.Show("command:Flip");
        pane.Show("language/loops");

        Click(pane.BackButton);
        Assert.Equal("command:Flip", pane.CurrentPageId);
        Click(pane.ForwardButton);
        Assert.Equal("language/loops", pane.CurrentPageId);

        pane.MarkdownView.Focus();
        TestIde.Pump();
        TestIde.Press(window, Key.Left, RawInputModifiers.Alt);
        Assert.Equal("command:Flip", pane.CurrentPageId);
        TestIde.Press(window, Key.Right, RawInputModifiers.Alt);
        Assert.Equal("language/loops", pane.CurrentPageId);
    }

    [AvaloniaFact]
    public void CommandPage_ShowsCategoryLineAndOriginMark()
    {
        using var ide = new TestIde();
        var (_, _, pane) = Start(ide);
        Assert.True(CommandCatalog.Default.TryGet("RenderCamera", out var renderCamera));

        pane.Show("command:RenderCamera");

        Assert.StartsWith($"Help › {renderCamera.Category}\nRenderCamera", pane.MarkdownView.PlainText);
        Assert.Equal("Bolt", MarkText(pane));
        Assert.Equal("../index.md", pane.MarkdownView.LinkTargets[0]);    // "Help" leads to the contents
        pane.ActivateLink(pane.MarkdownView.LinkTargets[0]);
        Assert.Equal("index", pane.CurrentPageId);

        pane.Show("command:Cls");
        Assert.Contains("Same as Blitz3D", pane.MarkdownView.PlainText);
        Assert.Equal("Same as Blitz3D", MarkText(pane));

        // A command Bolt does not have: no origin, so no mark.
        pane.Show("command:CallDLL");
        Assert.Null(MarkText(pane));

        // A written page: no category line, no mark, and its first heading is the title, drawn once.
        pane.Show("language/loops");
        Assert.StartsWith("Loops\nA While loop", pane.MarkdownView.PlainText);
        Assert.Null(MarkText(pane));
    }

    [AvaloniaFact]
    public void CommandPage_CategoryInCrumbsLinksToCategoryPage()
    {
        using var ide = new TestIde();
        var (_, _, pane) = Start(ide);

        pane.Show("command:AddCameraEffect");

        Assert.Equal("../index.md", pane.MarkdownView.LinkTargets[0]);
        Assert.Equal("category:camera-effects", pane.MarkdownView.LinkTargets[1]);
        Assert.StartsWith("Help › Camera effects\nAddCameraEffect", pane.MarkdownView.PlainText);
        pane.ActivateLink("category:camera-effects");
        Assert.Equal("category:camera-effects", pane.CurrentPageId);
        Assert.StartsWith("Camera effects\n", pane.MarkdownView.PlainText);
    }

    static string? MarkText(HelpPane pane) =>
        pane.MarkdownView.GetVisualDescendants().OfType<Avalonia.Controls.Border>().Where(b => b.Classes.Contains("help-mark"))
            .SelectMany(b => b.GetVisualDescendants().OfType<Avalonia.Controls.TextBlock>()).Select(t => t.Text).SingleOrDefault();

    [AvaloniaFact]
    public void EscapeInPane_FocusesEditor()
    {
        using var ide = new TestIde();
        var (window, tab, pane) = Start(ide);
        pane.SearchBox.Focus();
        TestIde.Pump();
        Assert.False(EditorHasFocus(window, tab));

        TestIde.Press(window, Key.Escape);

        Assert.True(EditorHasFocus(window, tab));
    }

    [AvaloniaFact]
    public void ExternalLink_IsNotActivated()
    {
        using var ide = new TestIde();
        var (_, _, pane) = Start(ide);
        pane.Show("command:Flip");
        var tabs = pane.Window.Documents.Tabs.Count;

        pane.ActivateLink("https://example.com");

        Assert.Equal("command:Flip", pane.CurrentPageId);
        Assert.Contains("a site (https://example.com)", pane.MarkdownView.PlainText);
        Assert.DoesNotContain("https://example.com", pane.MarkdownView.LinkTargets);
        Assert.Equal(tabs, pane.Window.Documents.Tabs.Count);
    }

    [AvaloniaFact]
    public void MissingLink_IsPlainText_AndDoesNothing()
    {
        using var ide = new TestIde();
        var (_, _, pane) = Start(ide);
        pane.Show("command:Flip");

        pane.ActivateLink("nowhere.md");
        pane.ActivateLink("command:NoSuchThing");

        Assert.Equal("command:Flip", pane.CurrentPageId);
    }

    [AvaloniaFact]
    public async Task ExampleLink_OpensReadOnlyBuiltInTab()
    {
        using var ide = new TestIde();
        var (window, _, pane) = Start(ide);
        pane.Show("command:Flip");
        Assert.Contains("example:bounce.bb", pane.MarkdownView.LinkTargets);

        pane.ActivateLink("example:bounce.bb");
        for (var i = 0; i < 50 && window.Documents.Active?.Path is null; i++)
        {
            await Task.Delay(10);
            TestIde.Pump();
        }

        var tab = window.Documents.Active!;
        Assert.True(tab.IsBuiltInExample);
        Assert.True(tab.IsReadOnly);
        Assert.Equal("bounce.bb", tab.Title);
    }

    [AvaloniaFact]
    public void BacktickedCommandBecomesLink()
    {
        using var ide = new TestIde();
        var (_, _, pane) = Start(ide);

        pane.Show("command:Flip");

        Assert.Contains("command:Cls", pane.MarkdownView.LinkTargets);
        pane.Show("language/loops");
        // "While" and "Wend" are keywords, not commands: no link for them.
        Assert.DoesNotContain(pane.MarkdownView.LinkTargets, t => t.StartsWith("command:", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void FollowCursor_ShowsCommandWhileTypingArguments()
    {
        using var ide = new TestIde();
        var (window, _, pane) = Start(ide);
        Assert.True(pane.FollowCursor);

        TestIde.Type(window, "Color 1,");

        Assert.Equal("command:Color", pane.CurrentPageId);
        Assert.True(EditorHasFocus(window, window.Documents.Active!));
    }

    /// <summary>A page the user was reading (a tutorial, say) stays in the history: Back returns to it however many
    /// commands follow-the-cursor showed since, each in place of the one before.</summary>
    [AvaloniaFact]
    public void FollowCursor_KeepsThePageTheUserOpened_InTheHistory()
    {
        using var ide = new TestIde();
        var (window, _, pane) = Start(ide);
        pane.Show("tutorials/01-first");

        TestIde.Type(window, "Color 1,");
        Assert.Equal("command:Color", pane.CurrentPageId);
        TestIde.Type(window, "2,3\nFlip ");
        Assert.Equal("command:Flip", pane.CurrentPageId);

        pane.Back();
        Assert.Equal("tutorials/01-first", pane.CurrentPageId);
        pane.Back();
        Assert.Equal("index", pane.CurrentPageId);
        Assert.False(pane.CanGoBack);
    }

    [AvaloniaFact]
    public void FollowCursor_DoesNothingWhileTheSearchBoxHasText()
    {
        using var ide = new TestIde();
        var (window, _, pane) = Start(ide);
        pane.Show("language/loops");
        pane.SearchText = "fl";

        TestIde.Type(window, "Color 1,");

        Assert.Equal("fl", pane.SearchText);
        Assert.True(pane.SearchList.IsVisible);
        Assert.Equal("language/loops", pane.CurrentPageId);
    }

    [AvaloniaFact]
    public void FollowCursor_IsKeptInTheSettings()
    {
        using var ide = new TestIde();
        var settings = Settings.Load(ide.SettingsPath);
        settings.FollowCursor = false;
        var services = HelpFixture.Services(ide);
        var window = ide.Show(new IdeServices
        {
            Settings = settings, SettingsPath = services.SettingsPath, Catalog = services.Catalog, Help = services.Help,
            Examples = services.Examples, Dialogs = services.Dialogs, ExecutablePath = services.ExecutablePath,
            ExecutablePrefixArgs = services.ExecutablePrefixArgs, Launcher = services.Launcher,
        });
        Assert.False(window.HelpPane.FollowCursor);
        Assert.False(window.HelpPane.FollowToggle.IsChecked);

        window.HelpPane.FollowToggle.IsChecked = true;
        Assert.True(settings.FollowCursor);
        window.Close();
        TestIde.Pump();

        Assert.True(Settings.Load(ide.SettingsPath).FollowCursor);
    }

    [AvaloniaFact]
    public void FollowCursor_Off_DoesNotChangePage()
    {
        using var ide = new TestIde();
        var (window, _, pane) = Start(ide);
        var before = pane.CurrentPageId;
        pane.FollowCursor = false;

        TestIde.Type(window, "Color 1,");

        Assert.Equal(before, pane.CurrentPageId);
    }

    [AvaloniaFact]
    public void Search_ListsAndOpens()
    {
        using var ide = new TestIde();
        var (window, _, pane) = Start(ide);

        pane.SearchText = "fl";

        Assert.Contains(pane.SearchHits, h => h.PageId == "command:Flip");
        Assert.True(pane.SearchList.IsVisible);
        Assert.False(pane.MarkdownView.IsVisible);

        var first = pane.SearchHits[0];
        pane.SearchBox.Focus();
        TestIde.Pump();
        TestIde.Press(window, Key.Enter);

        Assert.Equal(first.PageId, pane.CurrentPageId);
        Assert.Equal("", pane.SearchText);
        Assert.Empty(pane.SearchHits);
        Assert.True(pane.MarkdownView.IsVisible);
        Assert.False(pane.SearchList.IsVisible);
    }

    [AvaloniaFact]
    public void Search_ChoosingAHitOpensIt_AndEmptyBoxShowsThePageAgain()
    {
        using var ide = new TestIde();
        var (_, _, pane) = Start(ide);
        pane.Show("language/loops");

        pane.SearchText = "flip";
        var hit = pane.SearchHits.First(h => h.PageId == "command:Flip");
        pane.OpenHit(hit);
        Assert.Equal("command:Flip", pane.CurrentPageId);
        Assert.Equal("", pane.SearchText);

        pane.SearchText = "loops";
        pane.SearchText = "";
        Assert.True(pane.MarkdownView.IsVisible);
        Assert.Equal("command:Flip", pane.CurrentPageId);
    }

    [AvaloniaFact]
    public void RunnableBlock_OpenInNewTab()
    {
        using var ide = new TestIde();
        var (window, _, pane) = Start(ide);
        pane.Show("command:Flip");
        var tabs = window.Documents.Tabs.Count;

        Click(ButtonLabelled(pane, "Open in a new tab"));

        Assert.Equal(tabs + 1, window.Documents.Tabs.Count);
        var tab = window.Documents.Active!;
        Assert.Null(tab.Path);
        Assert.Equal("Graphics 640,480\nFlip", tab.Text);
    }

    [AvaloniaFact]
    public void RunnableBlock_RunRaisesRunRequested()
    {
        using var ide = new TestIde();
        var (_, _, pane) = Start(ide);
        string? requested = null;
        pane.RunRequested += code => requested = code;
        pane.Show("command:Flip");

        Click(ButtonLabelled(pane, "Run"));

        Assert.Equal("Graphics 640,480\nFlip", requested);
    }

    [AvaloniaFact]
    public void PlainCodeBlock_HasNoButtons()
    {
        using var ide = new TestIde();
        ide.WriteFile("help/language/plain.md", "# Plain\n\n```bb\nPrint 1\n```\n");
        var (_, _, pane) = Start(ide);

        pane.Show("language/plain");

        Assert.Contains("Print 1", pane.MarkdownView.PlainText);
        Assert.DoesNotContain(pane.GetVisualDescendants().OfType<AvaloniaButton>(), b => b.Content as string == "Run");
    }

    [AvaloniaFact]
    public void MissingHelpFolder_PaneSaysSo()
    {
        using var ide = new TestIde();
        var (_, _, pane) = Start(ide, services: ide.Services);   // these services have no help folder

        Assert.Equal("Not found", pane.CurrentPage.Title);
        Assert.Contains("Not found", pane.MarkdownView.PlainText);
    }

    [AvaloniaFact]
    public void AboutMenu_ShowsGeneratedPage()
    {
        using var ide = new TestIde();
        var (window, _, pane) = Start(ide);

        window.ShowAbout();

        Assert.Equal("about", pane.CurrentPageId);
        Assert.Contains("Avalonia", pane.MarkdownView.PlainText);
        Assert.All(pane.MarkdownView.LinkTargets, t => Assert.DoesNotContain("http", t));
    }

    [AvaloniaFact]
    public void ContentsMenu_ShowsIndex()
    {
        using var ide = new TestIde();
        var (window, _, pane) = Start(ide);
        pane.Show("command:Flip");
        window.ShowPane(Pane.Help, false);

        window.ShowContents();

        Assert.Equal("index", pane.CurrentPageId);
        Assert.True(window.HelpHost.IsVisible);
    }
}
