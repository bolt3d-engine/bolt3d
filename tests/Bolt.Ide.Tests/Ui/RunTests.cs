namespace Bolt.Ide.Tests.Ui;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Bolt.Ide.Core;

/// <summary>A scripted stand-in for a program: raises its lines on a pool thread, then ends as told (or when stopped).</summary>
sealed class FakeRun : IRun
{
    public List<(string Text, bool IsError)> Script { get; init; } = [];
    public RunEnd End { get; init; } = RunEnd.Ended;

    /// <summary>When set, the run stays running until this is completed or <see cref="Stop"/> is called.</summary>
    public TaskCompletionSource? Hold { get; init; }
    public string File { get; init; } = "";
    public RunSettings Settings { get; init; } = new(false, false);

    /// <summary>For an export: the folder and the words after the executable.</summary>
    public string Folder { get; init; } = "";
    public IReadOnlyList<string> Arguments { get; init; } = [];
    public volatile bool StopCalled;
    public volatile bool Started;
    public bool Disposed;

    public event Action<string, bool>? Line;
    public bool IsRunning => Started && !ended;
    volatile bool ended;

    public Task<RunEnd> Start()
    {
        Started = true;
        return Task.Run(async () =>
        {
            foreach (var (text, isError) in Script)
                Line?.Invoke(text, isError);
            if (Hold is not null)
                await Hold.Task;
            ended = true;
            return StopCalled ? RunEnd.Stopped : End;
        });
    }

    public void Stop()
    {
        StopCalled = true;
        Hold?.TrySetResult();
    }

    /// <summary>A line raised by hand, as a reader thread would, whenever the test says.</summary>
    public void Emit(string text, bool isError = false) => Line?.Invoke(text, isError);

    public void Dispose() => Disposed = true;
}

sealed class FakeLauncher : IProgramLauncher
{
    public Func<string, FakeRun>? Make { get; set; }
    public List<FakeRun> Runs { get; } = [];

    public IRun Create(string file, RunSettings settings)
    {
        var template = Make?.Invoke(file) ?? new FakeRun();   // a Make that throws is a launcher that fails
        var run = new FakeRun { Script = template.Script, End = template.End, Hold = template.Hold, File = file, Settings = settings };
        Runs.Add(run);
        return run;
    }

    public Func<IReadOnlyList<string>, FakeRun>? MakeExport { get; set; }

    public IRun CreateExport(string folder, IReadOnlyList<string> arguments)
    {
        var template = MakeExport?.Invoke(arguments) ?? new FakeRun();
        var run = new FakeRun { Script = template.Script, End = template.End, Hold = template.Hold, Folder = folder, Arguments = arguments };
        Runs.Add(run);
        return run;
    }
}

public class RunTests
{
    static (MainWindow Window, FakeLauncher Launcher) Open(TestIde ide, Func<string, FakeRun>? make = null, string? examplesFolder = null, string? helpFolder = null)
    {
        var launcher = new FakeLauncher { Make = make };
        var window = ide.Show(ide.NewServices(Settings.Load(ide.SettingsPath), launcher: launcher, examplesFolder: examplesFolder, helpFolder: helpFolder));
        return (window, launcher);
    }

    [AvaloniaFact]
    public async Task RunSavesModifiedTabFirst()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print 1\r\n");
        var (window, launcher) = Open(ide);
        var tab = (await window.Documents.Open(path))!;
        tab.Editor.Document.Insert(0, "; changed\r\n");
        Assert.True(tab.IsModified);

        var end = await window.Runner.RunActive();

        Assert.Equal(RunEnd.Ended, end);
        Assert.Equal("; changed\r\nPrint 1\r\n", ide.ReadFile("prog.bb"));
        Assert.False(tab.IsModified);
        Assert.Equal(path, Assert.Single(launcher.Runs).File);
    }

    [AvaloniaFact]
    public async Task FailedSave_RunsNothing()
    {
        using var ide = new TestIde();
        var (window, launcher) = Open(ide);
        var path = ide.WriteFile("locked.bb", "x");
        var saved = (await window.Documents.Open(path))!;
        saved.Editor.Document.Insert(0, "y");
        File.SetAttributes(path, FileAttributes.ReadOnly);
        try
        {
            var end = await window.Runner.RunActive();
            Assert.Null(end);
            Assert.Empty(launcher.Runs);
            Assert.Single(ide.Dialogs.Messages);
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }
    }

    [AvaloniaFact]
    public async Task UntitledTab_RunsFromScratchFolder_AndStaysUntitled()
    {
        using var ide = new TestIde();
        var (window, launcher) = Open(ide);
        var tab = window.Documents.Active!;
        tab.Editor.Document.Text = "Print \"é\"\r\n";

        var end = await window.Runner.RunActive();

        Assert.Equal(RunEnd.Ended, end);
        var run = Assert.Single(launcher.Runs);
        Assert.Equal(Path.Combine(window.Runner.ScratchFolder, "untitled-1.bb"), run.File);
        Assert.Equal("Print \"é\"\r\n", System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(run.File)));
        Assert.Null(tab.Path);
        Assert.Equal("untitled-1.bb", tab.Title);
        Assert.Empty(ide.Dialogs.SaveSuggestions);
        Assert.Equal(Path.Combine(Path.GetTempPath(), "Bolt", "ide-scratch"), window.Runner.ScratchFolder);
    }

    [AvaloniaFact]
    public async Task BuiltInExample_RunsFromItsOwnPath()
    {
        using var ide = new TestIde();
        var path = Path.GetFullPath(ide.WriteFile("examples/hello.bb", "Print 1\r\n"));
        var (window, launcher) = Open(ide);
        await window.Documents.Open(path, builtInExample: true);

        await window.Runner.RunActive();

        Assert.Equal(path, Assert.Single(launcher.Runs).File);
    }

    [AvaloniaFact]
    public async Task RunText_WritesTheScratchFile_AndRunsIt()
    {
        using var ide = new TestIde();
        var (window, launcher) = Open(ide);

        var end = await window.Runner.RunText("Print \"hi\"\nPrint 2");

        Assert.Equal(RunEnd.Ended, end);
        var run = Assert.Single(launcher.Runs);
        Assert.Equal(Path.Combine(window.Runner.ScratchFolder, "help", "help-example.bb"), run.File);
        Assert.Equal("Print \"hi\"\nPrint 2", System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(run.File)).Replace("\r\n", "\n").TrimEnd('\n'));
    }

    /// <summary>A help page's code loads <c>../media/…</c> and <c>../sprites/…</c>: the help's own media and sprites
    /// folders are copied, with their subfolders, beside the folder the code runs from, when missing or older.</summary>
    [AvaloniaFact]
    public async Task RunText_CopiesTheHelpsMediaAndSprites_BesideTheFolderItRunsFrom()
    {
        using var ide = new TestIde();
        var checker = ide.WriteFile("docs/media/checker.png", "png 1");
        ide.WriteFile("docs/media/sounds/click.ogg", "ogg");
        ide.WriteFile("docs/sprites/orb.bmp", "bmp");
        var (window, launcher) = Open(ide, helpFolder: Path.Combine(ide.Folder, "docs"));
        var scratch = Path.Combine(ide.Folder, "scratch");
        window.Runner.ScratchFolder = scratch;

        await window.Runner.RunText("Print 1");

        Assert.Equal(Path.Combine(scratch, "help", "help-example.bb"), launcher.Runs[0].File);
        var copied = Path.Combine(scratch, "media", "checker.png");
        Assert.Equal("png 1", File.ReadAllText(copied));
        Assert.Equal("ogg", File.ReadAllText(Path.Combine(scratch, "media", "sounds", "click.ogg")));
        Assert.Equal("bmp", File.ReadAllText(Path.Combine(scratch, "sprites", "orb.bmp")));

        // A newer file of the help is copied again; a copy newer than its source is left alone.
        File.WriteAllText(checker, "png 2");
        File.SetLastWriteTimeUtc(checker, DateTime.UtcNow.AddMinutes(1));
        await window.Runner.RunText("Print 2");
        Assert.Equal("png 2", File.ReadAllText(copied));
        File.WriteAllText(copied, "edited");
        File.SetLastWriteTimeUtc(copied, DateTime.UtcNow.AddMinutes(2));
        await window.Runner.RunText("Print 3");
        Assert.Equal("edited", File.ReadAllText(copied));
        Assert.Equal(3, launcher.Runs.Count);
    }

    /// <summary>A tutorial's page ends with its program, which loads <c>media/…</c> beside itself: the example's own
    /// media folder is copied beside the code.</summary>
    [AvaloniaFact]
    public async Task RunText_OfAnExamplesPage_CopiesThatExamplesMedia()
    {
        using var ide = new TestIde();
        var program = ide.WriteFile("examples/cube/main.bb", "Print 1");
        ide.WriteFile("examples/cube/media/checker/checker.png", "png");
        var (window, launcher) = Open(ide, examplesFolder: Path.Combine(ide.Folder, "examples"));
        var scratch = Path.Combine(ide.Folder, "scratch");
        window.Runner.ScratchFolder = scratch;

        await window.Runner.RunText("Print 1", program);

        Assert.Single(launcher.Runs);
        Assert.Equal("png", File.ReadAllText(Path.Combine(scratch, "help", "media", "checker", "checker.png")));
    }

    [AvaloniaFact]
    public async Task RunText_WithNoHelpFolder_StillRuns()
    {
        using var ide = new TestIde();
        var (window, launcher) = Open(ide, helpFolder: Path.Combine(ide.Folder, "no-such-folder"));
        window.Runner.ScratchFolder = Path.Combine(ide.Folder, "scratch");

        Assert.Equal(RunEnd.Ended, await window.Runner.RunText("Print 1"));
        Assert.Single(launcher.Runs);
        Assert.False(Directory.Exists(Path.Combine(ide.Folder, "scratch", "media")));
    }

    /// <summary>An error link into the copy of a help page's code opens it read-only: the next Run overwrites it.</summary>
    [AvaloniaFact]
    public async Task ErrorInAHelpPagesCode_OpensItsCopyReadOnly()
    {
        using var ide = new TestIde();
        var (window, _) = Open(ide, file => new FakeRun
        {
            End = RunEnd.RuntimeError,
            Script = [($"{file}(2,1): Something went wrong", true)],
        });
        window.Runner.ScratchFolder = Path.Combine(ide.Folder, "scratch");

        await window.Runner.RunText("Print 1\nPrint 2");
        await Until(() => window.Documents.Active?.Path is not null);

        var tab = window.Documents.Active!;
        Assert.Equal(Path.Combine(window.Runner.HelpScratchFolder, "help-example.bb"), tab.Path);
        Assert.True(tab.IsReadOnly);
        Assert.False(tab.IsBuiltInExample);
        Assert.False(tab.ExampleBar.IsVisible);
        Assert.Equal(2, tab.Editor.TextArea.Caret.Line);
        Assert.False(await window.Documents.Save(tab));
        Assert.Equal("This file is open read-only.", window.StatusMessage.Text);
    }

    /// <summary>The compiler reads a program's files from disk: F5 saves every modified tab of the program it runs (and
    /// no other).</summary>
    [AvaloniaFact]
    public async Task Run_SavesTheModifiedTabsOfTheSameProgram()
    {
        using var ide = new TestIde();
        var main = ide.WriteFile("main.bb", "Include \"inc.bb\"\r\nPrint 1\r\n");
        var inc = ide.WriteFile("inc.bb", "Print 2\r\n");
        var other = ide.WriteFile("other.bb", "Print 3\r\n");
        var (window, launcher) = Open(ide);
        var mainTab = (await window.Documents.Open(main))!;
        var incTab = (await window.Documents.Open(inc))!;
        var otherTab = (await window.Documents.Open(other))!;
        incTab.Editor.Document.Insert(0, "; inc\r\n");
        otherTab.Editor.Document.Insert(0, "; other\r\n");
        window.Documents.Active = mainTab;

        Assert.Equal(RunEnd.Ended, await window.Runner.RunActive());

        Assert.Equal(main, Assert.Single(launcher.Runs).File);
        Assert.Equal("; inc\r\nPrint 2\r\n", ide.ReadFile("inc.bb"));
        Assert.False(incTab.IsModified);
        Assert.Equal("Print 3\r\n", ide.ReadFile("other.bb"));
        Assert.True(otherTab.IsModified);
    }

    [AvaloniaFact]
    public async Task Run_IncludeThatFailsToSave_RunsNothing()
    {
        using var ide = new TestIde();
        var main = ide.WriteFile("main.bb", "Include \"inc.bb\"\r\nPrint 1\r\n");
        var inc = ide.WriteFile("inc.bb", "Print 2\r\n");
        var (window, launcher) = Open(ide);
        var mainTab = (await window.Documents.Open(main))!;
        var incTab = (await window.Documents.Open(inc))!;
        incTab.Editor.Document.Insert(0, ";");
        window.Documents.Active = mainTab;
        var saved = new List<DocumentTab>();
        window.Runner.SaveTab = tab => { saved.Add(tab); return Task.FromResult(false); };

        Assert.Null(await window.Runner.RunActive());

        Assert.Equal([incTab], saved);
        Assert.Empty(launcher.Runs);
        Assert.False(window.Runner.IsRunning);
    }

    [AvaloniaFact]
    public async Task WhileRunning_RunDisabled_StopEnabled()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print 1\r\n");
        var hold = new TaskCompletionSource();
        var (window, launcher) = Open(ide, _ => new FakeRun { Hold = hold });
        await window.Documents.Open(path);
        TestIde.Pump();
        Assert.True(window.RunButton.IsEnabled);
        Assert.False(window.StopButton.IsEnabled);

        var running = window.Runner.RunActive();

        Assert.True(window.Runner.IsRunning);
        Assert.False(window.RunButton.IsEnabled);
        Assert.False(window.RunMenuItem.IsEnabled);
        Assert.True(window.StopButton.IsEnabled);
        Assert.True(window.StopMenuItem.IsEnabled);
        Assert.Equal("Running prog.bb…", window.StatusMessage.Text);
        Assert.Null(await window.Runner.RunActive());   // one program at a time
        Assert.Single(launcher.Runs);

        window.Runner.Stop();
        Assert.Equal(RunEnd.Stopped, await running);

        Assert.False(window.Runner.IsRunning);
        Assert.True(window.RunButton.IsEnabled);
        Assert.False(window.StopButton.IsEnabled);
        Assert.Equal("Stopped.", window.OutputPane.Lines[^1].Text);
        Assert.True(launcher.Runs[0].Disposed);
    }

    [AvaloniaFact]
    public async Task F5_And_ShiftF5_RunAndStop()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print 1\r\n");
        var hold = new TaskCompletionSource();
        var (window, launcher) = Open(ide, _ => new FakeRun { Hold = hold });
        await window.Documents.Open(path);
        TestIde.FocusEditor(window);

        TestIde.Press(window, Avalonia.Input.Key.F5);
        Assert.True(window.Runner.IsRunning);
        TestIde.Press(window, Avalonia.Input.Key.F5, Avalonia.Input.RawInputModifiers.Shift);
        Assert.True(launcher.Runs[0].StopCalled);
        for (var i = 0; i < 200 && window.Runner.IsRunning; i++)
        {
            await Task.Delay(10);
            TestIde.Pump();
        }
        Assert.False(window.Runner.IsRunning);
    }

    [AvaloniaFact]
    public async Task OutputShowsLines_ErrorsMarked_EndLineLast()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print 1\r\n");
        var (window, _) = Open(ide, _ => new FakeRun { Script = [("one", false), ("two", true), ("three", false)] });
        await window.Documents.Open(path);

        await window.Runner.RunActive();

        Assert.Equal<(string, bool)[]>([("one", false), ("two", true), ("three", false), ("Program ended.", false)], window.OutputPane.Lines.ToArray());
    }

    [AvaloniaTheory]
    [InlineData(RunEnd.Ended, "Program ended.")]
    [InlineData(RunEnd.CompileError, "Compile error.")]
    [InlineData(RunEnd.RuntimeError, "Runtime error.")]
    [InlineData(RunEnd.Stopped, "Stopped.")]
    [InlineData(RunEnd.Failed, "Could not run the program.")]
    public async Task EndLine_SaysHowTheProgramEnded(RunEnd end, string expected)
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print 1\r\n");
        var (window, _) = Open(ide, _ => new FakeRun { End = end });
        await window.Documents.Open(path);

        Assert.Equal(end, await window.Runner.RunActive());

        Assert.Equal(expected, window.OutputPane.Lines[^1].Text);
    }

    [AvaloniaFact]
    public async Task PaneIsClearedAtTheStartOfEachRun()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print 1\r\n");
        var (window, _) = Open(ide, _ => new FakeRun { Script = [("once", false)] });
        await window.Documents.Open(path);

        await window.Runner.RunActive();
        await window.Runner.RunActive();

        Assert.Equal(["once", "Program ended."], window.OutputPane.Lines.Select(l => l.Text));
    }

    [AvaloniaFact]
    public async Task LinesAppearWhileTheProgramRuns()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print 1\r\n");
        var hold = new TaskCompletionSource();
        var (window, _) = Open(ide, _ => new FakeRun { Script = [("early", false)], Hold = hold });
        await window.Documents.Open(path);

        var running = window.Runner.RunActive();
        for (var i = 0; i < 300 && window.OutputPane.Lines.Count == 0; i++)
        {
            await Task.Delay(10);
            TestIde.Pump();
        }

        Assert.Equal("early", Assert.Single(window.OutputPane.Lines).Text);
        window.Runner.Stop();
        await running;
    }

    [AvaloniaFact]
    public async Task CompileErrorLine_IsClickable_AndFirstErrorIsJumpedTo()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print 1\r\nPrnt 2\r\nPrint 3\r\n");
        var other = ide.WriteFile("other.bb", "Print 9\r\n");
        var (window, _) = Open(ide, file => new FakeRun
        {
            End = RunEnd.CompileError,
            Script = [($"{file}(2,1): Expected a statement", true), ($"{file}(3,1): Second problem", true)],
        });
        var tab = (await window.Documents.Open(path))!;
        await window.Documents.Open(other);   // another tab is active, but F5 runs the active one: switch back
        window.Documents.Active = tab;

        await window.Runner.RunActive();
        TestIde.Pump();

        Assert.Same(tab, window.Documents.Active);
        Assert.Equal(2, tab.Editor.TextArea.Caret.Line);
        Assert.NotNull(window.OutputPane.LinkAt(0));
        Assert.Equal(new SourceLink(path, 2, 1), window.OutputPane.LinkAt(0));
        Assert.Null(window.OutputPane.LinkAt(2));   // the end line is plain text

        // A click on a line goes there, in any tab.
        window.Documents.Active = (await window.Documents.Open(other))!;
        window.OutputPane.ActivateLine(1);
        for (var i = 0; i < 100 && window.Documents.Active != tab; i++)
        {
            await Task.Delay(10);
            TestIde.Pump();
        }
        Assert.Same(tab, window.Documents.Active);
        Assert.Equal(3, tab.Editor.TextArea.Caret.Line);
    }

    [AvaloniaFact]
    public async Task ErrorLineNamingNoExistingFile_IsPlainText_AndNothingIsJumpedTo()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print 1\r\n");
        var (window, _) = Open(ide, _ => new FakeRun
        {
            End = RunEnd.RuntimeError,
            Script = [("nosuchfile.bb(4,2): Something", true)],
        });
        var tab = (await window.Documents.Open(path))!;

        await window.Runner.RunActive();
        TestIde.Pump();

        Assert.Null(window.OutputPane.LinkAt(0));
        Assert.Equal([tab], window.Documents.Tabs);
        Assert.Equal(1, tab.Editor.TextArea.Caret.Line);
    }

    [AvaloniaFact]
    public async Task ErrorInAnUntitledTab_JumpsToThatTab()
    {
        using var ide = new TestIde();
        var (window, _) = Open(ide, file => new FakeRun
        {
            End = RunEnd.CompileError,
            Script = [($"{file}(2,1): Expected a statement", true)],
        });
        var tab = window.Documents.Active!;
        tab.Editor.Document.Text = "Print 1\r\nPrnt 2\r\n";

        await window.Runner.RunActive();
        TestIde.Pump();

        Assert.Equal([tab], window.Documents.Tabs);   // no second tab for the scratch file
        Assert.Equal(2, tab.Editor.TextArea.Caret.Line);
    }

    [AvaloniaFact]
    public async Task FloodIsBounded()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print 1\r\n");
        var script = Enumerable.Range(0, 100_000).Select(i => ($"line {i}", false)).ToList();
        var (window, _) = Open(ide, _ => new FakeRun { Script = script });
        await window.Documents.Open(path);

        await window.Runner.RunActive();

        var lines = window.OutputPane.Lines;
        Assert.True(lines.Count <= 5001, $"{lines.Count} lines");
        Assert.Equal("… 95001 earlier lines not shown", lines[0].Text);
        Assert.Equal("line 99999", lines[^2].Text);
        Assert.Equal("Program ended.", lines[^1].Text);
    }

    [AvaloniaFact]
    public async Task ClosingWindow_StopsTheProgram()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print 1\r\n");
        var (window, launcher) = Open(ide, _ => new FakeRun { Hold = new TaskCompletionSource() });
        await window.Documents.Open(path);
        var running = window.Runner.RunActive();
        Assert.True(window.Runner.IsRunning);

        window.Close();
        for (var i = 0; i < 100 && !launcher.Runs[0].StopCalled; i++)
        {
            await Task.Delay(10);
            TestIde.Pump();
        }

        Assert.True(launcher.Runs[0].StopCalled);
        Assert.Equal(RunEnd.Stopped, await running);
    }

    [AvaloniaFact]
    public async Task CancelledClose_LeavesTheProgramRunning()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print 1\r\n");
        var hold = new TaskCompletionSource();
        var (window, launcher) = Open(ide, _ => new FakeRun { Hold = hold });
        var tab = (await window.Documents.Open(path))!;
        tab.Editor.Document.Insert(0, ";");
        var running = window.Runner.RunActive();   // saves, then runs
        for (var i = 0; i < 100 && !window.Runner.IsRunning; i++)
            TestIde.Pump();
        await Task.Delay(50);
        tab.Editor.Document.Insert(0, ";");
        ide.Dialogs.SaveChangesAnswers.Enqueue(SaveChoice.Cancel);

        window.Close();
        for (var i = 0; i < 20; i++)
        {
            await Task.Delay(10);
            TestIde.Pump();
        }

        Assert.False(launcher.Runs[0].StopCalled);
        window.Runner.Stop();
        await running;
    }

    [AvaloniaFact]
    public async Task ToolbarState_ReachesTheLauncher()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print 1\r\n");
        var (window, launcher) = Open(ide);
        await window.Documents.Open(path);

        await window.Runner.RunActive();
        Assert.Equal(new RunSettings(false, false), launcher.Runs[0].Settings);

        window.ReleaseButton.IsChecked = true;
        window.SoundToggle.IsChecked = false;
        await window.Runner.RunActive();
        Assert.Equal(new RunSettings(true, true), launcher.Runs[1].Settings);
    }

    [AvaloniaFact]
    public async Task RunningShowsTheOutputPane()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print 1\r\n");
        var (window, _) = Open(ide);
        await window.Documents.Open(path);
        window.ShowPane(Pane.Output, false);

        await window.Runner.RunActive();

        Assert.True(window.OutputHost.IsVisible);
    }

    [AvaloniaFact]
    public async Task GoTo_InTheExamplesFolder_OpensTheFileReadOnly()
    {
        using var ide = new TestIde();
        var inside = Path.GetFullPath(ide.WriteFile("app/examples/sub/demo.bb", "Print 1\r\nPrint 2\r\n"));
        var outside = Path.GetFullPath(ide.WriteFile("app/examples-not/demo.bb", "Print 1\r\n"));
        var (window, _) = Open(ide, examplesFolder: Path.Combine(ide.Folder, "app", "examples"));

        await window.GoToAsync(inside, 2, 1);
        var example = window.Documents.Active!;
        Assert.Equal(inside, example.Path);
        Assert.True(example.IsBuiltInExample);
        Assert.True(example.IsReadOnly);
        Assert.Equal(2, example.Editor.TextArea.Caret.Line);

        await window.GoToAsync(outside, 1, 1);
        Assert.False(window.Documents.Active!.IsBuiltInExample);
        Assert.False(window.Documents.Active!.IsReadOnly);
    }

    static async Task Until(Func<bool> condition, int attempts = 300)
    {
        for (var i = 0; i < attempts && !condition(); i++)
        {
            await Task.Delay(10);
            TestIde.Pump();
        }
    }

    static async Task<(MainWindow Window, FakeLauncher Launcher, DocumentTab Tab, TaskCompletionSource<bool> Save)> WithPendingSave(TestIde ide)
    {
        var path = ide.WriteFile("prog.bb", "Print 1\r\n");
        var (window, launcher) = Open(ide);
        var tab = (await window.Documents.Open(path))!;
        tab.Editor.Document.Insert(0, "; changed\r\n");
        var save = new TaskCompletionSource<bool>();
        window.Runner.SaveTab = _ => save.Task;
        return (window, launcher, tab, save);
    }

    [AvaloniaFact]
    public async Task WindowClosedWhileSaving_StartsNothing()
    {
        using var ide = new TestIde();
        var (window, launcher, _, save) = await WithPendingSave(ide);
        var running = window.Runner.RunActive();
        Assert.True(window.Runner.IsRunning);

        ide.Dialogs.SaveChangesAnswers.Enqueue(SaveChoice.Discard);
        window.Close();
        await Until(() => !window.IsVisible);
        Assert.False(window.IsVisible);
        save.SetResult(true);

        Assert.Null(await running);
        Assert.Empty(launcher.Runs);
        Assert.False(window.Runner.IsRunning);
    }

    [AvaloniaFact]
    public async Task StopWhileSaving_CancelsTheRun()
    {
        using var ide = new TestIde();
        var (window, launcher, _, save) = await WithPendingSave(ide);
        var running = window.Runner.RunActive();

        window.Runner.Stop();
        save.SetResult(true);

        Assert.Null(await running);
        Assert.Empty(launcher.Runs);
        Assert.False(window.Runner.IsRunning);
        Assert.True(window.RunButton.IsEnabled);

        // The next run is not affected by the Stop that cancelled this one.
        window.Runner.SaveTab = null;
        Assert.Equal(RunEnd.Ended, await window.Runner.RunActive());
        Assert.Single(launcher.Runs);
    }

    [AvaloniaFact]
    public async Task RunEndingAfterTheWindowClosed_TouchesNothing()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print 1\r\n");
        var hold = new TaskCompletionSource();
        var (window, launcher) = Open(ide, _ => new FakeRun { Hold = hold });
        await window.Documents.Open(path);
        var running = window.Runner.RunActive();

        window.Close();
        await Until(() => launcher.Runs[0].StopCalled);
        Assert.True(launcher.Runs[0].StopCalled);
        Assert.Equal(RunEnd.Stopped, await running);

        Assert.Empty(window.OutputPane.Lines);   // no "Stopped." line after the close
        Assert.False(window.Runner.IsRunning);
    }

    [AvaloniaFact]
    public async Task LauncherThatThrows_EndsAsFailed_AndRunIsOfferedAgain()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print 1\r\n");
        var (window, _) = Open(ide, _ => throw new InvalidOperationException("cannot launch"));
        await window.Documents.Open(path);

        Assert.Equal(RunEnd.Failed, await window.Runner.RunActive());

        Assert.Equal(["cannot launch", "Could not run the program."], window.OutputPane.Lines.Select(l => l.Text));
        Assert.False(window.Runner.IsRunning);
        Assert.True(window.RunButton.IsEnabled);
    }

    [AvaloniaFact]
    public async Task LateLineOfAnEarlierRun_DoesNotReachTheNextRun()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print 1\r\n");
        var hold = new TaskCompletionSource();
        var calls = 0;
        var (window, launcher) = Open(ide, _ => new FakeRun { Hold = ++calls == 2 ? hold : null });
        await window.Documents.Open(path);
        await window.Runner.RunActive();

        var second = window.Runner.RunActive();
        launcher.Runs[0].Emit("late");
        await Task.Delay(120);   // longer than a batch interval
        TestIde.Pump();
        window.Runner.Stop();
        await second;

        Assert.Equal(["Stopped."], window.OutputPane.Lines.Select(l => l.Text));
    }

    [AvaloniaFact]
    public void Output_AppendsToTheSameList_AndEqualLinesStayApart()
    {
        using var ide = new TestIde();
        var (window, _) = Open(ide);
        var pane = window.OutputPane;
        pane.Clear();
        pane.Append("same", false);
        var before = pane.List.ItemsSource;

        pane.Append("same", false);
        pane.Append("other", true);

        Assert.Same(before, pane.List.ItemsSource);
        Assert.Equal(3, pane.List.ItemCount);
        Assert.Equal(["same", "same", "other"], pane.Lines.Select(l => l.Text));
    }

    [AvaloniaFact]
    public async Task Output_StopsFollowingWhenScrolledUp_AndResumesAtTheEnd()
    {
        using var ide = new TestIde();
        var (window, _) = Open(ide);
        var pane = window.OutputPane;
        pane.Clear();
        pane.AppendRange(Enumerable.Range(0, 300).Select(i => ($"line {i}", false)));
        await Until(() => pane.List.FindDescendantOfType<ScrollViewer>()?.Extent.Height > 0);
        var view = pane.List.FindDescendantOfType<ScrollViewer>()!;
        await Until(() => view.Offset.Y > 0);
        Assert.True(view.Offset.Y > 0, "the pane did not scroll to the end");
        Assert.True(pane.FollowsEnd);

        view.Offset = new Vector(0, 0);
        await Until(() => !pane.FollowsEnd, 30);
        TestIde.Pump();
        Assert.False(pane.FollowsEnd);
        pane.AppendRange(Enumerable.Range(0, 50).Select(i => ($"more {i}", false)));
        TestIde.Pump();
        Assert.False(pane.FollowsEnd);
        Assert.Equal(0, view.Offset.Y);

        view.Offset = new Vector(0, view.Extent.Height);
        TestIde.Pump();
        Assert.True(pane.FollowsEnd);
    }

    [AvaloniaFact]
    public async Task ErrorLines_UseTheThemePalette()
    {
        using var ide = new TestIde();
        var (window, _) = Open(ide);
        var pane = window.OutputPane;
        pane.Clear();
        pane.Append("plain", false);
        pane.Append("bad", true);
        await Until(() => pane.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "bad"));

        var bad = pane.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == "bad");
        var error = AppLook.Current.Sheet.Color("--error", AppLook.ThemeOf(pane.ActualThemeVariant));
        Assert.Equal(Color.FromRgb(error.R, error.G, error.B), (bad.Foreground as ISolidColorBrush)?.Color);
    }
}
