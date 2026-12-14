namespace Bolt.Ide;

// Usings inside the namespace: see Program.cs (the engine's Bolt.Window, Bolt.Key… would win otherwise).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using Bolt.Ide.Core;

public enum Pane { Project, Examples, Help, Output }

/// <summary>The IDE's window: menu, toolbar, the examples, editor and help columns over the output pane, and the
/// status line. The examples, help and output panes are hosts that other parts of the IDE fill.</summary>
public partial class MainWindow : Avalonia.Controls.Window
{
    const double SplitterSize = 4;

    readonly Settings settings;
    readonly HashSet<DocumentTab> hooked = [];
    List<string>? recentShown;
    DocumentTab? statusTab;     // the tab the status line's signature and problem are about
    bool syncingTabs, closing, closeConfirmed;

    public MainWindow(IdeServices services)
    {
        InitializeComponent();
        Shortcuts.LabelMenu(MainMenu);
        ToolTip.SetTip(NewButton, $"New ({Shortcuts.CommandName}+N)");
        ToolTip.SetTip(OpenButton, $"Open ({Shortcuts.CommandName}+O)");
        ToolTip.SetTip(SaveButton, $"Save ({Shortcuts.CommandName}+S)");
        Services = services;
        settings = services.Settings;
        if (services.Dialogs is WindowDialogs { Owner: null } dialogs)
            dialogs.Owner = this;

        Documents = new DocumentSet(services.Dialogs, settings, services.ExamplesFolder);
        Documents.Changed += OnDocumentsChanged;
        Documents.Status += SetStatus;
        Documents.ExampleCopied += OnExampleCopied;
        ProgramModel = new ProgramModel(Documents, services.Catalog);
        ProgramModel.DiagnosticsChanged += OnDiagnosticsChanged;
        ProgramModel.Status += SetStatus;

        Width = settings.WindowWidth;
        Height = settings.WindowHeight;
        MainGrid.ColumnDefinitions[0].Width = new GridLength(settings.ExamplesWidth);
        MainGrid.ColumnDefinitions[4].Width = new GridLength(settings.HelpWidth);
        MainGrid.RowDefinitions[2].Height = new GridLength(settings.OutputHeight);
        ApplyPanes();
        SetRelease(settings.Release);
        SetSound(!settings.Mute);

        ReleaseButton.IsCheckedChanged += (_, _) => SetRelease(ReleaseButton.IsChecked == true);
        SoundToggle.IsCheckedChanged += (_, _) => SetSound(SoundToggle.IsChecked == true);
        DocumentTabs.SelectionChanged += OnTabSelected;
        GoToLineBox.AddHandler(KeyDownEvent, OnGoToLineKey, RoutingStrategies.Tunnel);
        GoToLineBox.LostFocus += (_, _) => GoToLineBar.IsVisible = false;
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
        AddHandler(PointerWheelChangedEvent, OnWheel, RoutingStrategies.Tunnel);

        ExamplesPane = new ExamplesPane(this);
        ExamplesTab.Content = ExamplesPane;
        ProjectPane = new ProjectPane(this);
        ProjectTab.Content = ProjectPane;
        SideTabs.SelectionChanged += OnSideTabSelected;
        Activated += (_, _) => ProjectPane.Refresh();
        SetProjectFolder(OwnFolder);
        HelpPane = new HelpPane(this);
        HelpHost.Child = HelpPane;
        OutputPane = new OutputPane(this);
        OutputHost.Child = OutputPane;
        Runner = new RunController(this, services.Launcher ?? new ProgramLauncher(services.ExecutablePath, services.ExecutablePrefixArgs));
        Runner.StateChanged += UpdateRunState;
        HelpPane.RunRequested += code => _ = Runner.RunText(code,
            services.Examples.FirstOrDefault(e => string.Equals(e.HelpPageId, HelpPane.CurrentPageId, StringComparison.OrdinalIgnoreCase))?.Path);
        ApplyTheme();

        Documents.New();
        if (services.Look.Problem is { } problem)
            SetStatus(problem);
    }

    public DocumentSet Documents { get; }
    public IdeServices Services { get; }

    /// <summary>Each tab's program: main file, outline and the errors of the last check.</summary>
    public ProgramModel ProgramModel { get; }

    public ExamplesPane ExamplesPane { get; }

    /// <summary>The project's folder, a tab of the left column beside the examples.</summary>
    public ProjectPane ProjectPane { get; }

    /// <summary>The help pane: pages, search, follow-the-cursor. Its Run buttons run through <see cref="Runner"/>.</summary>
    public HelpPane HelpPane { get; }

    /// <summary>What programs print.</summary>
    public OutputPane OutputPane { get; }

    /// <summary>Runs the active tab's program (F5) or a help page's code, one at a time.</summary>
    public RunController Runner { get; }

    /// <summary>The message in the middle of the status line. While there is one it takes the place of the key hints.</summary>
    public void SetStatus(string text)
    {
        StatusMessage.Text = text;
        var shown = !string.IsNullOrEmpty(text);
        StatusMessage.IsVisible = shown;
        KeyHints.IsVisible = !shown;
    }

    // ---- Signature and errors in the status line -----------------------------------------------------------------

    /// <summary>What this window last put in the status line for a call or a problem, so it can take it back.</summary>
    string? signatureStatus, problemStatus;

    void OnCurrentCallChanged(DocumentTab tab)
    {
        if (tab != Documents.Active)
            return;
        if (tab.CurrentCall is { } call)
        {
            signatureStatus = call.Signature;
            SetStatus(call.Signature);
        }
        else if (signatureStatus is not null)
        {
            if (StatusMessage.Text == signatureStatus)
                SetStatus(problemStatus ?? "");
            signatureStatus = null;
        }
    }

    /// <summary>The tab underlines the problems in its own file; the first error of the active tab's program goes in
    /// the status line (once the caret is out of a call, whose signature is shown there first).</summary>
    void OnDiagnosticsChanged(DocumentTab tab)
    {
        var file = ProgramModel.FileOf(tab);
        var all = ProgramModel.DiagnosticsOf(tab);
        tab.ShowDiagnostics(all.Where(d => string.Equals(d.File, file, StringComparison.OrdinalIgnoreCase)).ToList());
        if (tab == Documents.Active)
            ShowProblemStatus(tab);
    }

    void ShowProblemStatus(DocumentTab tab)
    {
        var error = ProgramModel.DiagnosticsOf(tab).FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error);
        var text = error is null ? null : $"{Path.GetFileName(error.File)}({error.Line},{error.Column}): {error.Text}";
        var previous = problemStatus;
        problemStatus = text;
        if (tab.CurrentCall is not null)
            return;
        if (text is not null)
            SetStatus(text);
        else if (previous is not null && StatusMessage.Text == previous)
            SetStatus("");
    }

    /// <summary>Opens the file (or selects its tab), puts the caret on the line and column (1-based, clamped to the
    /// text) and the focus in the editor.</summary>
    public void GoTo(string file, int line, int column) => _ = GoToAsync(file, line, column);

    /// <summary>A file inside the built-in examples folder opens read-only, as a built-in example.</summary>
    internal async Task GoToAsync(string file, int line, int column)
    {
        // A program run from an untitled tab ran from a copy in the scratch folder: its errors belong to the tab.
        if (string.Equals(Path.GetDirectoryName(file), Runner.ScratchFolder, StringComparison.OrdinalIgnoreCase)
            && Documents.Tabs.FirstOrDefault(t => t.Path is null && string.Equals(t.Title, Path.GetFileName(file), StringComparison.OrdinalIgnoreCase)) is { } untitled)
        {
            Documents.Active = untitled;
            PlaceCaret(untitled, line, column);
            return;
        }
        // A tab never saved has no path of its own; the program's files name it by the place its outline gives it.
        var unsaved = Documents.Tabs.FirstOrDefault(t => t.Path is null && string.Equals(ProgramModel.FileOf(t), file, StringComparison.OrdinalIgnoreCase));
        if (unsaved is not null)
        {
            Documents.Active = unsaved;
            PlaceCaret(unsaved, line, column);
        }
        else if (await OpenDocument(file) is { } tab)
            PlaceCaret(tab, line, column);
    }

    /// <summary>Opens a file the user named (File > Open, a recent file, the command line, an error or source link): a
    /// file inside the built-in examples opens as a built-in example, and the copy of a help page's code that a Run left
    /// in the scratch folder opens read-only (the next Run overwrites it).</summary>
    /// <returns>The tab; null when the file cannot be read (the user is told why).</returns>
    public async Task<DocumentTab?> OpenDocument(string path)
    {
        var helpCode = DocumentSet.IsInside(path, Runner.HelpScratchFolder);
        var tab = await Documents.Open(path, IsBuiltInExample(path), readOnly: helpCode);
        if (tab is not null && !helpCode)
            TakeProjectOf(tab);
        return tab;
    }

    /// <summary>Opens a program of the examples list or of a help page's link: read-only in a tab, with its folder in
    /// the project pane.</summary>
    internal async Task OpenExample(string path)
    {
        if (await Documents.Open(path, builtInExample: true) is not { } tab)
            return;
        ShowFolderOfExample(tab);
        FocusActiveEditor();
    }

    // ---- The project's folder ------------------------------------------------------------------------------------

    /// <summary>File > Open Folder: asks for the project's folder and shows it.</summary>
    public async Task OpenFolder()
    {
        if (await Services.Dialogs.OpenFolder("Open Folder") is not { } folder)
            return;
        SetProjectFolder(folder);
        ShowPane(Pane.Project, true);
    }

    /// <summary>The user's own folder: it stays until another is opened or it is closed, and is kept in the settings.</summary>
    void SetProjectFolder(string? folder)
    {
        ShowFolder(folder);
        settings.ProjectFolder = ProjectPane.Folder;
    }

    void ShowFolder(string? folder)
    {
        ProjectPane.Open(folder);
        NewScriptItem.IsEnabled = ProjectPane.CanChange;
        CloseFolderItem.IsEnabled = folder is not null;
    }

    /// <summary>The pane shows the folder of an example for a while; the user's own is still the one in the settings.</summary>
    bool IsExampleFolderShown => ProjectPane.Folder is { } shown && shown != settings.ProjectFolder;

    /// <summary>The user's own folder, when there is one and it still exists.</summary>
    string? OwnFolder => Directory.Exists(settings.ProjectFolder) ? settings.ProjectFolder : null;

    /// <summary>With no folder open, a program the user opens or saves brings its own. After an example's folder, the
    /// user's own comes back.</summary>
    void TakeProjectOf(DocumentTab tab)
    {
        if (tab.IsBuiltInExample)
        {
            // Opened from the tree, or by an error in an included file: the tree stays as it is.
            if (tab.Path is null || ProjectPane.Folder is null || !DocumentSet.IsInside(tab.Path, ProjectPane.Folder))
                ShowFolderOfExample(tab);
            return;
        }
        if (ProjectPane.Folder is not null && !IsExampleFolderShown)
            return;
        if ((OwnFolder ?? ProgramModel.ProgramFolderOf(tab, null)) is not { } folder)
            return;
        SetProjectFolder(folder);
        SideTabs.SelectedItem = ProjectTab;    // in front, but a column the user has hidden stays hidden
    }

    /// <summary>Shows the folder an example's program is in, with the file selected. It is not kept in the settings.</summary>
    void ShowFolderOfExample(DocumentTab tab)
    {
        if (tab.Path is not { } path || ProgramModel.ProgramFolderOf(tab, null) is not { } folder)
            return;
        if (ProjectPane.Folder != folder)
            ShowFolder(folder);
        ProjectPane.Select(path);
        SideTabs.SelectedItem = ProjectTab;
    }

    /// <summary>The copy of an example is the user's own folder from now on.</summary>
    void OnExampleCopied(string folder, string file)
    {
        SetProjectFolder(folder);
        ProjectPane.Select(file);
        SideTabs.SelectedItem = ProjectTab;
    }

    void OnOpenFolder(object? sender, RoutedEventArgs e) => _ = OpenFolder();
    void OnCloseFolder(object? sender, RoutedEventArgs e) => SetProjectFolder(IsExampleFolderShown ? OwnFolder : null);
    void OnNewScript(object? sender, RoutedEventArgs e) => _ = ProjectPane.NewScript();

    /// <summary>The files named on the command line, in order; one that does not exist is named in the status line.</summary>
    public async Task OpenCommandLine(IEnumerable<string> args)
    {
        foreach (var arg in args)
        {
            if (File.Exists(arg))
                await OpenDocument(Path.GetFullPath(arg));
            else
                SetStatus($"File not found: {arg}");
        }
    }

    /// <summary>Files the system hands to the running IDE: on macOS a double-click or "Open With" arrives as an event,
    /// not on the command line. The window comes to the front with them.</summary>
    internal async Task OpenFromSystem(IEnumerable<string> files)
    {
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Activate();
        await OpenCommandLine(files);
    }

    /// <summary>A recent file: opened, or, when it no longer exists, taken off the list (after the failed open has said
    /// why).</summary>
    internal async Task OpenRecent(string file)
    {
        if (await OpenDocument(file) is { } tab)
            FocusEditor(tab);
        else if (!File.Exists(file))
        {
            settings.RemoveRecent(file);
            UpdateRecentMenu();
        }
    }

    bool IsBuiltInExample(string file) => DocumentSet.IsInside(file, Services.ExamplesFolder);

    void PlaceCaret(DocumentTab tab, int line, int column)
    {
        var document = tab.Editor.Document;
        line = Math.Clamp(line, 1, document.LineCount);
        column = Math.Clamp(column, 1, document.GetLineByNumber(line).Length + 1);
        tab.Editor.TextArea.Caret.Location = new TextLocation(line, column);
        tab.Editor.ScrollTo(line, column);
        FocusEditor(tab);
    }

    /// <summary>Puts the focus in the active tab's editor (if there is one).</summary>
    internal void FocusActiveEditor()
    {
        if (Documents.Active is { } tab)
            FocusEditor(tab);
    }

    /// <summary>Now, and again once the tab's content is laid out (a tab just selected is not in the tree yet).</summary>
    static void FocusEditor(DocumentTab tab)
    {
        tab.Editor.TextArea.Focus();
        Dispatcher.UIThread.Post(() => tab.Editor.TextArea.Focus(), DispatcherPriority.Background);
    }

    // ---- Closing -------------------------------------------------------------------------------------------------

    /// <summary>Asks about modified tabs first; a cancel keeps the window open. Then saves the settings.</summary>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (!closeConfirmed)
        {
            e.Cancel = true;
            if (!closing)
                _ = ConfirmClose();
        }
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        ProjectPane.Stop();
        ProgramModel.Stop();
        Runner.Shutdown();
        base.OnClosed(e);
    }

    async Task ConfirmClose()
    {
        closing = true;
        try
        {
            if (!await Documents.CloseAll())
                return;
            SaveSettings();
            Runner.Shutdown();
            closeConfirmed = true;
            Dispatcher.UIThread.Post(Close);
        }
        finally
        {
            closing = false;
        }
    }

    void SaveSettings()
    {
        if (WindowState == WindowState.Normal)
        {
            settings.WindowWidth = Bounds.Width;
            settings.WindowHeight = Bounds.Height;
        }
        RememberPaneSizes();
        settings.Save(Services.SettingsPath);
    }

    // ---- Tabs ----------------------------------------------------------------------------------------------------

    void OnDocumentsChanged()
    {
        syncingTabs = true;
        try
        {
            var items = DocumentTabs.Items;
            var wanted = Documents.Tabs;
            for (var i = 0; i < wanted.Count; i++)
            {
                var item = wanted[i].TabItem;
                if (i < items.Count && items[i] == item)
                    continue;
                items.Remove(item);
                items.Insert(i, item);
            }
            while (items.Count > wanted.Count)
                items.RemoveAt(items.Count - 1);
            DocumentTabs.SelectedItem = Documents.Active?.TabItem;
        }
        finally
        {
            syncingTabs = false;
        }

        foreach (var tab in Documents.Tabs)
            if (hooked.Add(tab))
            {
                tab.Editor.TextArea.Caret.PositionChanged += (_, _) => { if (tab == Documents.Active) ShowCaret(tab); };
                tab.AttachEditing(ProgramModel, Services.Help);
                AssetDrop.Attach(tab, t => ProgramModel.ProgramFolderOf(t, ProjectPane.Folder) ?? ProjectPane.Folder, SetStatus);
                tab.CurrentCallChanged += () => OnCurrentCallChanged(tab);
            }
        hooked.RemoveWhere(t => !Documents.Tabs.Contains(t));

        var active = Documents.Active;
        if (active != statusTab)
        {
            statusTab = active;
            foreach (var tab in Documents.Tabs.Where(t => t != active))
                tab.ClosePopups();
            if (StatusMessage.Text is { } shown && (shown == signatureStatus || shown == problemStatus))
                SetStatus("");
            signatureStatus = problemStatus = null;
            if (active is not null)
            {
                ShowProblemStatus(active);
                OnCurrentCallChanged(active);
            }
        }
        UpdateRunState();
        Title = active is null ? "Bolt3D" : $"{active.Header} - Bolt3D";
        if (active is not null)
            ShowCaret(active);
        else
            CaretPosition.Text = "";
        UpdateRecentMenu();
    }

    void OnTabSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (syncingTabs || DocumentTabs.SelectedItem is not TabItem { Tag: DocumentTab tab })
            return;
        Documents.Active = tab;
        FocusEditor(tab);
    }

    void ShowCaret(DocumentTab tab)
    {
        var caret = tab.Editor.TextArea.Caret;
        CaretPosition.Text = $"Ln {caret.Line}, Col {caret.Column}";
    }

    void UpdateRecentMenu()
    {
        if (recentShown is not null && recentShown.SequenceEqual(settings.RecentFiles))
            return;
        recentShown = settings.RecentFiles.ToList();
        RecentMenu.Items.Clear();
        foreach (var file in recentShown)
        {
            // A TextBlock header: an underscore in a path is not an access key.
            var item = new MenuItem { Header = new TextBlock { Text = file } };
            item.Click += (_, _) => _ = OpenRecent(file);
            RecentMenu.Items.Add(item);
        }
        RecentMenu.IsEnabled = recentShown.Count > 0;
    }

    void NextTab(int step)
    {
        var tabs = Documents.Tabs;
        if (tabs.Count == 0)
            return;
        var index = Documents.Active is { } active ? tabs.ToList().IndexOf(active) : 0;
        var next = tabs[((index + step) % tabs.Count + tabs.Count) % tabs.Count];
        Documents.Active = next;
        FocusEditor(next);
    }

    // ---- Keys and wheel ------------------------------------------------------------------------------------------

    void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        // The command key (Cmd on macOS, Ctrl elsewhere) without Alt: see Shortcuts.IsCommand.
        var cmd = Shortcuts.IsCommand(e.KeyModifiers);
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        if (e.Key == Key.F1 && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = true;
            ShowHelpForCaret();
            return;
        }
        if (e.Key == Key.F5 && e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift)
        {
            e.Handled = true;
            if (shift)
                Runner.Stop();
            else
                _ = Runner.RunActive();
            return;
        }
        // Ctrl+Tab on every system: Cmd+Tab switches applications on macOS.
        var ctrlTab = e.Key == Key.Tab && (e.KeyModifiers & ~KeyModifiers.Shift) == KeyModifiers.Control;
        if (Shortcuts.IsReplace(e.Key, e.KeyModifiers))
        {
            e.Handled = true;
            OpenSearch(replace: true);
            return;
        }
        if (!cmd && !ctrlTab)
            return;
        Action? action = ctrlTab ? () => NextTab(shift ? -1 : 1) : e.Key switch
        {
            Key.N when shift => () => _ = ProjectPane.NewScript(),
            Key.N => () => NewTab(),
            Key.O when shift => () => _ = OpenFolder(),
            Key.O => () => _ = OpenFile(),
            Key.S when shift => () => _ = SaveActive(saveAs: true),
            Key.S => () => _ = SaveActive(saveAs: false),
            Key.W => () => _ = CloseActive(),
            Key.G => ShowGoToLine,
            Key.F => () => OpenSearch(replace: false),
            Key.OemPlus or Key.Add => () => Documents.FontSize++,
            Key.OemMinus or Key.Subtract => () => Documents.FontSize--,
            _ => null,
        };
        if (action is null)
            return;
        e.Handled = true;
        action();
    }

    /// <summary>Cmd+wheel (Ctrl+wheel off macOS) over an editor changes the text size.</summary>
    void OnWheel(object? sender, PointerWheelEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(Shortcuts.Command) || e.Delta.Y == 0)
            return;
        if ((e.Source as Visual)?.FindAncestorOfType<TextEditor>(includeSelf: true) is null)
            return;
        Documents.FontSize += Math.Sign(e.Delta.Y);
        e.Handled = true;
    }

    // ---- Help ----------------------------------------------------------------------------------------------------

    /// <summary>F1: the help for the word at the caret (the index with no word), in the help pane, which is shown if it
    /// was hidden. The focus ends up in the editor.</summary>
    public void ShowHelpForCaret()
    {
        if (!settings.ShowHelp)
            ShowPane(Pane.Help, true);
        if (Documents.Active is { } tab)
            HelpPane.ShowForWord(tab.WordAtCaret(), tab);
        else
            HelpPane.Show("index");
        FocusActiveEditor();
    }

    /// <summary>The help index, in the help pane (shown if it was hidden).</summary>
    public void ShowContents()
    {
        if (!settings.ShowHelp)
            ShowPane(Pane.Help, true);
        HelpPane.Show("index");
    }

    /// <summary>The generated "About" page, in the help pane (shown if it was hidden).</summary>
    public void ShowAbout()
    {
        if (!settings.ShowHelp)
            ShowPane(Pane.Help, true);
        HelpPane.ShowPage(AboutPage.Build(AppContext.BaseDirectory));
    }

    void OnHelpContents(object? sender, RoutedEventArgs e) => ShowContents();
    void OnHelpOnWord(object? sender, RoutedEventArgs e) => ShowHelpForCaret();
    void OnAbout(object? sender, RoutedEventArgs e) => ShowAbout();

    // ---- Go to line ----------------------------------------------------------------------------------------------

    void ShowGoToLine()
    {
        if (Documents.Active is null)
            return;
        GoToLineBox.Text = "";
        GoToLineBar.IsVisible = true;
        GoToLineBox.Focus();
        Dispatcher.UIThread.Post(() => GoToLineBox.Focus(), DispatcherPriority.Background);
    }

    void OnGoToLineKey(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Escape))
            return;
        e.Handled = true;
        GoToLineBar.IsVisible = false;
        if (Documents.Active is not { } tab)
            return;
        if (e.Key == Key.Enter && int.TryParse(GoToLineBox.Text?.Trim(), out var line))
            PlaceCaret(tab, line, 1);
        else
            FocusEditor(tab);
    }

    // ---- Panes and switches --------------------------------------------------------------------------------------

    void ApplyPanes()
    {
        var columns = MainGrid.ColumnDefinitions;
        columns[0].Width = settings.ShowExamples ? new GridLength(settings.ExamplesWidth) : new GridLength(0);
        columns[1].Width = new GridLength(settings.ShowExamples ? SplitterSize : 0);
        ExamplesHost.IsVisible = ExamplesSplitter.IsVisible = settings.ShowExamples;

        columns[4].Width = settings.ShowHelp ? new GridLength(settings.HelpWidth) : new GridLength(0);
        columns[3].Width = new GridLength(settings.ShowHelp ? SplitterSize : 0);
        HelpHost.IsVisible = HelpSplitter.IsVisible = settings.ShowHelp;

        var rows = MainGrid.RowDefinitions;
        rows[2].Height = settings.ShowOutput ? new GridLength(settings.OutputHeight) : new GridLength(0);
        rows[1].Height = new GridLength(settings.ShowOutput ? SplitterSize : 0);
        OutputHost.IsVisible = OutputSplitter.IsVisible = settings.ShowOutput;

        SideTabs.SelectedItem = settings.SideTab == "Project" ? ProjectTab : ExamplesTab;
        SyncMenuChecks();
    }

    void OnSideTabSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.Source != SideTabs)
            return;    // a selection in one of the trees, on its way up
        settings.SideTab = SideTabs.SelectedItem == ProjectTab ? "Project" : "Examples";
        SyncMenuChecks();
    }

    /// <summary>The left column is shown with this tab of it in front.</summary>
    bool IsSideTabShown(string tab) => settings.ShowExamples && settings.SideTab == tab;

    /// <summary>Takes the sizes the splitters left, for the panes that are shown.</summary>
    void RememberPaneSizes()
    {
        if (settings.ShowExamples && MainGrid.ColumnDefinitions[0].ActualWidth > 0)
            settings.ExamplesWidth = MainGrid.ColumnDefinitions[0].ActualWidth;
        if (settings.ShowHelp && MainGrid.ColumnDefinitions[4].ActualWidth > 0)
            settings.HelpWidth = MainGrid.ColumnDefinitions[4].ActualWidth;
        if (settings.ShowOutput && MainGrid.RowDefinitions[2].ActualHeight > 0)
            settings.OutputHeight = MainGrid.RowDefinitions[2].ActualHeight;
    }

    /// <summary>Shows or hides a side pane or the output pane (the View menu's switches).</summary>
    public void ShowPane(Pane pane, bool show)
    {
        RememberPaneSizes();
        switch (pane)
        {
            case Pane.Project or Pane.Examples:
                // One column: showing a pane brings its tab to the front, hiding one hides the column.
                settings.ShowExamples = show;
                if (show)
                    settings.SideTab = pane == Pane.Project ? "Project" : "Examples";
                break;
            case Pane.Help: settings.ShowHelp = show; break;
            case Pane.Output: settings.ShowOutput = show; break;
            default: throw new ArgumentOutOfRangeException(nameof(pane), pane, null);
        }
        ApplyPanes();
    }

    /// <summary>The Debug/Release switch, the Run menu's Release Mode and the status line follow the setting.</summary>
    void SetRelease(bool release)
    {
        settings.Release = release;
        ReleaseButton.IsChecked = release;
        DebugButton.IsChecked = !release;
        ModeText.Text = release ? "Release" : "Debug";
        SyncMenuChecks();
    }

    void SetSound(bool on)
    {
        settings.Mute = !on;
        SoundToggle.IsChecked = on;
        SoundText.Text = SoundLabel.Text = on ? "Sound on" : "Sound off";
        SyncMenuChecks();
    }

    void SyncMenuChecks()
    {
        ShowProjectItem.IsChecked = IsSideTabShown("Project");
        ShowExamplesItem.IsChecked = IsSideTabShown("Examples");
        ShowHelpItem.IsChecked = settings.ShowHelp;
        ShowOutputItem.IsChecked = settings.ShowOutput;
        ReleaseMenuItem.IsChecked = settings.Release;
        SoundMenuItem.IsChecked = !settings.Mute;
        ThemeSystemItem.IsChecked = settings.Theme is not ("Light" or "Dark");
        ThemeLightItem.IsChecked = settings.Theme == "Light";
        ThemeDarkItem.IsChecked = settings.Theme == "Dark";
    }

    /// <summary>View > Theme: the whole application takes the theme, and the setting is saved at once.</summary>
    void SetTheme(string theme)
    {
        settings.Theme = theme;
        ApplyTheme();
        settings.Save(Services.SettingsPath);
    }

    /// <summary>The theme of the setting, for the whole application. The editors and the help page draw themselves
    /// again when their theme changes; the rest follows its theme resources.</summary>
    void ApplyTheme()
    {
        if (Application.Current is { } app)
            app.RequestedThemeVariant = AppLook.VariantFor(settings.Theme);
        SyncMenuChecks();
    }

    /// <summary>Check-box menu items: the settings decide, then the marks follow them (after the menu's own toggle,
    /// whichever order that happens in).</summary>
    void AfterMenuToggle() => Dispatcher.UIThread.Post(SyncMenuChecks);

    // ---- Commands ------------------------------------------------------------------------------------------------

    void NewTab() => FocusEditor(Documents.New());

    async Task OpenFile()
    {
        if (await Services.Dialogs.OpenFile() is { } path && await OpenDocument(path) is { } tab)
            FocusEditor(tab);
    }

    async Task SaveActive(bool saveAs)
    {
        if (Documents.Active is { } tab)
        {
            var before = tab.Path;
            if (await (saveAs ? Documents.SaveAs(tab) : Documents.Save(tab)) && Documents.Active is { } saved && saved.Path != before)
                TakeProjectOf(saved);
        }
    }

    async Task CloseActive()
    {
        if (Documents.Active is { } tab && await Documents.Close(tab) && Documents.Active is { } next)
            FocusEditor(next);
    }

    void OpenSearch(bool replace)
    {
        if (Documents.Active is not { } tab)
            return;
        tab.Editor.SearchPanel.IsReplaceMode = replace && !tab.IsReadOnly;
        tab.Editor.SearchPanel.Open();
    }

    void WithEditor(Action<TextEditor> action)
    {
        if (Documents.Active is { } tab)
        {
            action(tab.Editor);
            FocusEditor(tab);
        }
    }

    void OnNew(object? sender, RoutedEventArgs e) => NewTab();
    void OnOpen(object? sender, RoutedEventArgs e) => _ = OpenFile();
    void OnSave(object? sender, RoutedEventArgs e) => _ = SaveActive(saveAs: false);
    void OnSaveAs(object? sender, RoutedEventArgs e) => _ = SaveActive(saveAs: true);
    void OnCloseTab(object? sender, RoutedEventArgs e) => _ = CloseActive();
    void OnExit(object? sender, RoutedEventArgs e) => Close();
    void OnUndo(object? sender, RoutedEventArgs e) => WithEditor(editor => editor.Undo());
    void OnRedo(object? sender, RoutedEventArgs e) => WithEditor(editor => editor.Redo());
    void OnCut(object? sender, RoutedEventArgs e) => WithEditor(editor => editor.Cut());
    void OnCopy(object? sender, RoutedEventArgs e) => WithEditor(editor => editor.Copy());
    void OnPaste(object? sender, RoutedEventArgs e) => WithEditor(editor => editor.Paste());
    void OnSelectAll(object? sender, RoutedEventArgs e) => WithEditor(editor => editor.SelectAll());
    void OnFind(object? sender, RoutedEventArgs e) => OpenSearch(replace: false);
    void OnReplace(object? sender, RoutedEventArgs e) => OpenSearch(replace: true);
    void OnGoToLine(object? sender, RoutedEventArgs e) => ShowGoToLine();
    void OnRun(object? sender, RoutedEventArgs e) => _ = Runner.RunActive();
    void OnStop(object? sender, RoutedEventArgs e) => Runner.Stop();
    void OnExport(object? sender, RoutedEventArgs e) => _ = Runner.ExportActive();

    /// <summary>Run and Export are offered when there is a tab and nothing runs; Stop while a program or an export runs.</summary>
    void UpdateRunState()
    {
        var canRun = Documents.Active is not null && !Runner.IsRunning;
        RunButton.IsEnabled = RunMenuItem.IsEnabled = ExportMenuItem.IsEnabled = canRun;
        StopButton.IsEnabled = StopMenuItem.IsEnabled = Runner.IsRunning;
    }

    void OnLargerText(object? sender, RoutedEventArgs e) => Documents.FontSize++;
    void OnSmallerText(object? sender, RoutedEventArgs e) => Documents.FontSize--;

    void OnToggleExamples(object? sender, RoutedEventArgs e)
    {
        ShowPane(Pane.Examples, !IsSideTabShown("Examples"));
        AfterMenuToggle();
    }

    void OnToggleProject(object? sender, RoutedEventArgs e)
    {
        ShowPane(Pane.Project, !IsSideTabShown("Project"));
        AfterMenuToggle();
    }

    void OnToggleHelp(object? sender, RoutedEventArgs e)
    {
        ShowPane(Pane.Help, !settings.ShowHelp);
        AfterMenuToggle();
    }

    void OnToggleOutput(object? sender, RoutedEventArgs e)
    {
        ShowPane(Pane.Output, !settings.ShowOutput);
        AfterMenuToggle();
    }

    void OnToggleRelease(object? sender, RoutedEventArgs e)
    {
        SetRelease(!settings.Release);
        AfterMenuToggle();
    }

    void OnToggleSound(object? sender, RoutedEventArgs e)
    {
        SetSound(settings.Mute);
        AfterMenuToggle();
    }

    void OnThemeSystem(object? sender, RoutedEventArgs e) => OnTheme("System");
    void OnThemeLight(object? sender, RoutedEventArgs e) => OnTheme("Light");
    void OnThemeDark(object? sender, RoutedEventArgs e) => OnTheme("Dark");

    void OnTheme(string theme)
    {
        SetTheme(theme);
        AfterMenuToggle();
    }
}
