namespace Bolt.Ide;

// Usings inside the namespace: see Program.cs (the engine's Bolt.Window, Bolt.Key… would win otherwise).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Bolt.Ide.Core;
using Path = System.IO.Path;

/// <summary>The project's folder as a tree: scripts are opened, made, renamed and deleted here, assets are dropped in
/// from the system's file manager and dragged out into the editor. A folder is read when it is expanded.</summary>
public partial class ProjectPane : UserControl
{
    /// <summary>The full path of a file dragged out of the tree.</summary>
    internal static readonly DataFormat<string> AssetFormat = DataFormat.CreateStringApplicationFormat("bolt3d-project-file");

    static readonly TimeSpan WatchDelay = TimeSpan.FromMilliseconds(200);
    const double DragDistance = 5;

    readonly MainWindow window;
    readonly HashSet<string> expanded = new(StringComparer.Ordinal);
    readonly MenuItem openItem, newScriptItem, newFolderItem, renameItem, deleteItem;
    FolderWatcher? watcher;
    TreeViewItem? dropItem;
    (PointerPressedEventArgs Press, Point At, ProjectEntry Entry)? dragStart;
    bool stopped;

    public ProjectPane(MainWindow window)
    {
        InitializeComponent();
        this.window = window;

        openItem = Item("_Open", new KeyGesture(Key.Enter), () => OpenEntry(Selected));
        newScriptItem = Item("New _Script…", new KeyGesture(Key.N, Shortcuts.Command | KeyModifiers.Shift), NewScript);
        newFolderItem = Item("New _Folder…", null, NewFolder);
        renameItem = Item("_Rename…", new KeyGesture(Key.F2), () => Rename(Selected));
        deleteItem = Item($"_Move to {Trash.Name}…", Shortcuts.DeleteFileGesture, () => Delete(Selected));
        var menu = new ContextMenu { ItemsSource = new Control[] { openItem, new Separator(), newScriptItem, newFolderItem, new Separator(), renameItem, deleteItem } };
        menu.Opening += (_, e) =>
        {
            e.Cancel = Folder is null;
            UpdateMenu();
        };
        Tree.ContextMenu = menu;

        ToolTip.SetTip(NewScriptButton, $"New script ({Shortcuts.CommandName}+Shift+N)");
        NewScriptButton.Click += (_, _) => _ = NewScript();
        NewFolderButton.Click += (_, _) => _ = NewFolder();
        OpenFolderButton.Click += (_, _) => _ = window.OpenFolder();

        Tree.SelectionChanged += (_, _) => DescriptionText.Text = Selected is { } entry ? $"{entry.Name}\n{ProjectFolder.Describe(entry)}" : "";
        Tree.DoubleTapped += (_, e) =>
        {
            if (ItemAt(e.Source) is { Tag: ProjectEntry { IsFolder: false } entry })
                _ = OpenEntry(entry);
        };
        Tree.AddHandler(KeyDownEvent, OnTreeKey, RoutingStrategies.Tunnel);
        Tree.AddHandler(PointerPressedEvent, OnTreePressed, RoutingStrategies.Tunnel);
        Tree.AddHandler(PointerMovedEvent, OnTreeMoved, RoutingStrategies.Tunnel);
        Tree.AddHandler(PointerReleasedEvent, (_, _) => dragStart = null, RoutingStrategies.Tunnel);

        DragDrop.SetAllowDrop(this, true);
        DragDrop.SetAllowDrop(Tree, true);
        AddHandler(DragDrop.DragEnterEvent, OnDragOver);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DragLeaveEvent, (_, _) => MarkDrop(null, false));
        AddHandler(DragDrop.DropEvent, OnDrop);

        Open(null);
    }

    static MenuItem Item(string header, KeyGesture? gesture, Func<Task> action)
    {
        var item = new MenuItem { Header = header, InputGesture = gesture };
        item.Click += (_, _) => _ = action();
        return item;
    }

    ITrash Trash => window.Services.Trash;
    IDialogs Dialogs => window.Services.Dialogs;

    /// <summary>The project's folder; null when none is open.</summary>
    public string? Folder { get; private set; }

    public ProjectEntry? Selected => (Tree.SelectedItem as TreeViewItem)?.Tag as ProjectEntry;

    /// <summary>There is a folder, and it is not part of the built-in examples, which stay as they are.</summary>
    public bool CanChange => Folder is not null && !IsBuiltIn(Folder);

    bool IsBuiltIn(string folder) => DocumentSet.IsInside(Path.Combine(folder, "x"), window.Services.ExamplesFolder);

    /// <summary>Shows the folder (none for null) and follows its changes.</summary>
    public void Open(string? folder)
    {
        watcher?.Dispose();
        watcher = null;
        Folder = folder is null ? null : Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        expanded.Clear();
        Tree.Items.Clear();
        DescriptionText.Text = "";
        FolderName.Text = Folder is null ? "" : Path.GetFileName(Folder) is { Length: > 0 } name ? name : Folder;
        ToolTip.SetTip(FolderName, Folder);
        Refresh();
    }

    /// <summary>The window has closed: the folder is not watched any more.</summary>
    internal void Stop()
    {
        stopped = true;
        watcher?.Dispose();
        watcher = null;
    }

    // ---- The tree ------------------------------------------------------------------------------------------------

    /// <summary>Reads the folder again, with every expanded folder in it. What is still there keeps its place, its
    /// expansion and the selection.</summary>
    public void Refresh()
    {
        if (stopped)
            return;
        var there = Folder is not null && Directory.Exists(Folder);
        FolderBar.IsVisible = Folder is not null;
        Tree.IsVisible = there;
        EmptyPanel.IsVisible = !there;
        EmptyText.Text = Folder is null ? "No folder is open. Open a program, or a folder." : $"The folder {Folder} is not there any more.";
        NewScriptButton.IsEnabled = NewFolderButton.IsEnabled = there && CanChange;
        if (!there)
        {
            watcher?.Dispose();
            watcher = null;
            Tree.Items.Clear();
            return;
        }
        Sync(Tree.Items, Folder!);
        if (watcher is null)
        {
            watcher = new FolderWatcher(Folder!, WatchDelay);
            var mine = watcher;
            watcher.Changed += () => Dispatcher.UIThread.Post(() => { if (watcher == mine) Refresh(); });
        }
    }

    void Sync(ItemCollection items, string folder)
    {
        var entries = ProjectFolder.List(folder);
        var wanted = entries.ToHashSet();
        var kept = new Dictionary<ProjectEntry, TreeViewItem>();
        foreach (var item in items.OfType<TreeViewItem>().ToList())
        {
            if (item.Tag is ProjectEntry entry && wanted.Contains(entry))
                kept[entry] = item;
            else
                items.Remove(item);
        }
        for (var i = 0; i < entries.Count; i++)
        {
            if (!kept.TryGetValue(entries[i], out var item))
                items.Insert(i, item = NewItem(entries[i]));
            if (entries[i].IsFolder)
                SyncFolder(item, entries[i].Path);
        }
    }

    void SyncFolder(TreeViewItem item, string folder)
    {
        if (item.IsExpanded)
        {
            Sync(item.Items, folder);
            return;
        }
        // Closed: one empty item stands for what is inside, so that the row has an arrow.
        var full = ProjectFolder.List(folder).Count > 0;
        if (full && item.Items is [TreeViewItem { Tag: null }])
            return;
        item.Items.Clear();
        if (full)
            item.Items.Add(new TreeViewItem());
    }

    TreeViewItem NewItem(ProjectEntry entry)
    {
        var item = new TreeViewItem
        {
            Header = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Classes = { "projectRow" },
                Children =
                {
                    new Avalonia.Controls.Shapes.Path { Classes = { "icon", entry.IsFolder ? "open" : "new" } },
                    new TextBlock { Text = entry.Name },
                },
            },
            Tag = entry,
            IsExpanded = entry.IsFolder && expanded.Contains(entry.Path),
            Classes = { "exampleEntry" },
        };
        if (entry.IsFolder)
            item.PropertyChanged += (_, e) =>
            {
                if (e.Property != TreeViewItem.IsExpandedProperty)
                    return;
                if (item.IsExpanded)
                    expanded.Add(entry.Path);
                else
                    expanded.Remove(entry.Path);
                SyncFolder(item, entry.Path);
            };
        return item;
    }

    /// <summary>Selects a file or folder of the project, expanding the folders it is in.</summary>
    /// <returns>False when it is not in the tree.</returns>
    public bool Select(string path)
    {
        if (Folder is null || !DocumentSet.IsInside(path, Folder))
            return false;
        var items = Tree.Items;
        var at = Folder;
        TreeViewItem? found = null;
        foreach (var part in Path.GetRelativePath(Folder, path).Split(Path.DirectorySeparatorChar))
        {
            if (found is not null)
            {
                found.IsExpanded = true;
                items = found.Items;
            }
            at = Path.Combine(at, part);
            found = items.OfType<TreeViewItem>().FirstOrDefault(i => i.Tag is ProjectEntry e && e.Path == at);
            if (found is null)
                return false;
        }
        Tree.SelectedItem = found;
        found!.BringIntoView();
        return true;
    }

    /// <summary>The rows as they can be seen, for the tests: names, two spaces deeper in each folder.</summary>
    internal IReadOnlyList<string> Rows()
    {
        var rows = new List<string>();
        void Add(ItemCollection items, string indent)
        {
            foreach (var item in items.OfType<TreeViewItem>())
                if (item.Tag is ProjectEntry entry)
                {
                    rows.Add(indent + entry.Name);
                    if (item.IsExpanded)
                        Add(item.Items, indent + "  ");
                }
        }
        Add(Tree.Items, "");
        return rows;
    }

    static TreeViewItem? ItemAt(object? source) => (source as Visual)?.FindAncestorOfType<TreeViewItem>(includeSelf: true);

    /// <summary>The folder that new things go to: the one selected, or the one the selected file is in, or the
    /// project's.</summary>
    string TargetFolder => FolderOf(Selected);

    string FolderOf(ProjectEntry? entry) => entry is null ? Folder! : entry.IsFolder ? entry.Path : Path.GetDirectoryName(entry.Path)!;

    void UpdateMenu()
    {
        openItem.IsEnabled = Selected is { IsScript: true };
        newScriptItem.IsEnabled = newFolderItem.IsEnabled = CanChange;
        renameItem.IsEnabled = deleteItem.IsEnabled = CanChange && Selected is not null;
    }

    // ---- Keys ----------------------------------------------------------------------------------------------------

    void OnTreeKey(object? sender, KeyEventArgs e)
    {
        if (Selected is not { } entry)
            return;
        if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = true;
            if (entry.IsFolder)
                ((TreeViewItem)Tree.SelectedItem!).IsExpanded ^= true;
            else
                _ = OpenEntry(entry);
        }
        else if (e.Key == Key.F2 && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = true;
            _ = Rename(entry);
        }
        else if (Shortcuts.IsDeleteFile(e.Key, e.KeyModifiers))
        {
            e.Handled = true;
            _ = Delete(entry);
        }
    }

    // ---- Opening, making, renaming, deleting ---------------------------------------------------------------------

    /// <summary>A script opens in the editor; any other file is only named.</summary>
    internal async Task OpenEntry(ProjectEntry? entry)
    {
        if (entry is null or { IsFolder: true })
            return;
        if (!entry.IsScript)
            window.SetStatus($"{entry.Name}: only .bb files open in the editor. Drag it into a program to insert its path.");
        else if (await window.OpenDocument(entry.Path) is not null)
            window.FocusActiveEditor();
    }

    /// <summary>Asks for a name, writes the starter program under it and opens it.</summary>
    public async Task NewScript()
    {
        if (!await MayChange())
            return;
        var folder = TargetFolder;
        var typed = await Dialogs.AskName($"New script in {Path.GetFileName(folder)}", "", t => ProjectFolder.NameProblem(folder, ProjectFolder.ScriptName(t)));
        if (typed is null)
            return;
        var path = Path.Combine(folder, ProjectFolder.ScriptName(typed));
        if (!await Try(() =>
            {
                using var file = new FileStream(path, FileMode.CreateNew);    // never over a file that came meanwhile
                file.Write(System.Text.Encoding.Latin1.GetBytes(ProjectFolder.StarterScript));
            }))
            return;
        AfterChange(path);
        if (await window.OpenDocument(path) is not null)
            window.FocusActiveEditor();
    }

    /// <summary>Asks for a name and makes the folder.</summary>
    public async Task NewFolder()
    {
        if (!await MayChange())
            return;
        var folder = TargetFolder;
        var typed = await Dialogs.AskName($"New folder in {Path.GetFileName(folder)}", "", t => ProjectFolder.NameProblem(folder, t.Trim()));
        if (typed is null)
            return;
        var path = Path.Combine(folder, typed.Trim());
        if (await Try(() => Directory.CreateDirectory(path)))
            AfterChange(path);
    }

    /// <summary>Asks for the new name. The tabs of a renamed file, or of the files in a renamed folder, follow it.</summary>
    public async Task Rename(ProjectEntry? entry)
    {
        if (entry is null || !await MayChange())
            return;
        var folder = Path.GetDirectoryName(entry.Path)!;
        var typed = await Dialogs.AskName($"Rename {entry.Name}", entry.Name, t => ProjectFolder.NameProblem(folder, t.Trim(), entry.Name));
        if (typed is null || typed.Trim() == entry.Name)
            return;
        var path = Path.Combine(folder, typed.Trim());
        if (!await Try(() =>
            {
                if (entry.IsFolder)
                    Directory.Move(entry.Path, path);
                else
                    File.Move(entry.Path, path);
            }))
            return;
        foreach (var open in expanded.Where(p => p == entry.Path || DocumentSet.IsInside(p, entry.Path)).ToList())
        {
            expanded.Remove(open);
            expanded.Add(path + open[entry.Path.Length..]);
        }
        window.Documents.FileMoved(entry.Path, path);
        AfterChange(path);
    }

    /// <summary>Asks, then moves the file or folder to the system's trash. What cannot go there stays.</summary>
    public async Task Delete(ProjectEntry? entry)
    {
        if (entry is null || !await MayChange())
            return;
        var what = entry.IsFolder ? $"the folder {entry.Name} and everything in it" : entry.Name;
        var text = $"Move {what} to the {Trash.Name}?";
        if (window.Documents.HasChangesIn(entry.Path))
            text += " It has unsaved changes in an open tab; that tab stays open.";
        if (!await Dialogs.Confirm(text, $"Move to {Trash.Name}"))
            return;
        if (!await Try(() => Trash.Move(entry.Path)))
            return;
        window.Documents.FileDeleted(entry.Path);
        AfterChange(null);
        Tree.Focus();
    }

    /// <summary>Copies files and folders into a folder of the project. Asks about every file that is there already
    /// before it copies any.</summary>
    internal async Task CopyIn(IReadOnlyList<string> sources, string folder)
    {
        if (!await MayChange())
            return;
        var plan = CopyPlan.For(sources, folder);
        var problems = plan.Problems.ToList();
        var files = new List<PlannedCopy>();
        foreach (var file in plan.Files)
        {
            if (file.Clash && window.Documents.IsOpen(file.Target))
            {
                problems.Add($"{Path.GetFileName(file.Target)} is open in a tab, so it was not replaced. Close the tab first.");
                continue;
            }
            if (file.Clash)
            {
                var choice = await Dialogs.AskReplace(Path.GetFileName(file.Target), Path.GetFileName(Path.GetDirectoryName(file.Target)!));
                if (choice == ReplaceChoice.Cancel)
                    return;
                if (choice == ReplaceChoice.Skip)
                    continue;
            }
            files.Add(file);
        }

        var (copied, failures) = await Task.Run(() => plan.Copy(files));
        problems.AddRange(failures);
        if (copied > 0 || plan.Folders.Count > 0)
        {
            AfterChange(Path.Combine(folder, Path.GetFileName(Path.TrimEndingDirectorySeparator(sources[0]))));
            window.SetStatus($"Copied {copied} {(copied == 1 ? "file" : "files")} to {Path.GetFileName(folder)}.");
        }
        if (problems.Count > 0)
            await Dialogs.Message(string.Join("\n", problems));
    }

    /// <summary>Says why nothing can be changed: no folder is open, or it is part of the built-in examples.</summary>
    async Task<bool> MayChange()
    {
        if (CanChange)
            return true;
        if (Folder is null)
            window.SetStatus("Open a folder first: File > Open Folder…");
        else
            await Dialogs.Message("The built-in examples cannot be changed. Copy the folder to a place of your own first.");
        return false;
    }

    async Task<bool> Try(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception e) when (ProjectFolder.IsFileError(e))
        {
            Refresh();
            await Dialogs.Message(e.Message);
            return false;
        }
    }

    /// <summary>Shows a change made here at once (the watcher would take a moment), and has the program checked again:
    /// a file it includes may have come or gone.</summary>
    void AfterChange(string? select)
    {
        Refresh();
        if (select is not null)
            Select(select);
        window.ProgramModel.FilesChanged();
    }

    // ---- Dragging a file out -------------------------------------------------------------------------------------

    void OnTreePressed(object? sender, PointerPressedEventArgs e)
    {
        dragStart = null;
        var item = ItemAt(e.Source);
        if (item is null && e.Source is Visual source && source.FindAncestorOfType<Avalonia.Controls.Primitives.ScrollBar>(includeSelf: true) is null)
            Tree.SelectedItem = null;    // a click below the rows means the project's folder itself
        if (item?.Tag is ProjectEntry { IsFolder: false } entry && e.GetCurrentPoint(Tree).Properties.IsLeftButtonPressed)
            dragStart = (e, e.GetPosition(Tree), entry);
    }

    void OnTreeMoved(object? sender, PointerEventArgs e)
    {
        if (dragStart is not { } start)
            return;
        var moved = e.GetPosition(Tree) - start.At;
        if (Math.Abs(moved.X) < DragDistance && Math.Abs(moved.Y) < DragDistance)
            return;
        dragStart = null;
        _ = DragDrop.DoDragDropAsync(start.Press, DragData(start.Entry), DragDropEffects.Copy);
    }

    internal static DataTransfer DragData(ProjectEntry entry)
    {
        var data = new DataTransfer();
        data.Add(DataTransferItem.Create(AssetFormat, entry.Path));
        return data;
    }

    // ---- Dropping files in ---------------------------------------------------------------------------------------

    void OnDragOver(object? sender, DragEventArgs e)
    {
        var can = CanChange && e.DataTransfer.Contains(DataFormat.File);
        e.DragEffects = can ? e.DragEffects & DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
        MarkDrop(can ? DropRow(e.Source) : null, can);
    }

    void OnDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true;
        var folder = DropRow(e.Source)?.Tag is ProjectEntry entry ? entry.Path : Folder;
        MarkDrop(null, false);
        var paths = (e.DataTransfer.TryGetFiles() ?? []).Select(f => f.TryGetLocalPath()).OfType<string>().ToList();
        if (folder is null || !CanChange || paths.Count == 0)
        {
            e.DragEffects = DragDropEffects.None;
            return;
        }
        e.DragEffects = DragDropEffects.Copy;
        // Afterwards: a question must not hold up the program the files are dragged from.
        Dispatcher.UIThread.Post(() => _ = CopyIn(paths, folder));
    }

    /// <summary>The row of the folder a drop goes to: the one under the pointer, or the one the file under it is in;
    /// null for the project's own folder.</summary>
    static TreeViewItem? DropRow(object? source) =>
        ItemAt(source) is not { Tag: ProjectEntry entry } item ? null
        : entry.IsFolder ? item
        : item.Parent as TreeViewItem;

    void MarkDrop(TreeViewItem? item, bool over)
    {
        if (dropItem != item)
        {
            dropItem?.Classes.Remove("dropTarget");
            item?.Classes.Add("dropTarget");
            dropItem = item;
        }
        Tree.Classes.Set("dropTarget", over && item is null);
    }
}
