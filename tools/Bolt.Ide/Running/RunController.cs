namespace Bolt.Ide;

// Usings inside the namespace: see Program.cs (the engine's Bolt.Window, Bolt.Key… would win otherwise).
using System.Collections.Concurrent;
using Avalonia.Threading;
using Bolt.Ide.Core;

/// <summary>Runs one program at a time for the window: prepares the file (saving or writing a scratch copy), starts
/// it through the launcher, shows its output and says how it ended.</summary>
public sealed partial class RunController
{
    static readonly TimeSpan BatchInterval = TimeSpan.FromMilliseconds(50);

    readonly MainWindow window;
    readonly IProgramLauncher launcher;
    IRun? current;
    bool busy, closed, cancelPending;

    public RunController(MainWindow window, IProgramLauncher launcher)
    {
        this.window = window;
        this.launcher = launcher;
    }

    /// <summary>True from the start of a run (also while its file is being saved) until its end line is shown.</summary>
    public bool IsRunning => busy;

    public event Action? StateChanged;

    /// <summary>How a modified tab is saved before it runs. A seam for tests: a save that is still pending when the
    /// window closes or Stop is pressed.</summary>
    internal Func<DocumentTab, Task<bool>>? SaveTab { get; set; }

    /// <summary>Where untitled tabs are run from (tests put a folder of their own here).</summary>
    public string ScratchFolder { get; internal set; } = Path.Combine(Path.GetTempPath(), "Bolt", "ide-scratch");

    /// <summary>Where a help page's code is run from: one level down, so that <c>../media/…</c> and <c>../sprites/…</c>
    /// find the copies beside it, as they find the examples' own from <c>examples/tutorials</c>.</summary>
    public string HelpScratchFolder => Path.Combine(ScratchFolder, "help");

    /// <summary>F5: saves the active tab if modified, then runs it, with the other modified tabs of the same program
    /// saved first (the compiler reads them from disk). An untitled tab is written to the scratch folder and run from
    /// there (it stays untitled); a built-in example runs from its own path.</summary>
    /// <returns>How the run ended; null when nothing ran (a save was cancelled or failed, or a program is running).</returns>
    public async Task<RunEnd?> RunActive()
    {
        if (busy || closed || window.Documents.Active is not { } tab)
            return null;
        SetBusy(true);
        string file;
        try
        {
            if (tab.IsBuiltInExample)
                file = tab.Path!;
            else if (tab.Path is null)
                file = WriteScratch(ScratchFolder, tab.Title, tab.Text);
            else if (await SaveProgram(tab))
                file = tab.Path;
            else
            {
                Release();
                return null;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            await window.Services.Dialogs.Message(e.Message);
            Release();
            return null;
        }
        return await Execute(file);
    }

    /// <summary>Saves every modified tab whose file belongs to the same program as <paramref name="tab"/> (the tab
    /// itself first).</summary>
    /// <returns>False when a save was cancelled or failed: nothing is run then.</returns>
    async Task<bool> SaveProgram(DocumentTab tab)
    {
        var model = window.ProgramModel;
        var main = model.MainFileOf(tab);
        var save = SaveTab ?? window.Documents.Save;
        var others = window.Documents.Tabs
            .Where(t => t != tab && t.Path is not null && t.IsModified && !t.IsReadOnly
                && string.Equals(model.MainFileOf(t), main, StringComparison.OrdinalIgnoreCase))
            .ToList();
        foreach (var each in (IEnumerable<DocumentTab>)[tab, .. others])
            if (each.IsModified && !await save(each))
                return false;
        return true;
    }

    /// <summary>A help page's Run button: the code is written to the help scratch folder and run from there. The help's
    /// own <c>media</c> and <c>sprites</c> are copied beside that folder, as they lie beside the pages' folders; the
    /// media of <paramref name="example"/> (the program the page is about, if any) into it, as it lies beside the
    /// program.</summary>
    public async Task<RunEnd?> RunText(string code, string? example = null)
    {
        if (busy || closed)
            return null;
        SetBusy(true);
        string file;
        try
        {
            file = WriteScratch(HelpScratchFolder, "help-example.bb", code.ReplaceLineEndings("\r\n") + "\r\n");
            if (window.Services.HelpFolder is { } help)
                foreach (var name in (string[])["media", "sprites"])
                    CopyFolder(Path.Combine(help, name), Path.Combine(ScratchFolder, name));
            if (Path.GetDirectoryName(example) is { } own)
                CopyFolder(Path.Combine(own, "media"), Path.Combine(HelpScratchFolder, "media"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            await window.Services.Dialogs.Message(e.Message);
            Release();
            return null;
        }
        return await Execute(file);
    }

    /// <summary>Ends the running program, if there is one.</summary>
    public void Stop()
    {
        if (current is null && busy)
            cancelPending = true;   // still saving or writing the file: the program must not start
        current?.Stop();
    }

    /// <summary>The window is closing: ends the program, and the run no longer touches the window when it ends.</summary>
    internal void Shutdown()
    {
        closed = true;
        Stop();
    }

    static string WriteScratch(string folder, string name, string text)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, name);
        FileText.Write(path, text);
        return path;
    }

    /// <summary>Copies a folder with its subfolders: the files missing there or older. Nothing when there is no such
    /// folder.</summary>
    static void CopyFolder(string from, string to)
    {
        if (!Directory.Exists(from))
            return;
        foreach (var source in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, source));
            if (File.Exists(target) && File.GetLastWriteTimeUtc(target) >= File.GetLastWriteTimeUtc(source))
                continue;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(source, target, overwrite: true);
        }
    }

    Task<RunEnd?> Execute(string file) =>
        Execute(Path.GetDirectoryName(file) ?? "", $"Running {Path.GetFileName(file)}…",
            () => launcher.Create(file, new RunSettings(window.Services.Settings.Release, window.Services.Settings.Mute)), EndLine);

    /// <summary>Runs what <paramref name="create"/> makes, its output in the pane, with <paramref name="status"/> in the
    /// status line meanwhile and the end said in the words of <paramref name="endLine"/>.</summary>
    async Task<RunEnd?> Execute(string folder, string status, Func<IRun> create, Func<RunEnd, string> endLine)
    {
        if (closed || cancelPending)
        {
            Release();
            return null;
        }

        var pane = window.OutputPane;
        var queue = new ConcurrentQueue<(string Text, bool IsError)>();   // this run's lines only
        var timer = new DispatcherTimer { Interval = BatchInterval };
        timer.Tick += (_, _) => Drain(queue);
        IRun? run = null;
        RunEnd end;
        try
        {
            if (!window.Services.Settings.ShowOutput)
                window.ShowPane(Pane.Output, true);
            pane.Clear();
            pane.WorkingDirectory = folder;
            window.SetStatus(status);
            run = create();
            current = run;
            run.Line += (text, isError) => queue.Enqueue((text, isError));
            timer.Start();
            end = await run.Start();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            queue.Enqueue((e.Message, true));
            end = RunEnd.Failed;
        }
        finally
        {
            timer.Stop();
            current = null;
            run?.Dispose();
        }

        if (closed)
        {
            busy = false;   // the window is gone: nothing more is shown
            return end;
        }
        try
        {
            Drain(queue);
            pane.Append(endLine(end), false);
            if (window.StatusMessage.Text == status)
                window.SetStatus("");
            JumpToFirstError(pane);
        }
        finally
        {
            Release();
        }
        return end;
    }

    /// <summary>Moves what the reader threads queued into the pane, in one batch.</summary>
    void Drain(ConcurrentQueue<(string Text, bool IsError)> queue)
    {
        List<(string Text, bool IsError)>? batch = null;
        while (queue.TryDequeue(out var line))
            (batch ??= []).Add(line);
        if (batch is not null)
            window.OutputPane.AppendRange(batch);
    }

    /// <summary>A run did not start or has ended: Run is offered again.</summary>
    void Release()
    {
        busy = false;
        cancelPending = false;
        if (!closed)
            StateChanged?.Invoke();
    }

    static void JumpToFirstError(OutputPane pane)
    {
        var lines = pane.Lines;
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].IsError && pane.LinkAt(i) is not null)
            {
                pane.ActivateLine(i);
                return;
            }
        }
    }

    static string EndLine(RunEnd end) => end switch
    {
        RunEnd.Ended => "Program ended.",
        RunEnd.CompileError => "Compile error.",
        RunEnd.RuntimeError => "Runtime error.",
        RunEnd.Stopped => "Stopped.",
        _ => "Could not run the program.",
    };

    void SetBusy(bool value)
    {
        busy = value;
        cancelPending = false;
        StateChanged?.Invoke();
    }
}
