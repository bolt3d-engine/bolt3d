namespace Bolt.Ide;

// Usings inside the namespace: see Program.cs (the engine's Bolt.Window, Bolt.Key… would win otherwise).
using Avalonia.Controls;
using Avalonia.Input;
using Bolt.Ide.Core;

/// <summary>The tree of tutorials, examples and demos. Selecting an entry shows its description (a tutorial's page opens
/// in the help pane); opening one gives a read-only built-in tab.</summary>
public partial class ExamplesPane : UserControl
{
    static readonly string[] KnownGroups = ["Tutorials", "Examples", "Demos"];

    readonly MainWindow window;
    readonly List<(string Group, List<ExampleEntry> Entries)> groups = [];
    readonly Dictionary<ExampleEntry, TreeViewItem> items = [];
    bool selecting;

    public ExamplesPane(MainWindow window)
    {
        InitializeComponent();
        this.window = window;

        var entries = window.Services.Examples;
        var names = KnownGroups.Concat(entries.Select(e => e.Group)).Distinct();
        foreach (var name in names)
        {
            var inGroup = entries.Where(e => e.Group == name).ToList();
            if (inGroup.Count == 0)
                continue;
            groups.Add((name, inGroup));
            var group = new TreeViewItem { Header = name, IsExpanded = true, FontWeight = Avalonia.Media.FontWeight.SemiBold };
            foreach (var entry in inGroup)
            {
                var item = new TreeViewItem { Header = entry.Title, Tag = entry, FontWeight = Avalonia.Media.FontWeight.Normal };
                items[entry] = item;
                group.Items.Add(item);
            }
            Tree.Items.Add(group);
        }
        Tree.IsVisible = groups.Count > 0;
        EmptyText.IsVisible = groups.Count == 0;

        Tree.SelectionChanged += (_, _) =>
        {
            if (!selecting && Tree.SelectedItem is TreeViewItem { Tag: ExampleEntry entry })
                Show(entry);
        };
        Tree.DoubleTapped += (_, _) => OpenSelected();
        Tree.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                OpenSelected();
            }
        };
    }

    public IReadOnlyList<string> Groups => groups.Select(g => g.Group).ToList();

    public IReadOnlyList<ExampleEntry> EntriesOf(string group) =>
        groups.FirstOrDefault(g => g.Group == group).Entries ?? [];

    /// <summary>Selects the entry and shows its description; a tutorial's page is shown in the help pane.</summary>
    public void Select(ExampleEntry entry)
    {
        selecting = true;
        try
        {
            if (items.TryGetValue(entry, out var item))
                Tree.SelectedItem = item;
        }
        finally
        {
            selecting = false;
        }
        Show(entry);
    }

    /// <summary>Opens the program read-only in a tab (a built-in example), selecting that tab; the focus goes to the editor.</summary>
    public async Task Open(ExampleEntry entry)
    {
        if (await window.Documents.Open(entry.Path, builtInExample: true) is not null)
            window.FocusActiveEditor();
    }

    void Show(ExampleEntry entry)
    {
        DescriptionText.Text = entry.Description;
        if (entry.Group == "Tutorials" && entry.HelpPageId is { } page)
        {
            if (!window.Services.Settings.ShowHelp)
                window.ShowPane(Pane.Help, true);
            window.HelpPane.Show(page);
        }
    }

    void OpenSelected()
    {
        if (Tree.SelectedItem is TreeViewItem { Tag: ExampleEntry entry })
            _ = Open(entry);
    }
}
