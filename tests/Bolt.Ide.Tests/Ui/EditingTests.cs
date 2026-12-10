namespace Bolt.Ide.Tests.Ui;

using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Bolt.Ide.Core;
using Bolt.Ide.Tests.Core;

public class EditingTests
{
    /// <summary>A shown window whose checks run as soon as they are asked for, its active (untitled) tab with
    /// <paramref name="text"/> in it, the caret at the end and the focus in the editor.</summary>
    static (MainWindow Window, DocumentTab Tab) Start(TestIde ide, string text = "")
    {
        var window = ide.Show();
        window.ProgramModel.Debounce = TimeSpan.Zero;
        var tab = window.Documents.Active!;
        tab.Editor.Document.Text = text;
        tab.Editor.TextArea.Caret.Offset = text.Length;
        TestIde.FocusEditor(window);
        return (window, tab);
    }

    static string Bold(DocumentTab tab) => tab.HintText.Substring(tab.HintBoldStart, tab.HintBoldLength);

    [AvaloniaFact]
    public void TypingOffersCommands()
    {
        using var ide = new TestIde();
        var (window, tab) = Start(ide);

        TestIde.Type(window, "Graph");

        Assert.True(tab.IsCompletionOpen);
        Assert.Equal("Graphics", tab.CompletionItems[0].Text);
        Assert.Equal(CompletionKind.Command, tab.CompletionItems[0].Kind);
    }

    [AvaloniaFact]
    public void AcceptInsertsDeclaredCase()
    {
        using var ide = new TestIde();
        var (window, tab) = Start(ide);

        TestIde.Type(window, "graph");
        TestIde.Press(window, Key.Tab);

        Assert.Equal("Graphics", tab.Text);
        Assert.False(tab.IsCompletionOpen);

        // Enter accepts too, and inserts no line break of its own.
        TestIde.Press(window, Key.End);
        TestIde.Type(window, " 640,480\n");
        TestIde.Type(window, "pri");
        Assert.True(tab.IsCompletionOpen);
        TestIde.Press(window, Key.Enter);
        Assert.Equal(2, tab.Editor.Document.LineCount);
        Assert.Equal("Print", tab.Editor.Document.GetText(tab.Editor.Document.GetLineByNumber(2)));
        Assert.False(tab.IsCompletionOpen);
    }

    [AvaloniaFact]
    public void EscClosesCompletion()
    {
        using var ide = new TestIde();
        var (window, tab) = Start(ide);

        TestIde.Type(window, "Gra");
        Assert.True(tab.IsCompletionOpen);
        TestIde.Press(window, Key.Escape);

        Assert.False(tab.IsCompletionOpen);
        Assert.Equal("Gra", tab.Text);
    }

    [AvaloniaFact]
    public void NoCompletionInsideString()
    {
        using var ide = new TestIde();
        var (window, tab) = Start(ide);

        TestIde.Type(window, "Print \"Gra");
        Assert.False(tab.IsCompletionOpen);

        TestIde.Type(window, "\"\n; Gra");
        Assert.False(tab.IsCompletionOpen);
    }

    [AvaloniaFact]
    public void CtrlSpace_OnEmptyLine_Opens()
    {
        using var ide = new TestIde();
        var (window, tab) = Start(ide);

        TestIde.Press(window, Key.Space, RawInputModifiers.Control);

        Assert.True(tab.IsCompletionOpen);
        Assert.NotEmpty(tab.CompletionItems);
        Assert.Equal("", tab.Text);
    }

    [AvaloniaFact]
    public void UpAndDownMoveTheSelection()
    {
        using var ide = new TestIde();
        var (window, tab) = Start(ide);

        TestIde.Type(window, "Graph");
        var second = tab.CompletionItems[1].Text;
        TestIde.Press(window, Key.Down);
        TestIde.Press(window, Key.Tab);

        Assert.Equal(second, tab.Text);
    }

    [AvaloniaFact]
    public void HintFollowsParameters()
    {
        using var ide = new TestIde();
        var (window, tab) = Start(ide);

        TestIde.Type(window, "Color ");
        Assert.True(tab.IsHintOpen);
        Assert.Equal("Color red,green,blue", tab.HintText);
        Assert.Equal("red", Bold(tab));
        Assert.Equal("Color", tab.CurrentCall?.Name);

        TestIde.Type(window, "255,");
        Assert.True(tab.IsHintOpen);
        Assert.Equal("green", Bold(tab));
    }

    [AvaloniaFact]
    public void HintClosesAfterStatement()
    {
        using var ide = new TestIde();
        var (window, tab) = Start(ide);

        TestIde.Type(window, "Color 255,");
        Assert.True(tab.IsHintOpen);
        TestIde.Press(window, Key.Enter);

        Assert.False(tab.IsHintOpen);
        Assert.Null(tab.CurrentCall);
    }

    [AvaloniaFact]
    public void EscHidesHint_UntilTheNextCall()
    {
        using var ide = new TestIde();
        var (window, tab) = Start(ide);

        TestIde.Type(window, "Color 1");
        Assert.True(tab.IsHintOpen);
        TestIde.Press(window, Key.Escape);
        Assert.False(tab.IsHintOpen);
        Assert.NotNull(tab.CurrentCall);

        TestIde.Type(window, ",2");
        Assert.False(tab.IsHintOpen);

        TestIde.Type(window, ": Color ");
        Assert.True(tab.IsHintOpen);
        Assert.Equal("red", Bold(tab));
    }

    [AvaloniaFact]
    public void StatusLineShowsSignature()
    {
        using var ide = new TestIde();
        var (window, _) = Start(ide);

        TestIde.Type(window, "Color ");

        Assert.Equal("Color red,green,blue", window.StatusMessage.Text);
    }

    [AvaloniaFact]
    public void WordAtCaret_IsTheWordAroundTheCaret()
    {
        using var ide = new TestIde();
        var (_, tab) = Start(ide, "Print my_var2 + 1");

        tab.Editor.TextArea.Caret.Offset = "Print my_".Length;
        Assert.Equal("my_var2", tab.WordAtCaret());

        tab.Editor.TextArea.Caret.Offset = "Print my_var2 ".Length;
        Assert.Equal("", tab.WordAtCaret());
    }

    [AvaloniaFact]
    public async Task ErrorUnderline_AppearsAndGoes()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "While\n");
        var window = ide.Show();
        window.ProgramModel.Debounce = TimeSpan.Zero;
        var tab = (await window.Documents.Open(path))!;

        await window.ProgramModel.CheckNow(tab);

        var error = Assert.Single(tab.ShownDiagnostics);
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.Equal($"prog.bb({error.Line},{error.Column}): {error.Text}", window.StatusMessage.Text);
        Assert.Single(tab.Editor.TextArea.TextView.BackgroundRenderers.OfType<ErrorMarkers>());

        tab.Editor.Document.Text = "Print 1";
        await window.ProgramModel.CheckNow(tab);

        Assert.Empty(tab.ShownDiagnostics);
        Assert.Equal("", window.StatusMessage.Text);
    }

    [AvaloniaFact]
    public async Task NotImplementedIsMarked()
    {
        using var ide = new TestIde();
        var (window, tab) = Start(ide, "OpenMovie \"x\"\n");

        await window.ProgramModel.CheckNow(tab);

        var mark = Assert.Single(tab.ShownDiagnostics);
        Assert.Equal(DiagnosticSeverity.NotImplemented, mark.Severity);
        Assert.Equal(1, mark.Line);
    }

    [AvaloniaFact]
    public async Task StaleCheckIsDropped()
    {
        using var ide = new TestIde();
        var window = ide.Show();
        var model = window.ProgramModel;
        model.Debounce = TimeSpan.FromHours(1);    // only the check this test starts runs
        using var started = new ManualResetEventSlim();
        using var gate = new ManualResetEventSlim();
        // Not cancellable: a stale result must be dropped for being stale, not come back empty.
        model.Checker = (main, read, _) =>
        {
            started.Set();
            gate.Wait(TimeSpan.FromSeconds(30));
            return CompileCheck.Check(main, read, CancellationToken.None);
        };
        var tab = window.Documents.Active!;
        tab.Editor.Document.Text = "While\n";

        var check = model.CheckNow(tab);
        Assert.True(started.Wait(TimeSpan.FromSeconds(30)));    // the check is under way before the text changes
        tab.Editor.Document.Text = "Print 1\n";
        gate.Set();
        await check;

        Assert.Empty(tab.ShownDiagnostics);
        Assert.Empty(model.DiagnosticsOf(tab));
    }

    [AvaloniaFact]
    public async Task IncludeOnlyTab_UsesItsMainFile()
    {
        using var ide = new TestIde();
        var island = Path.Combine(ScannerTests.RepoRoot(), "samples", "blitz", "island");
        var window = ide.Show();
        window.ProgramModel.Debounce = TimeSpan.Zero;
        var tab = (await window.Documents.Open(Path.Combine(island, "world.bb")))!;

        Assert.Equal(Path.Combine(island, "island.bb"), window.ProgramModel.MainFileOf(tab), ignoreCase: true);
        await window.ProgramModel.CheckNow(tab);

        Assert.DoesNotContain(window.ProgramModel.DiagnosticsOf(tab), d => d.Severity == DiagnosticSeverity.Error);
        Assert.DoesNotContain(tab.ShownDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>Closing an include that is not the active tab checks the program again: the include is read from the
    /// disk now, not from the tab's discarded text.</summary>
    [AvaloniaFact]
    public async Task ClosingAnotherTab_ChecksTheActiveProgramAgain()
    {
        using var ide = new TestIde();
        var main = ide.WriteFile("main.bb", "Include \"inc.bb\"\r\nPrint 1\r\n");
        var inc = ide.WriteFile("inc.bb", "Print 2\r\n");
        var window = ide.Show();
        var model = window.ProgramModel;
        model.Debounce = TimeSpan.Zero;
        var mainTab = (await window.Documents.Open(main))!;
        var incTab = (await window.Documents.Open(inc))!;
        window.Documents.Active = mainTab;
        incTab.Editor.Document.Text = "While\r\n";   // an error in the open tab only
        bool HasError() => model.DiagnosticsOf(mainTab).Any(d => d.Severity == DiagnosticSeverity.Error);
        await Until(HasError);
        Assert.True(HasError());

        ide.Dialogs.SaveChangesAnswers.Enqueue(SaveChoice.Discard);
        Assert.True(await window.Documents.Close(incTab));
        Assert.Same(mainTab, window.Documents.Active);
        await Until(() => !HasError());

        Assert.False(HasError());
    }

    static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 500 && !condition(); i++)
        {
            await Task.Delay(10);
            TestIde.Pump();
        }
    }

    [AvaloniaFact]
    public void Highlighter_ColoursKeywordsAndCommands()
    {
        using var ide = new TestIde();
        var bolt = CommandCatalog.Default.All.First(c => c.Origin == CommandOrigin.Bolt && c.Implemented).Name;
        var (_, tab) = Start(ide, $"While x\nPrint x\n{bolt} x\nShowMe x\n\nFunction ShowMe(a)\nEnd Function\n");

        var keyword = ColourAt(tab, 1, 0);
        var command = ColourAt(tab, 2, 0);
        var boltCommand = ColourAt(tab, 3, 0);
        var function = ColourAt(tab, 4, 0);
        var plain = ColourAt(tab, 1, "While ".Length);

        Assert.NotEqual(keyword, command);
        Assert.NotEqual(keyword, plain);
        Assert.NotEqual(command, plain);
        Assert.NotEqual(boltCommand, command);
        Assert.NotEqual(boltCommand, plain);
        Assert.NotEqual(function, plain);
        Assert.NotEqual(function, command);
    }

    [AvaloniaTheory]
    [InlineData("Pri", " 1", "Pri 1")]
    [InlineData("x", " = 1", "x = 1")]
    [InlineData("Pri", "(", "Pri(")]
    [InlineData("gra", ",", "gra,")]
    [InlineData("Gra", ".", "Gra.")]
    [InlineData("Gra", ":", "Gra:")]
    public void TypingPunctuation_NeverInsertsTheSelectedItem(string word, string then, string expected)
    {
        using var ide = new TestIde();
        var (window, tab) = Start(ide);

        TestIde.Type(window, word);
        Assert.True(tab.IsCompletionOpen);
        TestIde.Type(window, then);

        Assert.Equal(expected, tab.Text);
    }

    [AvaloniaFact]
    public void Enter_OnAWordThatIsAnItem_ReCasesIt()
    {
        using var ide = new TestIde();
        var (window, tab) = Start(ide);

        TestIde.Type(window, "print");
        Assert.True(tab.IsCompletionOpen);
        TestIde.Press(window, Key.Enter);

        Assert.Equal("Print", tab.Text);
    }

    [AvaloniaFact]
    public void ColumnZero_UnderlinesTheWholeLine_NotItsFirstWord()
    {
        var document = new AvaloniaEdit.Document.TextDocument("Print 1\n  Graphics 640,480  \n");

        Assert.Equal((0, "Print 1".Length), ErrorMarkers.SegmentOf(document, new Diagnostic(DiagnosticSeverity.Error, "a.bb", 1, 0, "x")));
        var second = ErrorMarkers.SegmentOf(document, new Diagnostic(DiagnosticSeverity.Error, "a.bb", 2, 0, "x"));
        Assert.Equal("Graphics 640,480", document.GetText(second.Offset, second.Length));
        var word = ErrorMarkers.SegmentOf(document, new Diagnostic(DiagnosticSeverity.Error, "a.bb", 2, 3, "x"));
        Assert.Equal("Graphics", document.GetText(word.Offset, word.Length));
    }

    [AvaloniaFact]
    public async Task MarginMarks_FollowShownDiagnostics()
    {
        using var ide = new TestIde();
        var (window, tab) = Start(ide, "Print 1\nOpenMovie \"x\"\nPrint 2\nOpenMovie \"y\"\n");

        await window.ProgramModel.CheckNow(tab);
        Assert.Equal(2, tab.ShownDiagnostics.Count);
        Assert.Equal([2, 4], tab.MarkedLines);
        Assert.Single(tab.Editor.TextArea.LeftMargins.OfType<ErrorMargin>());

        tab.Editor.Document.Text = "Print 1\nWhile\n";
        await window.ProgramModel.CheckNow(tab);
        var error = Assert.Single(tab.ShownDiagnostics);
        Assert.Equal([error.Line], tab.MarkedLines);

        tab.Editor.Document.Text = "Print 1\n";
        await window.ProgramModel.CheckNow(tab);
        Assert.Empty(tab.MarkedLines);
    }

    [AvaloniaFact]
    public async Task CheckerFailure_BecomesAnError()
    {
        using var ide = new TestIde();
        var (window, tab) = Start(ide, "Print 1\n");
        var model = window.ProgramModel;
        model.Checker = (_, _, _) => throw new InvalidOperationException("boom");

        await model.CheckNow(tab);

        var error = Assert.Single(model.DiagnosticsOf(tab));
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.Equal(model.MainFileOf(tab), error.File);
        Assert.Equal((1, 0), (error.Line, error.Column));
        Assert.Equal("Internal error while checking: InvalidOperationException: boom", error.Text);
        Assert.Single(tab.ShownDiagnostics);
    }

    [AvaloniaFact]
    public async Task SubscriberFailure_GoesToTheStatusLine()
    {
        using var ide = new TestIde();
        var window = ide.Show();
        var model = window.ProgramModel;
        model.Debounce = TimeSpan.FromHours(1);    // only the check this test starts runs
        var tab = window.Documents.Active!;
        tab.Editor.Document.Text = "Print 1\n";
        var after = 0;
        model.DiagnosticsChanged += _ => throw new InvalidOperationException("bad subscriber");
        model.DiagnosticsChanged += _ => after++;

        await model.CheckNow(tab);

        Assert.Equal("Internal error while checking: InvalidOperationException: bad subscriber", window.StatusMessage.Text);
        Assert.Equal(1, after);
    }

    [AvaloniaFact]
    public async Task Stop_WhileACheckRuns_ChangesNothing()
    {
        using var ide = new TestIde();
        var window = ide.Show();
        var model = window.ProgramModel;
        model.Debounce = TimeSpan.FromHours(1);
        using var started = new ManualResetEventSlim();
        using var gate = new ManualResetEventSlim();
        model.Checker = (main, read, _) =>
        {
            started.Set();
            gate.Wait(TimeSpan.FromSeconds(30));
            return CompileCheck.Check(main, read, CancellationToken.None);
        };
        var tab = window.Documents.Active!;
        tab.Editor.Document.Text = "While\n";
        var raised = 0;
        model.DiagnosticsChanged += _ => raised++;

        var check = model.CheckNow(tab);
        Assert.True(started.Wait(TimeSpan.FromSeconds(30)));
        model.Stop();
        gate.Set();
        await check;

        Assert.Equal(0, raised);
        Assert.Empty(model.DiagnosticsOf(tab));
        Assert.Empty(tab.ShownDiagnostics);
    }

    /// <summary>The foreground colour the editor draws at a column (0-based) of a line (1-based).</summary>
    static Color? ColourAt(DocumentTab tab, int line, int column)
    {
        var textView = tab.Editor.TextArea.TextView;
        var visualLine = textView.GetOrConstructVisualLine(tab.Editor.Document.GetLineByNumber(line));
        var element = visualLine.Elements.First(e => e.RelativeTextOffset <= column && column < e.RelativeTextOffset + e.DocumentLength);
        return (element.TextRunProperties.ForegroundBrush as ISolidColorBrush)?.Color;
    }
}
