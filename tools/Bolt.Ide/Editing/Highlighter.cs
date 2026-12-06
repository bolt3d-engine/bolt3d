namespace Bolt.Ide;

using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using Bolt.Ide.Core;

/// <summary>A stretch of a line and the colour it is drawn in; <paramref name="Start"/> is an offset within the line.</summary>
public readonly record struct ColouredSpan(int Start, int Length, IBrush Brush);

/// <summary>Colours the editor's visible lines from the scanner's tokens: keywords, commands (Bolt's own in a second
/// colour), the program's own functions and types, strings, numbers, comments and labels.</summary>
public sealed class Highlighter : DocumentColorizingTransformer
{
    readonly CommandCatalog catalog;
    readonly Func<IReadOnlySet<string>> programNames;
    readonly Func<Palette> palette;

    /// <param name="programNames">The names of the program's functions and types (compared ignoring case), asked for
    /// once per line drawn.</param>
    /// <param name="palette">The colours to use, asked for once per line drawn.</param>
    public Highlighter(CommandCatalog catalog, Func<IReadOnlySet<string>> programNames, Func<Palette> palette)
    {
        this.catalog = catalog;
        this.programNames = programNames;
        this.palette = palette;
    }

    protected override void ColorizeLine(DocumentLine line)
    {
        var lineStart = line.Offset;
        var text = CurrentContext.Document.GetText(line);
        foreach (var span in Spans(text, palette(), catalog, programNames()))
            ChangeLinePart(lineStart + span.Start, lineStart + span.Start + span.Length,
                element => element.TextRunProperties.SetForegroundBrush(span.Brush));
    }

    /// <summary>Blitz source as runs of text in its syntax colours, with a line break between lines, for code shown
    /// outside an editor (the help's code blocks and signatures). Text without a colour takes the text block's own.</summary>
    public static IEnumerable<Avalonia.Controls.Documents.Inline> Runs(string code, Palette palette, CommandCatalog catalog)
    {
        var lines = code.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (i > 0)
                yield return new Avalonia.Controls.Documents.LineBreak();
            var position = 0;
            foreach (var span in Spans(line, palette, catalog))
            {
                if (span.Start > position)
                    yield return new Avalonia.Controls.Documents.Run(line[position..span.Start]);
                yield return new Avalonia.Controls.Documents.Run(line.Substring(span.Start, span.Length)) { Foreground = span.Brush };
                position = span.Start + span.Length;
            }
            if (position < line.Length)
                yield return new Avalonia.Controls.Documents.Run(line[position..]);
        }
    }

    /// <summary>The coloured stretches of one line of Blitz source (no line end); what is not listed keeps the default
    /// colour. Usable outside an editor, for code shown elsewhere.</summary>
    /// <param name="programNames">The program's functions and types (a set that ignores case); null for none.</param>
    public static IReadOnlyList<ColouredSpan> Spans(string line, Palette palette, CommandCatalog catalog, IReadOnlySet<string>? programNames = null)
    {
        var spans = new List<ColouredSpan>();
        foreach (var token in Scanner.ScanLine(line))
        {
            IBrush? brush = token.Kind switch
            {
                TokenKind.Comment => palette.Comment,
                TokenKind.String => palette.String,
                TokenKind.Number => palette.Number,
                TokenKind.Keyword => palette.Keyword,
                TokenKind.Label => palette.Label,
                TokenKind.Identifier => IdentifierBrush(line.Substring(token.Start, token.Length)),
                _ => null,
            };
            if (brush is not null)
                spans.Add(new ColouredSpan(token.Start, token.Length, brush));
        }
        return spans;

        IBrush? IdentifierBrush(string word)
        {
            if (programNames?.Contains(word) == true)
                return palette.ProgramName;
            if (catalog.TryGet(word, out var command))
                return command.Origin == CommandOrigin.Bolt ? palette.BoltCommand : palette.Command;
            return null;
        }
    }
}
