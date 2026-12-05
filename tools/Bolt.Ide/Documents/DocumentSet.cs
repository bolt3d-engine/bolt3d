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
    DocumentTab? active;

    internal DocumentSet(IDialogs dialogs, Settings settings)
    {
        this.dialogs = dialogs;
        this.settings = settings;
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
    /// A built-in example opens read-only and stays out of the recent files.</summary>
    /// <returns>The tab; null when the file cannot be read (the user is told why).</returns>
    public async Task<DocumentTab?> Open(string path, bool builtInExample = false)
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
            loaded.ReadOnly || builtInExample, builtInExample, settings.FontSize);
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
            Status?.Invoke(FileText.NotLatin1Notice);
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
            Status?.Invoke(FileText.NotLatin1Notice);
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

    /// <summary>Save As for a built-in example: the copy opens in an editable tab that takes the example's place.</summary>
    /// <returns>The new tab; null when cancelled or failed (the user is told why).</returns>
    public async Task<DocumentTab?> SaveCopyOfExample(DocumentTab tab)
    {
        var path = await dialogs.SaveFile(tab.Title);
        if (path is null)
            return null;
        path = System.IO.Path.GetFullPath(path);
        try
        {
            FileText.Write(path, tab.Text);
        }
        catch (Exception e) when (IsFileError(e))
        {
            await dialogs.Message(e.Message);
            return null;
        }

        if (Find(path) is { } stale && stale != tab)
            Remove(stale);
        var copy = new DocumentTab(path, System.IO.Path.GetFileName(path), tab.Text, false, false, settings.FontSize);
        settings.AddRecent(path);
        if (tabs.Contains(tab))
            Replace(tab, copy);
        else
            Add(copy);
        return copy;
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
