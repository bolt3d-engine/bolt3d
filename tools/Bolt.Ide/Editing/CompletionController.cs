namespace Bolt.Ide;

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaEdit.CodeCompletion;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using Bolt.Ide.Core;

/// <summary>The completion list of one editor. What is offered comes from <see cref="CompletionEngine"/>, in its order;
/// this class keeps the list, the selection and whether the list is open, and shows them in AvaloniaEdit's
/// <see cref="CompletionWindow"/>. Tab or Enter inserts the selected name, Esc closes, Up and Down move.</summary>
public sealed class CompletionController
{
    readonly TextArea textArea;
    readonly CommandCatalog catalog;
    readonly HelpLibrary help;
    CompletionWindow? window;
    CompletionResult? result;
    bool explicitRequest;   // opened by Ctrl+Space: an empty word still offers everything
    bool pushingSelection;

    public CompletionController(TextArea textArea, CommandCatalog catalog, HelpLibrary help)
    {
        this.textArea = textArea;
        this.catalog = catalog;
        this.help = help;
    }

    /// <summary>True exactly while the list is asked to be shown.</summary>
    public bool IsOpen => window is not null;

    /// <summary>What the list offers now, in the engine's order; empty when closed.</summary>
    public IReadOnlyList<CompletionItem> Items => result?.Items ?? [];

    public int SelectedIndex { get; private set; }

    /// <summary>The list as AvaloniaEdit shows it; null when closed.</summary>
    internal CompletionList? List => window?.CompletionList;

    /// <summary>After a change of the text or the caret: refreshes an open list, or opens one when a letter was just
    /// typed and the engine has something to offer.</summary>
    public void Update(string text, int caret, string file, Outline outline, bool letterTyped)
    {
        if (!IsOpen && !letterTyped)
            return;
        if (!IsOpen)
            explicitRequest = false;
        var found = CompletionEngine.At(text, caret, file, outline, catalog, explicitRequest);
        // An explicit list belongs to the word it was asked for: a new word (after a blank, say) closes it.
        if (explicitRequest && result is not null && found is not null && found.ReplaceStart != result.ReplaceStart)
            found = null;
        Show(found);
    }

    /// <summary>Ctrl+Space: everything that fits the word at the caret, even an empty one.</summary>
    public void Request(string text, int caret, string file, Outline outline)
    {
        explicitRequest = true;
        result = null;
        Show(CompletionEngine.At(text, caret, file, outline, catalog, explicitRequest: true));
    }

    /// <summary>The keys the open list takes; false (key not used) when it is closed.</summary>
    public bool HandleKey(Key key, KeyModifiers modifiers)
    {
        if (!IsOpen || modifiers != KeyModifiers.None || Items.Count == 0)
            return false;
        switch (key)
        {
            case Key.Tab or Key.Enter:
                Accept();
                return true;
            case Key.Escape:
                Close();
                return true;
            case Key.Down:
                Select((SelectedIndex + 1) % Items.Count);
                return true;
            case Key.Up:
                Select((SelectedIndex - 1 + Items.Count) % Items.Count);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Puts the selected name over the word being typed and closes the list.</summary>
    public void Accept()
    {
        if (result is null || Items.Count == 0)
            return;
        var item = Items[Math.Clamp(SelectedIndex, 0, Items.Count - 1)];
        var (start, length) = (result.ReplaceStart, result.ReplaceLength);
        Close();
        textArea.Document.Replace(start, length, item.Text);
    }

    public void Close()
    {
        var closing = window;
        window = null;
        result = null;
        closing?.Hide();
    }

    void Show(CompletionResult? found)
    {
        if (found is null)
        {
            Close();
            return;
        }
        // The same list again (the caret moved within the word): the selection stays.
        var keep = result is not null && result.Items.Select(i => i.Text).SequenceEqual(found.Items.Select(i => i.Text)) ? SelectedIndex : 0;
        result = found;
        var opening = window is null;
        if (opening)
        {
            window = new CompletionWindow(textArea) { CloseAutomatically = true };
            window.CompletionList.IsFiltering = false;   // the engine has filtered and ordered the list already
            var shown = window;
            window.Closed += (_, _) =>
            {
                if (window == shown)
                {
                    window = null;
                    result = null;
                }
            };
            window.CompletionList.SelectionChanged += (_, _) => OnListSelectionChanged(shown);
        }
        // The list box shows CompletionData, a plain list that tells nobody it changed: let go of it while it is filled.
        var list = window!.CompletionList;
        pushingSelection = true;
        list.ListBox.ItemsSource = null;
        pushingSelection = false;
        list.CompletionData.Clear();
        for (var i = 0; i < found.Items.Count; i++)
            list.CompletionData.Add(new Entry(this, found.Items[i], i));
        list.ListBox.ItemsSource = list.CompletionData;
        window.StartOffset = found.ReplaceStart;
        window.EndOffset = found.ReplaceStart + found.ReplaceLength;
        Select(keep);
        if (opening)
            window.Show();
    }

    void Select(int index)
    {
        SelectedIndex = index;
        if (window is null)
            return;
        pushingSelection = true;
        try
        {
            var list = window.CompletionList;
            list.SelectedItem = list.CompletionData[index];
            list.ScrollIntoView(list.CompletionData[index]);
        }
        finally
        {
            pushingSelection = false;
        }
    }

    /// <summary>The list's own choice (a click, or its matching as the caret moves) becomes the selection.</summary>
    void OnListSelectionChanged(CompletionWindow source)
    {
        if (pushingSelection || source != window || window.CompletionList.SelectedItem is not Entry entry || entry.Owner != this)
            return;
        if (entry.Index < Items.Count && ReferenceEquals(Items[entry.Index], entry.Item))
            SelectedIndex = entry.Index;
    }

    /// <summary>The word at the right of a row: "Bolt" for Bolt's own commands (from the catalog's origin), nothing for
    /// Blitz3D's commands, the kind for the rest.</summary>
    static string KindText(CompletionKind kind) => kind switch
    {
        CompletionKind.Keyword => "keyword",
        CompletionKind.Command => "",
        CompletionKind.BoltCommand => "Bolt",
        CompletionKind.UnimplementedCommand => "not implemented yet",
        CompletionKind.Function => "function",
        CompletionKind.Type => "type",
        CompletionKind.Field => "field",
        CompletionKind.Variable => "variable",
        CompletionKind.Constant => "constant",
        CompletionKind.Array => "array",
        CompletionKind.Label => "label",
        _ => "",
    };

    /// <summary>One line of the list: the name and the mark of its kind (style classes completionMark, and bolt for
    /// Bolt's own commands); the description is the signature and the first sentence of the command's help page.</summary>
    sealed class Entry(CompletionController owner, CompletionItem item, int index) : ICompletionData
    {
        public CompletionController Owner => owner;
        public CompletionItem Item => item;
        public int Index => index;

        public Avalonia.Media.IImage? Image => null;
        public string Text => item.Text;
        public double Priority => 0;

        // A new control each time: a control has one parent, and the list may show an item in more than one container.
        public object Content => new DockPanel
        {
            Children =
            {
                new TextBlock
                {
                    Text = KindText(item.Kind),
                    Classes = { "completionMark", item.Kind == CompletionKind.BoltCommand ? "bolt" : "kind" },
                    IsVisible = KindText(item.Kind).Length > 0,
                    VerticalAlignment = VerticalAlignment.Center,
                    [DockPanel.DockProperty] = Dock.Right,
                },
                new TextBlock { Text = item.Text, VerticalAlignment = VerticalAlignment.Center },
            },
        };

        public object? Description
        {
            get
            {
                var sentence = item.Kind is CompletionKind.Command or CompletionKind.BoltCommand or CompletionKind.UnimplementedCommand
                    ? owner.help.FirstSentence(item.Text)
                    : null;
                var text = string.Join("\n", new[] { item.Signature, sentence }.Where(s => !string.IsNullOrEmpty(s)));
                return text.Length == 0 ? null : new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Classes = { "completionDescription" } };
            }
        }

        /// <summary>A click in the list (the window has closed itself and names the word's span).</summary>
        public void Complete(TextArea area, ISegment completionSegment, EventArgs insertionRequestEventArgs) =>
            area.Document.Replace(completionSegment, item.Text);
    }
}
