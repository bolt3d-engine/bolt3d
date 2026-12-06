namespace Bolt.Ide;

// Usings inside the namespace: see Program.cs (the engine's Bolt.Window, Bolt.Key… would win otherwise).
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Bolt.Ide.Core;
using CoreInline = Bolt.Ide.Core.Inline;

/// <summary>Draws a help page: the title, the signature and the blocks of the Markdown subset, as Avalonia text
/// controls. Links are clickable text; nothing here starts a process or opens an address.</summary>
public sealed class MarkdownView : UserControl
{
    const double BodySize = 14;
    static readonly FontFamily CodeFont = AppLook.Current.Font("--font-code");

    readonly StackPanel content = new() { Orientation = Orientation.Vertical, Spacing = 8, Margin = new Thickness(10) };
    readonly List<string> linkTargets = [];
    readonly StringBuilder plain = new();

    // State of the page being drawn.
    Func<string, bool> isCommandName = _ => false;
    Func<string, HelpTargetKind> classify = _ => HelpTargetKind.Page;
    Action<string> onLink = _ => { };
    Action<string> onOpenCode = _ => { };
    Action<string> onRunCode = _ => { };
    Palette palette = Palette.Light;

    public MarkdownView()
    {
        Content = new ScrollViewer { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, Content = content };
        Focusable = true;
    }

    /// <summary>The commands code blocks are coloured with; the default catalog when not set.</summary>
    public CommandCatalog? Catalog { get; set; }

    /// <summary>What is shown, as text (a link is its words; an external link is its words and its address in
    /// parentheses), one block per line.</summary>
    public string PlainText => plain.ToString().TrimEnd('\n');

    /// <summary>The targets of the links drawn as links, in page order (not external or missing ones).</summary>
    public IReadOnlyList<string> LinkTargets => linkTargets;

    /// <param name="isCommandName">Whether a backticked word is a command (then it is a link to <c>command:Name</c>).</param>
    /// <param name="onLink">A click on a link, with its target.</param>
    /// <param name="onOpenCode">"Open in a new tab" of a <c>bb run</c> block, with its text.</param>
    /// <param name="onRunCode">"Run" of a <c>bb run</c> block, with its text.</param>
    /// <param name="classify">What a link target leads to; only pages, examples and source places are drawn as links
    /// (everything is, when not given).</param>
    public void Render(HelpPage page, Func<string, bool> isCommandName, Action<string> onLink, Action<string> onOpenCode,
        Action<string> onRunCode, Func<string, HelpTargetKind>? classify = null)
    {
        this.isCommandName = isCommandName;
        this.onLink = onLink;
        this.onOpenCode = onOpenCode;
        this.onRunCode = onRunCode;
        this.classify = classify ?? (_ => HelpTargetKind.Page);
        palette = Palette.For(ActualThemeVariant);
        content.Children.Clear();
        linkTargets.Clear();
        plain.Clear();

        content.Children.Add(new TextBlock
        {
            Text = page.Title,
            FontSize = 24,
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap,
        });
        plain.Append(page.Title).Append('\n');
        if (!string.IsNullOrEmpty(page.Signature))
        {
            content.Children.Add(new SelectableTextBlock
            {
                Text = page.Signature,
                FontFamily = CodeFont,
                FontSize = BodySize + 1,
                TextWrapping = TextWrapping.Wrap,
            });
            plain.Append(page.Signature).Append('\n');
        }
        foreach (var block in page.Blocks)
            content.Children.Add(Draw(block));
    }

    Control Draw(Block block)
    {
        switch (block)
        {
            case Heading heading:
            {
                var size = heading.Level switch { 1 => 22, 2 => 18, 3 => 16, _ => BodySize };
                var text = Inlines(heading.Inlines, size, FontWeight.SemiBold);
                plain.Append('\n');
                text.Margin = new Thickness(0, heading.Level <= 2 ? 6 : 2, 0, 0);
                return text;
            }
            case Paragraph paragraph:
            {
                var text = Inlines(paragraph.Inlines, BodySize, FontWeight.Normal);
                plain.Append('\n');
                return text;
            }
            case CodeBlock code:
                return DrawCode(code);
            case ListBlock list:
                return DrawList(list);
            case Table table:
                return DrawTable(table);
            default:
                return new TextBlock();
        }
    }

    Control DrawList(ListBlock list)
    {
        var panel = new StackPanel { Spacing = 4 };
        var number = 1;
        foreach (var item in list.Items)
        {
            var marker = list.Ordered ? $"{number++}." : "•";
            plain.Append(marker).Append(' ');
            var body = new StackPanel { Spacing = 4 };
            foreach (var block in item)
                body.Children.Add(Draw(block));
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("28,*") };
            var markerText = new TextBlock { Text = marker, FontSize = BodySize, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 6, 0) };
            Grid.SetColumn(body, 1);
            row.Children.Add(markerText);
            row.Children.Add(body);
            panel.Children.Add(row);
        }
        return panel;
    }

    Control DrawTable(Table table)
    {
        var grid = new Grid { ColumnSpacing = 16, RowSpacing = 4 };
        var columns = Math.Max(table.Header.Count, table.Rows.Select(r => r.Count).DefaultIfEmpty(0).Max());
        for (var c = 0; c < columns; c++)
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

        void Row(IReadOnlyList<IReadOnlyList<CoreInline>> cells, int row, FontWeight weight)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (var c = 0; c < cells.Count; c++)
            {
                var cell = Inlines(cells[c], BodySize, weight);
                plain.Length--;                       // the cell's own line end becomes a tab
                plain.Append(c == cells.Count - 1 ? '\n' : '\t');
                Grid.SetRow(cell, row);
                Grid.SetColumn(cell, c);
                grid.Children.Add(cell);
            }
        }

        Row(table.Header, 0, FontWeight.SemiBold);
        for (var r = 0; r < table.Rows.Count; r++)
            Row(table.Rows[r], r + 1, FontWeight.Normal);
        plain.Append('\n');
        return new ScrollViewer { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Content = grid };
    }

    Control DrawCode(CodeBlock code)
    {
        var catalog = Catalog ?? CommandCatalog.Default;
        var text = new SelectableTextBlock { FontFamily = CodeFont, FontSize = BodySize, TextWrapping = TextWrapping.NoWrap };
        var lines = code.Text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (i > 0)
                text.Inlines!.Add(new LineBreak());
            var position = 0;
            foreach (var span in Highlighter.Spans(lines[i], palette, catalog))
            {
                if (span.Start > position)
                    text.Inlines!.Add(new Run(lines[i][position..span.Start]));
                text.Inlines!.Add(new Run(lines[i].Substring(span.Start, span.Length)) { Foreground = span.Brush });
                position = span.Start + span.Length;
            }
            if (position < lines[i].Length)
                text.Inlines!.Add(new Run(lines[i][position..]));
        }
        plain.Append(code.Text).Append("\n\n");

        var body = new StackPanel { Spacing = 6 };
        body.Children.Add(new ScrollViewer { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Content = text });
        if (IsRunnable(code))
        {
            var open = new Button { Content = "Open in a new tab" };
            open.Click += (_, _) => onOpenCode(code.Text);
            var run = new Button { Content = "Run" };
            run.Click += (_, _) => onRunCode(code.Text);
            body.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { open, run } });
        }
        var border = new Border { Padding = new Thickness(8), CornerRadius = new CornerRadius(4), Child = body };
        border.Bind(Border.BackgroundProperty, border.GetResourceObservable("SystemControlBackgroundBaseLowBrush"));
        return border;
    }

    static bool IsRunnable(CodeBlock code)
    {
        var words = code.Info.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words is ["bb", "run", ..];
    }

    /// <summary>One wrapping text block of the inlines; appends their text and a line end to the plain text.</summary>
    TextBlock Inlines(IReadOnlyList<CoreInline> inlines, double size, FontWeight weight)
    {
        var block = new TextBlock { FontSize = size, FontWeight = weight, TextWrapping = TextWrapping.Wrap };
        foreach (var inline in inlines)
        {
            switch (inline)
            {
                case TextRun text:
                    block.Inlines!.Add(new Run(text.Text)
                    {
                        FontWeight = text.Bold ? FontWeight.Bold : weight,
                        FontStyle = text.Italic ? FontStyle.Italic : FontStyle.Normal,
                    });
                    plain.Append(text.Text);
                    break;
                case CodeRun code when isCommandName(code.Text.Trim()):
                    AddLink(block, code.Text, "command:" + code.Text.Trim(), CodeFont);
                    break;
                case CodeRun code:
                    block.Inlines!.Add(new Run(code.Text) { FontFamily = CodeFont });
                    plain.Append(code.Text);
                    break;
                case LinkRun link:
                    AddLinkRun(block, link);
                    break;
            }
        }
        plain.Append('\n');
        return block;
    }

    void AddLinkRun(TextBlock block, LinkRun link)
    {
        switch (classify(link.Target))
        {
            case HelpTargetKind.External:
                // Never opened: the words, then where it points.
                block.Inlines!.Add(new Run($"{link.Text} ({link.Target})"));
                plain.Append(link.Text).Append(" (").Append(link.Target).Append(')');
                break;
            case HelpTargetKind.Missing:
                block.Inlines!.Add(new Run(link.Text));
                plain.Append(link.Text);
                break;
            default:
                AddLink(block, link.Text, link.Target, null);
                break;
        }
    }

    void AddLink(TextBlock block, string text, string target, FontFamily? font)
    {
        var label = new TextBlock
        {
            Text = text,
            Foreground = palette.Keyword,
            TextDecorations = TextDecorations.Underline,
            Cursor = new Cursor(StandardCursorType.Hand),
            FontSize = block.FontSize,
            FontWeight = block.FontWeight,
        };
        if (font is not null)
            label.FontFamily = font;
        label.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(label).Properties.IsLeftButtonPressed)
                return;
            e.Handled = true;
            onLink(target);
        };
        block.Inlines!.Add(new InlineUIContainer(label) { BaselineAlignment = BaselineAlignment.Baseline });
        linkTargets.Add(target);
        plain.Append(text);
    }
}
