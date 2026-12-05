namespace Bolt.Ide;

// Usings inside the namespace: see Program.cs (the engine's Bolt.Window, Bolt.Key… would win otherwise).
using System.Collections.ObjectModel;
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
    /// <summary>A class, not a record: two equal lines are still two items.</summary>
    sealed class Item(string text, bool isError, SourceLink? link)
    {
        public string Text => text;
        public bool IsError => isError;
        public SourceLink? Link => link;
    }

    readonly MainWindow window;
    readonly Dictionary<string, bool> fileExists = new(StringComparer.OrdinalIgnoreCase);
    readonly List<Item> shown = [];                         // the lines kept, oldest first (not the "earlier lines" line)
    OutputBuffer buffer = new();
    ObservableCollection<Item> display = [];                // [notice] + shown, what the list shows
    List<(string Text, bool IsError)>? snapshot;
    bool hasNotice, scrollQueued;

    public OutputPane(MainWindow window)
    {
        InitializeComponent();
        this.window = window;
        List.FontFamily = new FontFamily(DocumentTab.EditorFonts);
        List.ItemTemplate = new FuncDataTemplate<Item>((item, _) => item is null ? null : Row(item));
        List.ItemsSource = display;
        List.Tapped += OnTapped;
        List.AddHandler(ScrollViewer.ScrollChangedEvent, OnScrollChanged);
        ActualThemeVariantChanged += (_, _) => Rebuild();
    }

    /// <summary>The program's folder: a file name in a line without a folder is looked for there.</summary>
    public string WorkingDirectory { get; set; } = "";

    /// <summary>True while the view is at its end (new lines scroll into view); false once the user scrolled up.</summary>
    public bool FollowsEnd { get; private set; } = true;

    /// <summary>What the pane shows: first, when older lines were dropped, a line saying how many.</summary>
    public IReadOnlyList<(string Text, bool IsError)> Lines => snapshot ??= Snapshot();

    public void Clear()
    {
        buffer = new OutputBuffer();
        fileExists.Clear();
        shown.Clear();
        snapshot = null;
        hasNotice = false;
        FollowsEnd = true;
        display = [];
        List.ItemsSource = display;
    }

    public void Append(string text, bool isError) => AppendRange([(text, isError)]);

    public void AppendRange(IEnumerable<(string Text, bool IsError)> lines)
    {
        var dropped = false;
        var added = new List<Item>();
        foreach (var (text, isError) in lines)
        {
            var item = new Item(text, isError, FindLink(text));
            if (shown.Count == OutputBuffer.MaxLines)
            {
                shown.RemoveAt(0);
                dropped = true;
            }
            shown.Add(item);
            buffer.Add(text, isError);
            added.Add(item);
        }
        snapshot = null;
        var follow = FollowsEnd;
        var view = List.FindDescendantOfType<ScrollViewer>();
        if (dropped || hasNotice)
        {
            // The list is rebuilt from the items already made: no line is parsed again.
            var offset = view?.Offset ?? default;
            Rebuild();
            if (!follow && view is not null)
                Dispatcher.UIThread.Post(() => view.Offset = offset, DispatcherPriority.Background);
        }
        else
            foreach (var item in added)
                display.Add(item);
        if (follow && display.Count > 0 && !scrollQueued)
        {
            // After the layout pass that makes room for the new lines.
            scrollQueued = true;
            Dispatcher.UIThread.Post(ScrollToEnd, DispatcherPriority.Background);
        }
    }

    void ScrollToEnd()
    {
        scrollQueued = false;
        if (FollowsEnd && display.Count > 0)
            List.ScrollIntoView(display.Count - 1);
    }

    /// <summary>The position the line at <paramref name="index"/> names, when it names one in a file that exists (or is
    /// open in a tab). Worked out once, when the line arrived.</summary>
    public SourceLink? LinkAt(int index)
    {
        var offset = hasNotice ? 1 : 0;
        return index >= offset && index - offset < shown.Count ? shown[index - offset].Link : null;
    }

    /// <summary>A click on a line: goes to the position it names, if it names one.</summary>
    public void ActivateLine(int index)
    {
        if (LinkAt(index) is { } link)
            window.GoTo(link.File, link.Line, link.Column);
    }

    SourceLink? FindLink(string text)
    {
        if (!text.Contains(".bb", StringComparison.OrdinalIgnoreCase))
            return null;
        return OutputParser.Find(text, WorkingDirectory) is { } link && IsKnownFile(link.File) ? link : null;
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

    /// <summary>A new list from the items kept (a fresh notice first when lines were dropped).</summary>
    void Rebuild()
    {
        hasNotice = buffer.Dropped > 0;
        var all = new List<Item>(shown.Count + 1);
        if (hasNotice)
            all.Add(new Item($"… {buffer.Dropped} earlier lines not shown", false, null));
        all.AddRange(shown);
        display = new ObservableCollection<Item>(all);
        List.ItemsSource = display;
    }

    Control Row(Item item)
    {
        var text = new TextBlock { Text = item.Text, TextWrapping = TextWrapping.NoWrap };
        if (item.IsError)
            text.Foreground = Palette.For(ActualThemeVariant).Error;
        if (item.Link is not null)
        {
            text.TextDecorations = TextDecorations.Underline;
            text.Cursor = new Cursor(StandardCursorType.Hand);
        }
        return text;
    }

    /// <summary>The user scrolling away from the end stops the pane following; reaching the end again resumes it. A
    /// change of the content's size alone (lines arriving) says nothing about where the user is.</summary>
    void OnScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (e.Source is not ScrollViewer view || (e.OffsetDelta.Y == 0 && e.ViewportDelta.Y == 0))
            return;
        FollowsEnd = view.Offset.Y + view.Viewport.Height >= view.Extent.Height - 2;
    }

    void OnTapped(object? sender, TappedEventArgs e)
    {
        if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext is Item item)
            ActivateLine(display.IndexOf(item));
    }
}
