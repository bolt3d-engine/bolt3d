namespace Bolt.Ide;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Media;
using AvaloniaEdit.CodeCompletion;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;
using Bolt.Ide.Core;

/// <summary>The signature of the call the caret is in, above the caret's line, with the current parameter in bold.
/// Shown in AvaloniaEdit's <see cref="InsightWindow"/>; this class keeps what is shown and whether it is open. Esc hides
/// it until the call's name or statement changes.</summary>
public sealed class ParameterHint
{
    readonly TextArea textArea;
    InsightWindow? window;
    TextBlock? content;
    (string Name, int Line, int Statement)? current, dismissed;

    public ParameterHint(TextArea textArea) => this.textArea = textArea;

    /// <summary>True exactly while the hint is asked to be shown.</summary>
    public bool IsOpen => window is not null;

    public string Text { get; private set; } = "";

    /// <summary>Where the bold parameter lies in <see cref="Text"/>; length 0 when none is bold.</summary>
    public int BoldStart { get; private set; }

    public int BoldLength { get; private set; }

    /// <param name="line">The caret's line.</param>
    /// <param name="statement">Which statement of the line (counting from 0 at each ':') the caret is in.</param>
    public void Update(CallInfo? call, int line, int statement)
    {
        if (call is null)
        {
            current = null;
            Close();
            return;
        }
        current = (call.Name.ToLowerInvariant(), line, statement);
        if (dismissed == current)
        {
            Close();
            return;
        }
        dismissed = null;

        Text = call.Signature;
        (BoldStart, BoldLength) = call.ParameterIndex < call.ParameterSpans.Count
            ? (call.ParameterSpans[call.ParameterIndex].Start, call.ParameterSpans[call.ParameterIndex].Length)
            : (0, 0);
        if (window is null)
            Open();
        content!.Inlines = new InlineCollection
        {
            new Run(Text[..BoldStart]),
            new Run(Text.Substring(BoldStart, BoldLength)) { FontWeight = FontWeight.Bold },
            new Run(Text[(BoldStart + BoldLength)..]),
        };
        window!.StartOffset = 0;
        window.EndOffset = textArea.Document.TextLength;
        Reposition();
    }

    /// <summary>Esc: hides the hint until the call or the statement changes. False when there was nothing to hide.</summary>
    public bool Dismiss()
    {
        if (!IsOpen)
            return false;
        dismissed = current;
        Close();
        return true;
    }

    public void Close()
    {
        var closing = window;
        window = null;
        closing?.Hide();
    }

    void Open()
    {
        content = new TextBlock { Margin = new Thickness(6, 3) };
        var border = new Border { Child = content, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3) };
        border.Bind(Border.BackgroundProperty, border.GetResourceObservable("SystemControlBackgroundAltHighBrush"));
        border.Bind(Border.BorderBrushProperty, border.GetResourceObservable("SystemControlForegroundBaseMediumLowBrush"));
        var shown = new InsightWindow(textArea)
        {
            CloseAutomatically = true,
            Child = border,
            // Grows up and right from the top of the caret's line (Reposition puts the anchor there).
            Placement = PlacementMode.AnchorAndGravity,
            PlacementAnchor = PopupAnchor.TopLeft,
            PlacementGravity = PopupGravity.TopRight,
        };
        // Subscribed after the window's own handlers, which put it back below the line when the text scrolls or the
        // main window moves.
        var owner = TopLevel.GetTopLevel(textArea) as WindowBase;
        textArea.TextView.ScrollOffsetChanged += OnScroll;
        if (owner is not null)
            owner.PositionChanged += OnScroll;
        shown.Closed += (_, _) =>
        {
            textArea.TextView.ScrollOffsetChanged -= OnScroll;
            if (owner is not null)
                owner.PositionChanged -= OnScroll;
            if (window == shown)
                window = null;
        };
        window = shown;
        shown.Show();
    }

    void OnScroll(object? sender, EventArgs e) => Reposition();

    /// <summary>Above the caret's line.</summary>
    void Reposition()
    {
        if (window is null)
            return;
        var textView = textArea.TextView;
        var top = textView.GetVisualPosition(textArea.Caret.Position, VisualYPosition.LineTop) - textView.ScrollOffset;
        window.HorizontalOffset = top.X;
        window.VerticalOffset = top.Y;
    }
}
