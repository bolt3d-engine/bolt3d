namespace Bolt.Ide;

// Usings inside the namespace: see Program.cs (the engine's Bolt.Window, Bolt.Key… would win otherwise).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Bolt.Ide.Core;

/// <summary>What a program printed, in order, errors in red. A line that names a source position in an existing file
/// (<see cref="OutputParser"/>) is underlined and a click on it goes there. Keeps the last
/// <see cref="OutputBuffer.MaxLines"/> lines. Used on the UI thread only.</summary>
public partial class OutputPane : UserControl
{
    sealed record Item(int Index, string Text, bool IsError, SourceLink? Link);

    readonly MainWindow window;
    readonly Dictionary<string, bool> fileExists = new(StringComparer.OrdinalIgnoreCase);
    OutputBuffer buffer = new();
    List<(string Text, bool IsError)>? snapshot;
    bool refreshQueued;

    public OutputPane(MainWindow window)
    {
        InitializeComponent();
        this.window = window;
        List.FontFamily = new FontFamily(DocumentTab.EditorFonts);
        List.ItemTemplate = new FuncDataTemplate<Item>((item, _) => item is null ? null : Row(item));
        List.Tapped += OnTapped;
    }

    /// <summary>The program's folder: a file name in a line without a folder is looked for there.</summary>
    public string WorkingDirectory { get; set; } = "";

    /// <summary>What the pane shows: first, when older lines were dropped, a line saying how many.</summary>
    public IReadOnlyList<(string Text, bool IsError)> Lines => snapshot ??= Snapshot();

    public void Clear()
    {
        buffer = new OutputBuffer();
        fileExists.Clear();
        Changed();
    }

    public void Append(string text, bool isError) => AppendRange([(text, isError)]);

    public void AppendRange(IEnumerable<(string Text, bool IsError)> lines)
    {
        foreach (var (text, isError) in lines)
            buffer.Add(text, isError);
        Changed();
    }

    /// <summary>The position the line at <paramref name="index"/> names, when it names one in a file that exists (or is
    /// open in a tab).</summary>
    public SourceLink? LinkAt(int index)
    {
        var lines = Lines;
        if ((uint)index >= (uint)lines.Count || !lines[index].Text.Contains(".bb", StringComparison.OrdinalIgnoreCase))
            return null;
        return OutputParser.Find(lines[index].Text, WorkingDirectory) is { } link && IsKnownFile(link.File) ? link : null;
    }

    /// <summary>A click on a line: goes to the position it names, if it names one.</summary>
    public void ActivateLine(int index)
    {
        if (LinkAt(index) is { } link)
            window.GoTo(link.File, link.Line, link.Column);
    }

    bool IsKnownFile(string file)
    {
        if (!fileExists.TryGetValue(file, out var exists))
            fileExists[file] = exists = File.Exists(file);
        return exists || window.Documents.Tabs.Any(t => string.Equals(t.Path, file, StringComparison.OrdinalIgnoreCase));
    }

    List<(string Text, bool IsError)> Snapshot()
    {
        var all = new List<(string Text, bool IsError)>(buffer.Lines.Count + 1);
        if (buffer.Dropped > 0)
            all.Add(($"… {buffer.Dropped} earlier lines not shown", false));
        all.AddRange(buffer.Lines);
        return all;
    }

    void Changed()
    {
        snapshot = null;
        if (refreshQueued)
            return;
        refreshQueued = true;
        Dispatcher.UIThread.Post(Refresh, DispatcherPriority.Background);
    }

    void Refresh()
    {
        refreshQueued = false;
        var lines = Lines;
        var items = new List<Item>(lines.Count);
        for (var i = 0; i < lines.Count; i++)
            items.Add(new Item(i, lines[i].Text, lines[i].IsError, LinkAt(i)));
        List.ItemsSource = items;
        if (items.Count > 0)
            List.ScrollIntoView(items.Count - 1);
    }

    static Control Row(Item item)
    {
        var text = new TextBlock { Text = item.Text, TextWrapping = TextWrapping.NoWrap, Tag = item };
        if (item.IsError)
            text.Foreground = Palette.Light.Error;
        if (item.Link is not null)
        {
            text.TextDecorations = TextDecorations.Underline;
            text.Cursor = new Cursor(StandardCursorType.Hand);
        }
        return text;
    }

    void OnTapped(object? sender, TappedEventArgs e)
    {
        if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext is Item item)
            ActivateLine(item.Index);
    }
}
