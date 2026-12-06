namespace Bolt.Ide;

// Usings inside the namespace: see Program.cs (the engine's Bolt.Window, Bolt.Key… would win otherwise).
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Bolt.Ide.Core;

/// <summary>The help pane: the page shown with back and forward, a search box, and "follow the cursor". It never opens a
/// browser or any program; an external link is text.</summary>
public partial class HelpPane : UserControl
{
    readonly MainWindow window;
    readonly HelpLibrary library;
    readonly List<HelpPage> history = [];
    readonly List<bool> shownByFollow = [];   // for each page of the history: put there by follow-the-cursor
    readonly HashSet<DocumentTab> hooked = [];
    int position = -1;
    IReadOnlyList<HelpSearchHit> hits = [];

    public HelpPane(MainWindow window)
    {
        InitializeComponent();
        this.window = window;
        library = window.Services.Help;
        MarkdownView.Catalog = window.Services.Catalog;
        MarkdownView.Look = window.Services.Look;

        BackButton.Click += (_, _) => Back();
        ForwardButton.Click += (_, _) => Forward();
        SearchBox.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) OnSearchChanged(); };
        SearchBox.AddHandler(KeyDownEvent, OnSearchKey, RoutingStrategies.Tunnel);
        SearchList.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<HelpSearchHit>((hit, _) => new TextBlock { Text = hit?.Title });
        SearchList.Tapped += (_, _) => { if (SearchList.SelectedItem is HelpSearchHit hit) OpenHit(hit); };
        AddHandler(KeyDownEvent, OnPaneKey, RoutingStrategies.Tunnel);
        window.Documents.Changed += HookTabs;
        FollowToggle.IsChecked = window.Services.Settings.FollowCursor;
        FollowToggle.IsCheckedChanged += (_, _) => window.Services.Settings.FollowCursor = FollowCursor;

        Show("index");
        HookTabs();
    }

    internal MainWindow Window => window;

    public string CurrentPageId => CurrentPage.Id;
    public HelpPage CurrentPage => history[position];
    public bool CanGoBack => position > 0;
    public bool CanGoForward => position < history.Count - 1;

    /// <summary>While on, the page of the command the caret is in is shown (without moving the focus). Kept in the
    /// settings.</summary>
    public bool FollowCursor
    {
        get => FollowToggle.IsChecked == true;
        set => FollowToggle.IsChecked = value;
    }

    /// <summary>The code text of a runnable block whose Run button was pressed.</summary>
    public event Action<string>? RunRequested;

    // ---- Pages ---------------------------------------------------------------------------------------------------

    /// <summary>Shows the page. When <paramref name="addToHistory"/> is false the page takes the place of the one shown
    /// in the history (back and forward stay as they were). The page already shown is not added again.</summary>
    public void Show(string pageId, bool addToHistory = true) => ShowPage(library.Get(pageId), addToHistory);

    internal void ShowPage(HelpPage page, bool addToHistory = true) => Place(page, addToHistory, byFollow: false);

    void Place(HelpPage page, bool addToHistory, bool byFollow)
    {
        ClearSearch();
        if (position < 0 || (addToHistory && !string.Equals(CurrentPage.Id, page.Id, StringComparison.OrdinalIgnoreCase)))
        {
            history.RemoveRange(position + 1, history.Count - position - 1);
            shownByFollow.RemoveRange(position + 1, shownByFollow.Count - position - 1);
            history.Add(page);
            shownByFollow.Add(byFollow);
            position++;
        }
        else
        {
            history[position] = page;
            shownByFollow[position] = byFollow;
        }
        Draw();
    }

    public void Back()
    {
        if (!CanGoBack)
            return;
        ClearSearch();
        position--;
        Draw();
    }

    public void Forward()
    {
        if (!CanGoForward)
            return;
        ClearSearch();
        position++;
        Draw();
    }

    /// <summary>F1: the page of a command or keyword, or the declaration of one of the program's functions, types or other
    /// symbols; the index with no word; else a page saying there is no help, with the search results for the word.</summary>
    public void ShowForWord(string word, DocumentTab tab)
    {
        word = word.Trim();
        if (word.Length == 0)
        {
            Show("index");
            return;
        }
        if (library.PageIdForWord(word) is { } id)
        {
            Show(id);
            return;
        }
        var symbols = window.ProgramModel.OutlineOf(tab).Symbols
            .Where(s => string.Equals(s.Name, word, StringComparison.OrdinalIgnoreCase))
            .OrderBy(s => s.Kind switch { SymbolKind.Function => 0, SymbolKind.Type => 1, _ => 2 })
            .ToList();
        if (symbols.Count > 0)
        {
            ShowPage(library.ForSymbol(symbols[0]));
            return;
        }
        ShowPage(NoHelp(word));
    }

    HelpPage NoHelp(string word)
    {
        var blocks = new List<Block> { new Paragraph([new TextRun($"There is no help for '{word}'.", false, false)]) };
        var found = library.Search(word);
        if (found.Count > 0)
        {
            blocks.Add(new Paragraph([new TextRun("Perhaps one of these:", false, false)]));
            blocks.Add(new ListBlock(false, found
                .Select(h => (IReadOnlyList<Block>)[new Paragraph([new LinkRun(h.Title, TargetOf(h.PageId))])]).ToList()));
        }
        return new HelpPage("nohelp:" + word, $"No help for '{word}'", null, blocks);
    }

    /// <summary>The link target that leads to the page: commands by name, written pages by relative path.</summary>
    static string TargetOf(string pageId) => pageId.Contains(':') ? pageId : pageId + ".md";

    /// <summary>Draws the page shown again. The view does so by itself when its theme changes.</summary>
    internal void Redraw()
    {
        if (position >= 0)
            Draw();
    }

    void Draw()
    {
        var page = CurrentPage;
        MarkdownView.Render(page, name => window.Services.Catalog.TryGet(name, out _), ActivateLink,
            code => OpenInNewTab(code), code => RunRequested?.Invoke(code), Classify);
        BackButton.IsEnabled = CanGoBack;
        ForwardButton.IsEnabled = CanGoForward;
    }

    HelpTargetKind Classify(string target) =>
        target.StartsWith("source:", StringComparison.OrdinalIgnoreCase)
            ? HelpTargetKind.Page
            : library.Resolve(CurrentPageId, target).Kind;

    // ---- Links ---------------------------------------------------------------------------------------------------

    /// <summary>What a click on a link does. A page is shown, an example opens read-only in a tab, a source place is
    /// gone to; an external address or a target that leads nowhere does nothing.</summary>
    public void ActivateLink(string target)
    {
        const string source = "source:";
        if (target.StartsWith(source, StringComparison.OrdinalIgnoreCase))
        {
            var spec = target[source.Length..];
            var bar = spec.LastIndexOf('|');
            if (bar > 0 && int.TryParse(spec[(bar + 1)..], out var line))
                window.GoTo(spec[..bar], line, 0);
            return;
        }
        var resolved = library.Resolve(CurrentPageId, target);
        switch (resolved.Kind)
        {
            case HelpTargetKind.Page:
                Show(resolved.Value);
                break;
            case HelpTargetKind.Example:
                _ = OpenExample(resolved.Value);
                break;
        }
    }

    async Task OpenExample(string path)
    {
        if (await window.Documents.Open(path, builtInExample: true) is not null)
            window.FocusActiveEditor();
    }

    void OpenInNewTab(string code)
    {
        var tab = window.Documents.New();
        tab.Editor.Document.Text = code;
        window.FocusActiveEditor();
    }

    // ---- Search --------------------------------------------------------------------------------------------------

    public string SearchText
    {
        get => SearchBox.Text ?? "";
        set => SearchBox.Text = value;
    }

    public IReadOnlyList<HelpSearchHit> SearchHits => hits;

    void OnSearchChanged()
    {
        hits = library.Search(SearchText);
        var searching = SearchText.Trim().Length > 0;
        SearchList.ItemsSource = hits;
        SearchList.IsVisible = searching;
        MarkdownView.IsVisible = !searching;
    }

    /// <summary>Opens the page of a search hit and clears the box.</summary>
    internal void OpenHit(HelpSearchHit hit)
    {
        ClearSearch();
        Show(hit.PageId);
    }

    void ClearSearch()
    {
        if (SearchText.Length == 0)
            return;
        SearchBox.Text = "";
    }

    void OnSearchKey(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;
        e.Handled = true;
        if (hits.Count > 0)
            OpenHit(hits[0]);
    }

    // ---- Keys ----------------------------------------------------------------------------------------------------

    void OnPaneKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = true;
            window.FocusActiveEditor();
        }
        else if (e.Key == Key.Left && e.KeyModifiers == KeyModifiers.Alt)
        {
            e.Handled = true;
            Back();
        }
        else if (e.Key == Key.Right && e.KeyModifiers == KeyModifiers.Alt)
        {
            e.Handled = true;
            Forward();
        }
    }

    // ---- Follow the cursor ---------------------------------------------------------------------------------------

    void HookTabs()
    {
        foreach (var tab in window.Documents.Tabs)
            if (hooked.Add(tab))
                tab.CurrentCallChanged += () => OnCurrentCallChanged(tab);
        hooked.RemoveWhere(t => !window.Documents.Tabs.Contains(t));
    }

    /// <summary>Shows the command's page. It takes the place of a page follow showed before; a page the user opened
    /// stays in the history, so Back returns to it. Nothing changes while the search box has text.</summary>
    void OnCurrentCallChanged(DocumentTab tab)
    {
        if (!FollowCursor || SearchText.Length > 0 || tab != window.Documents.Active || tab.CurrentCall is not { IsCommand: true } call)
            return;
        var id = library.PageIdForCommand(call.Name);
        if (!string.Equals(id, CurrentPageId, StringComparison.OrdinalIgnoreCase))
            Place(library.Get(id), addToHistory: !shownByFollow[position], byFollow: true);
    }
}
