namespace Bolt.Ide;

using Avalonia.Threading;
using Bolt.Ide.Core;

/// <summary>What the program of each tab is, kept current: its main file, its outline and the errors of its last
/// compile check. One per window. Its members are used on the UI thread; the compile itself runs on a worker thread
/// over a copy of the open tabs' text.</summary>
public sealed class ProgramModel
{
    readonly DocumentSet documents;
    readonly string untitledFolder = Path.Combine(Path.GetTempPath(), "Bolt-untitled-" + Guid.NewGuid().ToString("N"));
    readonly HashSet<DocumentTab> hooked = [];
    readonly Dictionary<DocumentTab, string> mainFiles = [];
    readonly Dictionary<string, (int Version, Outline Outline)> outlines = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, IReadOnlyList<Diagnostic>> results = new(StringComparer.OrdinalIgnoreCase);
    DispatcherTimer? timer;
    DocumentTab? lastActive;
    bool checkPosted, stopped;
    CancellationTokenSource changeCancel = new();
    int textVersion;      // any open tab's text changed: a check begun before is stale
    int cacheVersion;     // text or the set of tabs changed: outlines are rebuilt

    public ProgramModel(DocumentSet documents, CommandCatalog catalog)
    {
        this.documents = documents;
        Catalog = catalog;
        documents.Changed += OnDocumentsChanged;
        OnDocumentsChanged();
    }

    public CommandCatalog Catalog { get; }

    /// <summary>How long after the last change the active tab's program is checked. Zero: as soon as the UI thread is
    /// free.</summary>
    public TimeSpan Debounce { get; set; } = TimeSpan.FromMilliseconds(500);

    /// <summary>A check finished for the program the tab is part of.</summary>
    public event Action<DocumentTab>? DiagnosticsChanged;

    /// <summary>The compile check (tests put a slower one in its place).</summary>
    internal Func<string, Func<string, string?>, CancellationToken, IReadOnlyList<Diagnostic>> Checker { get; set; } = CompileCheck.Check;

    /// <summary>The tab's full path; for a tab never saved, a stable made-up path in a temp folder that is never created.</summary>
    public string FileOf(DocumentTab tab) => tab.Path ?? Path.Combine(untitledFolder, tab.Title);

    /// <summary>The file the tab's file is compiled as part of (design section 4); untitled tabs are their own main file.</summary>
    public string MainFileOf(DocumentTab tab)
    {
        if (mainFiles.TryGetValue(tab, out var main))
            return main;
        main = tab.Path is null
            ? FileOf(tab)
            : ProgramFiles.MainFileFor(tab.Path, documents.Tabs.Where(t => t.Path is not null).Select(t => t.Path!).ToList(), ReadFile, BbFilesIn);
        mainFiles[tab] = main;
        return main;
    }

    /// <summary>Cached; rebuilt when any open tab's text changes.</summary>
    public Outline OutlineOf(DocumentTab tab)
    {
        var main = MainFileOf(tab);
        if (outlines.TryGetValue(main, out var cached) && cached.Version == cacheVersion)
            return cached.Outline;
        var outline = OutlineBuilder.Build(main, ReadFile);
        outlines[main] = (cacheVersion, outline);
        return outline;
    }

    /// <summary>An open tab's text (paths compared ignoring case), else the file on disk; null when there is none.</summary>
    public string? ReadFile(string fullPath) =>
        documents.Tabs.FirstOrDefault(t => string.Equals(FileOf(t), fullPath, StringComparison.OrdinalIgnoreCase)) is { } tab
            ? tab.Text
            : CompileCheck.ReadDisk(fullPath);

    /// <summary>The last finished check of the tab's program: the problems in all of its files.</summary>
    public IReadOnlyList<Diagnostic> DiagnosticsOf(DocumentTab tab) => results.GetValueOrDefault(MainFileOf(tab)) ?? [];

    /// <summary>Checks the tab's program now. The result is dropped when any open tab's text changed meanwhile.</summary>
    public async Task CheckNow(DocumentTab tab)
    {
        if (stopped)
            return;
        var main = MainFileOf(tab);
        var version = textVersion;
        var cancel = changeCancel.Token;
        var texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var open in documents.Tabs)
            texts.TryAdd(FileOf(open), open.Text);
        string? Read(string path) => texts.TryGetValue(path, out var text) ? text : CompileCheck.ReadDisk(path);

        var checker = Checker;
        IReadOnlyList<Diagnostic> found;
        try
        {
            found = await Task.Run(() => checker(main, Read, cancel), cancel);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception e)
        {
            // A failing check is shown as an error, not lost: without it there would be no underline and no reason why.
            found = [new Diagnostic(DiagnosticSeverity.Error, main, 1, 0, InternalError(e))];
        }
        if (stopped || version != textVersion)
            return;
        results[main] = found;
        foreach (var open in documents.Tabs.ToList())
            if (string.Equals(MainFileOf(open), main, StringComparison.OrdinalIgnoreCase))
                RaiseDiagnosticsChanged(open);
    }

    /// <summary>A line for the status bar: a subscriber of <see cref="DiagnosticsChanged"/> failed.</summary>
    public event Action<string>? Status;

    static string InternalError(Exception e) => $"Internal error while checking: {e.GetType().Name}: {e.Message}";

    /// <summary>Every subscriber is called, even after one fails; a failure goes to <see cref="Status"/>.</summary>
    void RaiseDiagnosticsChanged(DocumentTab tab)
    {
        if (DiagnosticsChanged is null)
            return;
        foreach (var handler in DiagnosticsChanged.GetInvocationList().Cast<Action<DocumentTab>>())
        {
            try
            {
                handler(tab);
            }
            catch (Exception e)
            {
                Status?.Invoke(InternalError(e));
            }
        }
    }

    /// <summary>The window has closed: no more checks start, and the result of one still running is dropped.</summary>
    public void Stop()
    {
        stopped = true;
        timer?.Stop();
        changeCancel.Cancel();
        documents.Changed -= OnDocumentsChanged;
    }

    static IEnumerable<string> BbFilesIn(string folder)
    {
        try { return Directory.GetFiles(folder, "*.bb"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return []; }
    }

    /// <summary>Files on disk came, went or changed names: what includes what is found again, and the program checked.</summary>
    public void FilesChanged()
    {
        textVersion++;
        cacheVersion++;
        mainFiles.Clear();
        ScheduleCheck();
    }

    /// <summary>The folder the tab's program runs in, from which it loads its files; null for a tab never saved. A file in a
    /// folder of includes (<c>src/</c>) belongs to a program in <paramref name="projectFolder"/> that includes it, or in
    /// the folder above when there is none.</summary>
    public string? ProgramFolderOf(DocumentTab tab, string? projectFolder)
    {
        if (tab.Path is null)
            return null;
        var main = MainFileOf(tab);
        var folder = Path.GetDirectoryName(tab.Path);
        if (string.Equals(main, tab.Path, StringComparison.OrdinalIgnoreCase)
            && (projectFolder ?? Path.GetDirectoryName(folder)) is { } above)
            main = ProgramFiles.MainFileFor(tab.Path, [], ReadFile, _ => BbFilesIn(above));
        return Path.GetDirectoryName(main);
    }

    void OnDocumentsChanged()
    {
        var tabsChanged = false;
        foreach (var tab in documents.Tabs)
            if (hooked.Add(tab))
            {
                tab.Editor.Document.TextChanged += (_, _) => OnTextChanged(tab);
                tabsChanged = true;
            }
        if (hooked.RemoveWhere(t => !documents.Tabs.Contains(t)) > 0)
            tabsChanged = true;
        mainFiles.Clear();
        cacheVersion++;
        // A tab opened or closed changes what the check reads: a closed include is read from the disk again.
        if (documents.Active != lastActive || tabsChanged)
        {
            lastActive = documents.Active;
            ScheduleCheck();
        }
    }

    void OnTextChanged(DocumentTab changed)
    {
        if (!hooked.Contains(changed))
            return;
        textVersion++;
        cacheVersion++;
        changeCancel.Cancel();
        changeCancel.Dispose();
        changeCancel = new CancellationTokenSource();
        // A tab's own text does not decide which file includes it; other tabs' text may.
        foreach (var tab in mainFiles.Keys.Where(t => t != changed).ToList())
            mainFiles.Remove(tab);
        ScheduleCheck();
    }

    void ScheduleCheck()
    {
        timer?.Stop();
        if (stopped || documents.Active is null)
            return;
        if (Debounce <= TimeSpan.Zero)
        {
            if (!checkPosted)
            {
                checkPosted = true;
                Dispatcher.UIThread.Post(CheckActive, DispatcherPriority.Background);
            }
            return;
        }
        if (timer is null)
        {
            timer = new DispatcherTimer();
            timer.Tick += (_, _) => CheckActive();
        }
        timer.Interval = Debounce;
        timer.Start();
    }

    void CheckActive()
    {
        checkPosted = false;
        timer?.Stop();
        if (!stopped && documents.Active is { } tab)
            _ = CheckNow(tab);
    }
}
