namespace Bolt.Ide;

using Bolt.Ide.Core;

/// <summary>The open tabs and the file operations on them. Dialogs come from <see cref="IDialogs"/>; recent files and
/// the font size are kept in the settings.</summary>
public sealed class DocumentSet
{
    public const double MinFontSize = 8, MaxFontSize = 40;

    readonly List<DocumentTab> tabs = [];
    readonly IDialogs dialogs;
    readonly Settings settings;
    readonly string? examplesFolder;
    DocumentTab? active;

    /// <param name="examplesFolder">The built-in examples: nothing is saved inside it. Null: there is none.</param>
    internal DocumentSet(IDialogs dialogs, Settings settings, string? examplesFolder = null)
    {
        this.dialogs = dialogs;
        this.settings = settings;
        this.examplesFolder = examplesFolder;
    }

    public const string ExamplesFolderRefused = "Choose a folder outside the built-in examples.";

    /// <returns>The message saying the file is open in another tab.</returns>
    public static string OpenInAnotherTab(string path) =>
        $"{System.IO.Path.GetFileName(path)} is open in another tab. Close it or choose another name.";

    /// <summary>The file is inside the folder (or one of its subfolders); paths compared ignoring case.</summary>
    public static bool IsInside(string file, string? folder)
    {
        if (string.IsNullOrEmpty(folder))
            return false;
        var root = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(folder)) + System.IO.Path.DirectorySeparatorChar;
        return System.IO.Path.GetFullPath(file).StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

    public IReadOnlyList<DocumentTab> Tabs => tabs;

    public DocumentTab? Active
    {
        get => active;
        set
        {
            if (value == active || (value is not null && !tabs.Contains(value)))
                return;
            active = value;
            Changed?.Invoke();
        }
    }

    /// <summary>Tabs added, removed, selected, modified or saved.</summary>
    public event Action? Changed;

    /// <summary>A line for the status bar.</summary>
    public event Action<string>? Status;

    /// <summary>An example was copied for the user to change: the new folder, and the file in it that is open now.</summary>
    internal event Action<string, string>? ExampleCopied;

    /// <summary>Of every tab, 8..40; kept in the settings.</summary>
    public double FontSize
    {
        get => settings.FontSize;
        set
        {
            var size = Math.Clamp(value, MinFontSize, MaxFontSize);
            settings.FontSize = size;
            foreach (var tab in tabs)
                tab.Editor.FontSize = size;
        }
    }

    /// <summary>An empty tab, <c>untitled-N.bb</c> with the lowest N not in use.</summary>
    public DocumentTab New()
    {
        var n = 1;
        while (tabs.Any(t => t.Path is null && t.Title == UntitledName(n)))
            n++;
        return Add(new DocumentTab(null, UntitledName(n), "", false, false, settings.FontSize));
    }

    /// <summary>Opens the file in a new tab, or selects the tab that has it open already (paths compared ignoring case).
    /// A built-in example opens read-only and stays out of the recent files; <paramref name="readOnly"/> opens any other
    /// file read-only (with no "save a copy" bar).</summary>
    /// <returns>The tab; null when the file cannot be read (the user is told why).</returns>
    public async Task<DocumentTab?> Open(string path, bool builtInExample = false, bool readOnly = false)
    {
        var fullPath = System.IO.Path.GetFullPath(path);
        if (Find(fullPath) is { } open)
        {
            Active = open;
            return open;
        }

        FileText.Loaded loaded;
        try
        {
            loaded = FileText.Read(fullPath);
        }
        catch (Exception e) when (IsFileError(e))
        {
            await dialogs.Message(e.Message);
            return null;
        }

        // The empty untitled tab the window starts with makes way for the first file opened.
        var replaced = tabs is [{ Path: null, IsModified: false, Text: "" } pristine] ? pristine : null;
        var tab = new DocumentTab(fullPath, System.IO.Path.GetFileName(fullPath), loaded.Text,
            loaded.ReadOnly || builtInExample || readOnly, builtInExample, settings.FontSize)
        {
            ReadOnlyNotice = loaded.ReadOnly ? FileText.NotLatin1Notice : ReadOnlyFileNotice,
        };
        if (!builtInExample)
            settings.AddRecent(fullPath);
        if (replaced is not null)
            Replace(replaced, tab);
        else
            Add(tab);
        if (loaded.Notice is not null)
            Status?.Invoke(loaded.Notice);
        return tab;
    }

    /// <summary>Writes the tab to its file; a tab never saved asks where (Save As). A built-in example asks for a copy
    /// instead (<see cref="SaveCopyOfExample"/>).</summary>
    /// <returns>False when cancelled or failed (the user is told why).</returns>
    public async Task<bool> Save(DocumentTab tab)
    {
        if (tab.IsBuiltInExample)
            return await SaveCopyOfExample(tab) is not null;
        if (tab.IsReadOnly)
        {
            Status?.Invoke(tab.ReadOnlyNotice);
            return false;
        }
        return tab.Path is null ? await SaveAs(tab) : await WriteTo(tab, tab.Path);
    }

    /// <returns>False when cancelled or failed (the user is told why).</returns>
    public async Task<bool> SaveAs(DocumentTab tab)
    {
        if (tab.IsBuiltInExample)
            return await SaveCopyOfExample(tab) is not null;
        if (tab.IsReadOnly)
        {
            Status?.Invoke(tab.ReadOnlyNotice);
            return false;
        }
        var path = await dialogs.SaveFile(tab.Title);
        return path is not null && await WriteTo(tab, path);
    }

    /// <summary>Asks first when the tab is modified.</summary>
    /// <returns>False when the user cancelled (or the save they asked for failed).</returns>
    public async Task<bool> Close(DocumentTab tab)
    {
        if (!tabs.Contains(tab) || !await SettleChanges(tab))
            return false;
        Remove(tab);
        return true;
    }

    /// <summary>Asks about every modified tab first; closes them all only when none was cancelled.</summary>
    /// <returns>False when the user cancelled (or a save they asked for failed): then no tab is closed.</returns>
    public async Task<bool> CloseAll()
    {
        foreach (var tab in tabs.ToList())
        {
            if (!tab.IsModified)
                continue;
            Active = tab;
            if (!await SettleChanges(tab))
                return false;
        }
        foreach (var tab in tabs.ToList())
            Remove(tab);
        return true;
    }

    /// <summary>Save and Save As for a built-in example: asks for a place and copies the example's whole folder there (its
    /// program, sources and media), under another name when one like it is there already. The copy of the tab's file
    /// takes the example's place in an editable tab.</summary>
    /// <returns>The new tab; null when cancelled or failed (the user is told why).</returns>
    public async Task<DocumentTab?> SaveCopyOfExample(DocumentTab tab)
    {
        var source = ExampleCopy.ProgramFolder(tab.Path!);
        if (await dialogs.OpenFolder($"Save a copy of {System.IO.Path.GetFileName(source)} in") is not { } place)
            return null;
        string target, path;
        try
        {
            target = ExampleCopy.FreeTarget(source, place);
            if (IsInside(target, examplesFolder))
            {
                await dialogs.Message(ExamplesFolderRefused);
                return null;
            }
            ExampleCopy.Copy(source, target);
            path = System.IO.Path.Combine(target, System.IO.Path.GetRelativePath(source, tab.Path!));
        }
        catch (Exception e) when (IsFileError(e))
        {
            await dialogs.Message(e.Message);
            return null;
        }

        var copy = new DocumentTab(path, System.IO.Path.GetFileName(path), tab.Text, false, false, settings.FontSize);
        settings.AddRecent(path);
        if (tabs.Contains(tab))
            Replace(tab, copy);
        else
            Add(copy);
        ExampleCopied?.Invoke(target, path);
        Status?.Invoke($"Copied to {target}");
        return copy;
    }

    /// <summary>A file, or a folder with the files in it, was renamed: its tabs and recent files follow.</summary>
    internal void FileMoved(string from, string to)
    {
        string? New(string? path) => path is not null && IsAt(path, from) ? to + path[from.Length..] : null;
        foreach (var tab in tabs)
            if (New(tab.Path) is { } path)
                tab.MovedTo(path);
        for (var i = 0; i < settings.RecentFiles.Count; i++)
            settings.RecentFiles[i] = New(settings.RecentFiles[i]) ?? settings.RecentFiles[i];
        Changed?.Invoke();
    }

    /// <summary>A file, or a folder with the files in it, was deleted: its tabs close, except those with unsaved changes,
    /// which may be all that is left of the text.</summary>
    internal void FileDeleted(string path)
    {
        foreach (var tab in tabs.Where(t => t.Path is not null && !t.IsModified && IsAt(t.Path, path)).ToList())
            Remove(tab);
        settings.RecentFiles.RemoveAll(f => IsAt(f, path));
        Changed?.Invoke();
    }

    /// <summary>A tab has unsaved changes to the file, or to a file in the folder.</summary>
    internal bool HasChangesIn(string path) => tabs.Any(t => t.Path is not null && t.IsModified && IsAt(t.Path, path));

    internal bool IsOpen(string file) => Find(System.IO.Path.GetFullPath(file)) is not null;

    static bool IsAt(string file, string path) => string.Equals(file, path, StringComparison.OrdinalIgnoreCase) || IsInside(file, path);

    const string ReadOnlyFileNotice = "This file is open read-only.";

    /// <summary>Refuses (and says why) a file another tab has open, which would be overwritten under it, and a file
    /// inside the built-in examples.</summary>
    async Task<bool> MayWrite(DocumentTab tab, string fullPath)
    {
        if (Find(fullPath) is { } other && other != tab)
        {
            await dialogs.Message(OpenInAnotherTab(fullPath));
            return false;
        }
        if (IsInside(fullPath, examplesFolder))
        {
            await dialogs.Message(ExamplesFolderRefused);
            return false;
        }
        return true;
    }

    static string UntitledName(int n) => $"untitled-{n}.bb";

    static bool IsFileError(Exception e) =>
        e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException;

    DocumentTab? Find(string fullPath) =>
        tabs.FirstOrDefault(t => t.Path is not null && string.Equals(t.Path, fullPath, StringComparison.OrdinalIgnoreCase));

    /// <returns>True when the tab may close: unmodified, saved, or the changes discarded.</returns>
    async Task<bool> SettleChanges(DocumentTab tab)
    {
        if (!tab.IsModified)
            return true;
        return await dialogs.AskSaveChanges(tab.Title) switch
        {
            SaveChoice.Discard => true,
            SaveChoice.Save => await Save(tab),
            _ => false,
        };
    }

    async Task<bool> WriteTo(DocumentTab tab, string path)
    {
        path = System.IO.Path.GetFullPath(path);
        if (!await MayWrite(tab, path))
            return false;
        try
        {
            FileText.Write(path, tab.Text);
        }
        catch (Exception e) when (IsFileError(e))
        {
            await dialogs.Message(e.Message);
            return false;
        }
        tab.MarkSaved(path);
        settings.AddRecent(path);
        Changed?.Invoke();
        return true;
    }

    DocumentTab Add(DocumentTab tab)
    {
        Hook(tab);
        tabs.Add(tab);
        active = tab;
        Changed?.Invoke();
        return tab;
    }

    void Replace(DocumentTab old, DocumentTab tab)
    {
        Hook(tab);
        Unhook(old);
        tabs[tabs.IndexOf(old)] = tab;
        active = tab;
        Changed?.Invoke();
    }

    void Remove(DocumentTab tab)
    {
        var index = tabs.IndexOf(tab);
        Unhook(tab);
        tabs.RemoveAt(index);
        if (active == tab)
            active = tabs.Count == 0 ? null : tabs[Math.Min(index, tabs.Count - 1)];
        Changed?.Invoke();
    }

    void Hook(DocumentTab tab)
    {
        tab.StateChanged += OnTabStateChanged;
        tab.NonLatin1Refused += OnNonLatin1Refused;
        tab.SaveCopyRequested += OnSaveCopyRequested;
        tab.CloseRequested += OnCloseRequested;
    }

    void Unhook(DocumentTab tab)
    {
        tab.StateChanged -= OnTabStateChanged;
        tab.NonLatin1Refused -= OnNonLatin1Refused;
        tab.SaveCopyRequested -= OnSaveCopyRequested;
        tab.CloseRequested -= OnCloseRequested;
    }

    void OnTabStateChanged(DocumentTab tab) => Changed?.Invoke();
    void OnNonLatin1Refused(DocumentTab tab) => Status?.Invoke(DocumentTab.Latin1Only);
    void OnSaveCopyRequested(DocumentTab tab) => _ = SaveCopyOfExample(tab);
    void OnCloseRequested(DocumentTab tab) => _ = Close(tab);
}
