namespace Bolt.Ide;

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Interactivity;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using Bolt.Ide.Core;

/// <summary>One open file and the editor that shows it.</summary>
public sealed class DocumentTab
{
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
        ToolTip.SetTip(SaveCopyButton, "Choose a place: the example's folder, with its media, is copied there and opened.");
        SaveCopyButton.Click += (_, _) => SaveCopyRequested?.Invoke(this);
        ExampleBar = new Border
        {
            Classes = { "exampleBar" },
            IsVisible = builtInExample,
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children = { new TextBlock { Text = "This is a built-in example.", VerticalAlignment = VerticalAlignment.Center }, SaveCopyButton },
            },
        };
        DockPanel.SetDock(ExampleBar, Dock.Top);

        var close = new Button { Content = "×", Classes = { "closeTab" } };
        close.Click += (_, _) => CloseRequested?.Invoke(this);
        TabItem = new TabItem
        {
            Header = new StackPanel { Orientation = Orientation.Horizontal, Classes = { "tabHeader" }, Children = { headerText, close } },
            Content = new DockPanel { Children = { ExampleBar, Editor } },
            Tag = this,
        };
        UpdateHeader();
    }

    /// <summary>Full path; null until first saved.</summary>
    public string? Path { get; private set; }

    /// <summary>The file name, or <c>untitled-N.bb</c> when never saved.</summary>
    public string Title { get; private set; }

    /// <summary>The title as the tab shows it: with " *" when modified. A built-in example, whose file is always
    /// <c>main.bb</c>, shows its folder's name too.</summary>
    public string Header => ShownName + (IsModified ? " *" : "");

    string ShownName => IsBuiltInExample && Title == "main.bb"
        ? $"{System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(Path))}/{Title}"
        : Title;

    /// <summary>The text differs from what was last opened or saved (undoing back to it clears this).</summary>
    public bool IsModified => !Editor.Document.UndoStack.IsOriginalFile;

    public bool IsReadOnly { get; }
    public bool IsBuiltInExample { get; }

    /// <summary>The status line's answer to Save on a read-only tab: why it is read-only.</summary>
    internal string ReadOnlyNotice { get; init; } = FileText.NotLatin1Notice;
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

    // ---- Editor intelligence (attached by the window: highlighting, completion, hints, error underlines) ----------

    ProgramModel? model;
    CompletionController? completion;
    ParameterHint? hint;
    ErrorMarkers? markers;
    IReadOnlySet<string> programNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    bool updatePending, letterTyped, swallowSpace;

    /// <summary>The command or function call the caret is in; updated on caret moves and text changes.</summary>
    public CallInfo? CurrentCall { get; private set; }

    public event Action? CurrentCallChanged;

    public bool IsCompletionOpen => completion?.IsOpen ?? false;
    public IReadOnlyList<CompletionItem> CompletionItems => completion?.Items ?? [];

    /// <summary>The completion list as shown; null when closed.</summary>
    internal AvaloniaEdit.CodeCompletion.CompletionList? CompletionList => completion?.List;
    public bool IsHintOpen => hint?.IsOpen ?? false;
    public string HintText => hint?.Text ?? "";
    public int HintBoldStart => hint?.BoldStart ?? 0;
    public int HintBoldLength => hint?.BoldLength ?? 0;

    /// <summary>The problems underlined in this tab: those of its program's last check that are in its own file.</summary>
    public IReadOnlyList<Diagnostic> ShownDiagnostics => markers?.Shown ?? [];

    /// <summary>The lines (1-based) with a problem mark in the left margin.</summary>
    public IReadOnlyList<int> MarkedLines => markers?.MarkedLines ?? [];

    /// <summary>Letters, digits and '_' on both sides of the caret; "" when there are none.</summary>
    public string WordAtCaret()
    {
        var document = Editor.Document;
        var caret = Editor.CaretOffset;
        var start = caret;
        while (start > 0 && IsWordChar(document.GetCharAt(start - 1))) start--;
        var end = caret;
        while (end < document.TextLength && IsWordChar(document.GetCharAt(end))) end++;
        return document.GetText(start, end - start);
    }

    static bool IsWordChar(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_';

    /// <summary>Once, when the window takes the tab: colours, completion, the parameter hint and the underlines.</summary>
    internal void AttachEditing(ProgramModel programModel, HelpLibrary help)
    {
        if (model is not null)
            return;
        model = programModel;
        var textArea = Editor.TextArea;
        textArea.TextView.LineTransformers.Add(new Highlighter(model.Catalog, () => programNames, () => Palette.For(Editor.ActualThemeVariant)));
        markers = new ErrorMarkers(textArea);
        completion = new CompletionController(textArea, model.Catalog, help);
        hint = new ParameterHint(textArea);

        textArea.AddHandler(InputElement.KeyDownEvent, OnEditorKeyDown, RoutingStrategies.Tunnel);
        textArea.AddHandler(InputElement.KeyUpEvent, (_, _) => swallowSpace = false, RoutingStrategies.Tunnel);
        textArea.TextEntered += (_, e) =>
        {
            if (e.Text is { Length: > 0 } text && char.IsAsciiLetter(text[^1]))
                letterTyped = true;
            ScheduleUpdate();
        };
        Editor.Document.TextChanged += (_, _) => ScheduleUpdate();
        textArea.Caret.PositionChanged += (_, _) => ScheduleUpdate();
        Editor.ActualThemeVariantChanged += (_, _) => textArea.TextView.Redraw();
        ScheduleUpdate();
    }

    internal void ShowDiagnostics(IReadOnlyList<Diagnostic> diagnostics) => markers?.Show(diagnostics);

    /// <summary>The tab is no longer shown: its completion list and hint go.</summary>
    internal void ClosePopups()
    {
        completion?.Close();
        hint?.Close();
    }

    /// <summary>One update for any number of changes made before the UI thread is next free.</summary>
    void ScheduleUpdate()
    {
        if (updatePending)
            return;
        updatePending = true;
        Dispatcher.UIThread.Post(() => { if (updatePending) UpdateNow(); });
    }

    /// <summary>The call context, the hint and the completion list for the current text and caret.</summary>
    void UpdateNow()
    {
        updatePending = false;
        if (model is null)
            return;
        var text = Text;
        var caret = Editor.CaretOffset;
        var outline = model.OutlineOf(this);
        UpdateProgramNames(outline);

        var call = CallContext.At(text, caret, outline, model.Catalog);
        if (!SameCall(call, CurrentCall))
        {
            CurrentCall = call;
            CurrentCallChanged?.Invoke();
        }
        var typed = letterTyped;
        letterTyped = false;
        if (TopLevel.GetTopLevel(Editor) is null)
        {
            ClosePopups();    // a tab not shown (another is selected) shows no popup
            return;
        }
        if (!IsReadOnly)
            completion!.Update(text, caret, model.FileOf(this), outline, typed);

        // After the list: AvaloniaEdit closes a popup opened after another when that one closes (their key handlers
        // are a stack), so the hint is put right last.
        var (line, statement) = StatementAt(text, caret);
        hint!.Update(call, line, statement);
    }

    static bool SameCall(CallInfo? a, CallInfo? b) =>
        a is null ? b is null : b is not null && a.Name == b.Name && a.Signature == b.Signature && a.ParameterIndex == b.ParameterIndex;

    /// <summary>The caret's line (1-based) and which statement of it the caret is in (the ':' before it outside strings).</summary>
    static (int Line, int Statement) StatementAt(string text, int caret)
    {
        var line = 1;
        var lineStart = 0;
        for (var i = text.IndexOf('\n'); i >= 0 && i < caret; i = text.IndexOf('\n', i + 1))
        {
            line++;
            lineStart = i + 1;
        }
        var statement = 0;
        var inString = false;
        for (var i = lineStart; i < caret; i++)
        {
            var c = text[i];
            if (c == '"') inString = !inString;
            else if (!inString && c == ';') break;
            else if (!inString && c == ':') statement++;
        }
        return (line, statement);
    }

    /// <summary>The program's functions and types, coloured by the highlighter; the view is redrawn when they change.</summary>
    void UpdateProgramNames(Outline outline)
    {
        var names = new HashSet<string>(
            outline.Symbols.Where(s => s.Kind is SymbolKind.Function or SymbolKind.Type).Select(s => s.Name), StringComparer.OrdinalIgnoreCase);
        if (names.SetEquals(programNames))
            return;
        programNames = names;
        Editor.TextArea.TextView.Redraw();
    }

    void OnEditorKeyDown(object? sender, KeyEventArgs e)
    {
        if (updatePending)
            UpdateNow();    // the keys act on what the user sees after everything typed so far
        if (e.Key == Key.Space && e.KeyModifiers == KeyModifiers.Control)
        {
            e.Handled = true;
            swallowSpace = true;    // some platforms also send the space as text
            if (!IsReadOnly && model is not null)
                completion!.Request(Text, Editor.CaretOffset, model.FileOf(this), model.OutlineOf(this));
            return;
        }
        if (completion!.HandleKey(e.Key, e.KeyModifiers))
        {
            e.Handled = true;
            if (!completion.IsOpen)
                ScheduleUpdate();    // closing the list may have taken the hint with it
        }
        else if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None && hint!.Dismiss())
            e.Handled = true;
    }

    internal void MarkSaved(string path)
    {
        Path = path;
        Title = System.IO.Path.GetFileName(path);
        Editor.Document.UndoStack.MarkAsOriginalFile();
        OnModifiedChanged();
    }

    /// <summary>The file has another name or place now; the text and its changes stay as they are.</summary>
    internal void MovedTo(string path)
    {
        Path = path;
        Title = System.IO.Path.GetFileName(path);
        UpdateHeader();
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
        if (swallowSpace && e.Text == " ")
        {
            e.Handled = true;    // the text a platform sends with Ctrl+Space
            return;
        }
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
