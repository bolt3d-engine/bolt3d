namespace Bolt.Ide;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;
using Bolt.Ide.Core;

/// <summary>Wavy underlines under the problems of one tab's file: red for an error, amber for a command that is not
/// implemented yet. Hovering an underline shows its text. The lines with a problem also get a mark in the editor's
/// left margin (<see cref="ErrorMargin"/>).</summary>
public sealed class ErrorMarkers : IBackgroundRenderer
{
    const double Amplitude = 2, Step = 3;

    readonly TextView textView;
    readonly ErrorMargin margin;
    IReadOnlyList<Diagnostic> shown = [];

    public ErrorMarkers(TextArea textArea)
    {
        textView = textArea.TextView;
        margin = new ErrorMargin(this);
        textArea.LeftMargins.Add(margin);
        textView.BackgroundRenderers.Add(this);
        textView.PointerMoved += OnPointerMoved;
        textView.PointerExited += (_, _) => ToolTip.SetTip(textView, null);
        textArea.ActualThemeVariantChanged += (_, _) =>
        {
            textView.InvalidateLayer(Layer);
            margin.InvalidateVisual();
        };
    }

    /// <summary>What is underlined now.</summary>
    public IReadOnlyList<Diagnostic> Shown => shown;

    /// <summary>The lines (1-based, ascending, within the text) that have a mark in the margin.</summary>
    public IReadOnlyList<int> MarkedLines { get; private set; } = [];

    public KnownLayer Layer => KnownLayer.Selection;

    public void Show(IReadOnlyList<Diagnostic> diagnostics)
    {
        shown = diagnostics;
        var lineCount = textView.Document?.LineCount ?? 1;
        MarkedLines = diagnostics.Select(d => Math.Clamp(d.Line, 1, lineCount)).Distinct().Order().ToList();
        textView.InvalidateLayer(Layer);
        margin.InvalidateVisual();
    }

    /// <summary>The severity a line's margin mark shows: Error when the line has any error.</summary>
    internal DiagnosticSeverity? SeverityAt(int line)
    {
        var lineCount = textView.Document?.LineCount ?? 1;
        DiagnosticSeverity? found = null;
        foreach (var d in shown)
            if (Math.Clamp(d.Line, 1, lineCount) == line)
            {
                if (d.Severity == DiagnosticSeverity.Error)
                    return DiagnosticSeverity.Error;
                found = d.Severity;
            }
        return found;
    }

    /// <summary>Where a problem is underlined: the word at its line and column, else the rest of the line (the whole
    /// line for column 0), without surrounding blanks. Positions past the text are clamped.</summary>
    public static (int Offset, int Length) SegmentOf(TextDocument document, Diagnostic diagnostic)
    {
        var line = document.GetLineByNumber(Math.Clamp(diagnostic.Line, 1, document.LineCount));
        var text = document.GetText(line);
        var start = diagnostic.Column >= 1 ? Math.Min(diagnostic.Column - 1, text.Length) : 0;
        if (diagnostic.Column >= 1 && start < text.Length && IsWordChar(text[start]))
        {
            var wordEnd = start;
            while (wordEnd < text.Length && IsWordChar(text[wordEnd])) wordEnd++;
            return (line.Offset + start, wordEnd - start);
        }
        while (start < text.Length && text[start] is ' ' or '\t') start++;
        var end = text.Length;
        while (end > start && text[end - 1] is ' ' or '\t') end--;
        return (line.Offset + start, end - start);
    }

    static bool IsWordChar(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_';

    public void Draw(TextView view, DrawingContext drawingContext)
    {
        if (shown.Count == 0 || view.Document is not { } document || !view.VisualLinesValid)
            return;
        var palette = Palette.For(view.ActualThemeVariant);
        foreach (var diagnostic in shown)
        {
            var pen = new Pen(diagnostic.Severity == DiagnosticSeverity.Error ? palette.Error : palette.NotImplemented, 1);
            var (offset, length) = SegmentOf(document, diagnostic);
            if (length == 0)
            {
                // Nothing to underline (an empty line, or the end of one): a short mark where it is.
                var at = view.GetVisualPosition(new TextViewPosition(document.GetLocation(offset)), VisualYPosition.LineBottom) - view.ScrollOffset;
                DrawWave(drawingContext, pen, at.X, at.X + 2 * view.WideSpaceWidth, at.Y);
                continue;
            }
            foreach (var rect in BackgroundGeometryBuilder.GetRectsForSegment(view, new TextSegment { StartOffset = offset, Length = length }))
                DrawWave(drawingContext, pen, rect.Left, rect.Right, rect.Bottom);
        }
    }

    static void DrawWave(DrawingContext context, Pen pen, double left, double right, double bottom)
    {
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            var y = bottom - Amplitude;
            g.BeginFigure(new Point(left, y), false);
            var up = true;
            for (var x = left + Step; x < right + Step; x += Step, up = !up)
                g.LineTo(new Point(Math.Min(x, right), up ? y - Amplitude : y));
            g.EndFigure(false);
        }
        context.DrawGeometry(null, pen, geometry);
    }

    void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        string? tip = null;
        if (shown.Count > 0 && textView.Document is { } document
            && textView.GetPosition(e.GetPosition(textView) + textView.ScrollOffset) is { } position)
        {
            var offset = document.GetOffset(position.Location);
            foreach (var diagnostic in shown)
            {
                var (start, length) = SegmentOf(document, diagnostic);
                if (offset >= start && offset <= start + Math.Max(length, 1))
                {
                    tip = diagnostic.Text;
                    break;
                }
            }
        }
        if (!Equals(ToolTip.GetTip(textView), tip))
            ToolTip.SetTip(textView, tip);
    }
}

/// <summary>A narrow strip between the line numbers and the text: a small mark on each line with a problem, red for an
/// error, amber for a command that is not implemented yet.</summary>
public sealed class ErrorMargin : AbstractMargin
{
    const double MarkWidth = 6;

    readonly ErrorMarkers markers;

    public ErrorMargin(ErrorMarkers markers) => this.markers = markers;

    protected override Size MeasureOverride(Size availableSize) => new(MarkWidth, 0);

    protected override void OnTextViewVisualLinesChanged()
    {
        base.OnTextViewVisualLinesChanged();
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        if (markers.MarkedLines.Count == 0 || TextView is not { VisualLinesValid: true } view)
            return;
        var palette = Palette.For(view.ActualThemeVariant);
        foreach (var line in view.VisualLines)
        {
            var number = line.FirstDocumentLine.LineNumber;
            if (markers.SeverityAt(number) is not { } severity)
                continue;
            var top = line.VisualTop - view.VerticalOffset;
            var size = Math.Min(MarkWidth - 2, line.Height - 2);
            context.FillRectangle(severity == DiagnosticSeverity.Error ? palette.Error : palette.NotImplemented,
                new Rect(1, top + (line.Height - size) / 2, MarkWidth - 2, size));
        }
    }
}
