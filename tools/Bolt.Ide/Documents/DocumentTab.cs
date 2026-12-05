namespace Bolt.Ide;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;

/// <summary>One open file and the editor that shows it.</summary>
public sealed class DocumentTab
{
    public const string EditorFonts = "Cascadia Mono, Consolas, Menlo, DejaVu Sans Mono, monospace";
    public const string Latin1Only = "Only Latin-1 characters can be used in a .bb file";

    readonly TextBlock headerText = new() { VerticalAlignment = VerticalAlignment.Center };

    internal DocumentTab(string? path, string title, string text, bool readOnly, bool builtInExample, double fontSize)
    {
        Path = path;
        Title = title;
        IsReadOnly = readOnly;
        IsBuiltInExample = builtInExample;

        Editor = new TextEditor
        {
            Document = new TextDocument(text),
            ShowLineNumbers = true,
            FontFamily = new FontFamily(EditorFonts),
            FontSize = fontSize,
            IsReadOnly = readOnly,
        };
        Editor.Options.HighlightCurrentLine = true;
        Editor.Options.ConvertTabsToSpaces = false;
        Editor.TextArea.IndentationStrategy = new AvaloniaEdit.Indentation.DefaultIndentationStrategy();
        Editor.TextArea.TextEntering += OnTextEntering;
        Editor.TextArea.TextPasted += (_, _) => RemoveNonLatin1();
        Editor.Document.UndoStack.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(UndoStack.IsOriginalFile))
                OnModifiedChanged();
        };

        SaveCopyButton = new Button { Content = "Save a copy to edit", VerticalAlignment = VerticalAlignment.Center };
        SaveCopyButton.Click += (_, _) => SaveCopyRequested?.Invoke(this);
        ExampleBar = new Border
        {
            Classes = { "exampleBar" },
            Padding = new Thickness(8, 4),
            IsVisible = builtInExample,
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 12,
                Children = { new TextBlock { Text = "This is a built-in example.", VerticalAlignment = VerticalAlignment.Center }, SaveCopyButton },
            },
        };
        DockPanel.SetDock(ExampleBar, Dock.Top);

        var close = new Button { Content = "×", Padding = new Thickness(4, 0), Classes = { "closeTab" } };
        close.Click += (_, _) => CloseRequested?.Invoke(this);
        TabItem = new TabItem
        {
            Header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { headerText, close } },
            Content = new DockPanel { Children = { ExampleBar, Editor } },
            Tag = this,
        };
        UpdateHeader();
    }

    /// <summary>Full path; null until first saved.</summary>
    public string? Path { get; private set; }

    /// <summary>The file name, or <c>untitled-N.bb</c> when never saved.</summary>
    public string Title { get; private set; }

    /// <summary>The title as the tab shows it: with " *" when modified.</summary>
    public string Header => IsModified ? Title + " *" : Title;

    /// <summary>The text differs from what was last opened or saved (undoing back to it clears this).</summary>
    public bool IsModified => !Editor.Document.UndoStack.IsOriginalFile;

    public bool IsReadOnly { get; }
    public bool IsBuiltInExample { get; }
    public TextEditor Editor { get; }
    public string Text => Editor.Document.Text;

    internal TabItem TabItem { get; }
    internal Border ExampleBar { get; }
    internal Button SaveCopyButton { get; }

    internal event Action<DocumentTab>? SaveCopyRequested;
    internal event Action<DocumentTab>? CloseRequested;

    /// <summary>Modified or saved.</summary>
    internal event Action<DocumentTab>? StateChanged;

    /// <summary>A character above U+00FF was refused.</summary>
    internal event Action<DocumentTab>? NonLatin1Refused;

    internal void MarkSaved(string path)
    {
        Path = path;
        Title = System.IO.Path.GetFileName(path);
        Editor.Document.UndoStack.MarkAsOriginalFile();
        OnModifiedChanged();
    }

    void OnModifiedChanged()
    {
        UpdateHeader();
        StateChanged?.Invoke(this);
    }

    void UpdateHeader() => headerText.Text = Header;

    /// <summary>Typed text: characters Latin-1 cannot hold are dropped before they reach the document.</summary>
    void OnTextEntering(object? sender, TextInputEventArgs e)
    {
        if (e.Text is not { } text || FileText.FirstNonLatin1(text) < 0)
            return;
        var kept = new string(text.Where(c => c <= 'ÿ').ToArray());
        if (kept.Length == 0)
            e.Handled = true;
        else
            e.Text = kept;
        NonLatin1Refused?.Invoke(this);
    }

    /// <summary>After a paste (inside the paste's own undo step): removes every character Latin-1 cannot hold.</summary>
    void RemoveNonLatin1()
    {
        var document = Editor.Document;
        var text = document.Text;
        if (FileText.FirstNonLatin1(text) < 0)
            return;
        for (var i = text.Length - 1; i >= 0; i--)
            if (text[i] > 'ÿ')
                document.Remove(i, 1);
        NonLatin1Refused?.Invoke(this);
    }
}
