namespace Bolt.Ide;

// Usings inside the namespace: see Program.cs (the engine's Bolt.Window, Bolt.Key… would win otherwise).
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Bolt.Ide.Core;
using CoreInline = Bolt.Ide.Core.Inline;

/// <summary>Draws a help page: the category line and the origin mark of a command, the title, the signature and the
/// blocks of the Markdown subset, as Avalonia text controls. Links are clickable text; nothing here starts a process or
/// opens an address.</summary>
/// <remarks>The look is help.css's: each control gets the style class of its rule (<c>help-h1</c>, <c>help-pre</c>…)
/// and the styles <see cref="AppLook"/> makes from the sheet do the rest. The view sets no size, colour, margin or font
/// itself. Code is coloured by the syntax palette of the theme shown, so the page is drawn again when the theme
/// changes.</remarks>
public sealed class MarkdownView : UserControl
{
    readonly StackPanel content = new() { Classes = { "help-body" } };
    readonly List<string> linkTargets = [];
    readonly StringBuilder plain = new();

    // The page shown, and how to draw it.
    HelpPage? page;
    Func<string, bool> isCommandName = _ => false;
    Func<string, HelpTargetKind> classify = _ => HelpTargetKind.Page;
    Action<string> onLink = _ => { };
    Action<string> onOpenCode = _ => { };
    Action<string> onRunCode = _ => { };
    Palette palette = Palette.Light;

    public MarkdownView()
    {
        Content = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new Border { Classes = { "help-body" }, Child = content },
        };
        Focusable = true;
        ActualThemeVariantChanged += (_, _) =>
        {
            if (page is not null)
                Draw();
        };
    }

    /// <summary>The commands code blocks are coloured with; the default catalog when not set.</summary>
    public CommandCatalog? Catalog { get; set; }

    /// <summary>The style sheet's look, asked which rules write their text in capitals.</summary>
    public AppLook Look { get; set; } = AppLook.Current;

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
        this.page = page;
        this.isCommandName = isCommandName;
        this.onLink = onLink;
        this.onOpenCode = onOpenCode;
        this.onRunCode = onRunCode;
        this.classify = classify ?? (_ => HelpTargetKind.Page);
        Draw();
    }


    void Draw()
    {
        var page = this.page!;
        palette = Palette.For(ActualThemeVariant);
        content.Children.Clear();
        linkTargets.Clear();
        plain.Clear();

        if (page.Category is not null)
            content.Children.Add(Crumbs(page.Category));
        var title = new TextBlock { Text = page.Title, Classes = { "help-h1" }, TextWrapping = TextWrapping.Wrap };
        plain.Append(page.Title);
        if (page.Origin == HelpOrigin.None)
        {
            content.Children.Add(title);
        }
        else
        {
            var mark = page.Origin == HelpOrigin.Bolt ? "Bolt" : "Same as Blitz3D";
            content.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Classes = { "helpTitle" },
                Children = { title, new Border { Classes = { "help-mark" }, Child = new TextBlock { Text = mark } } },
            });
            plain.Append("  ").Append(mark);
        }
        plain.Append('\n');
        if (!string.IsNullOrEmpty(page.Signature))
        {
            var signature = new SelectableTextBlock { TextWrapping = TextWrapping.Wrap };
            signature.Inlines!.AddRange(Highlighter.Runs(page.Signature, palette, Catalog ?? CommandCatalog.Default));
            content.Children.Add(new Border { Classes = { "help-signature" }, Child = signature });
            plain.Append(page.Signature).Append('\n');
        }
        // A written page's own first heading is its title, drawn above already.
        var blocks = page.Blocks;
        if (blocks is [Heading { Level: 1 } first, ..] && TextOf(first.Inlines).Trim() == page.Title)
            blocks = blocks.Skip(1).ToList();
        foreach (var block in blocks)
            content.Children.Add(Draw(block));
    }

    static string TextOf(IEnumerable<CoreInline> inlines) => string.Concat(inlines.Select(i => i switch
    {
        TextRun t => t.Text,
        CodeRun c => c.Text,
        LinkRun l => l.Text,
        _ => "",
    }));

    /// <summary>"Help › category" above a command's title; the category leads to its page, and "Help" leads to the contents when there are any (from a
    /// command's page, which lies in the commands folder).</summary>
    TextBlock Crumbs(string category)
    {
        const string contents = "../index.md";
        var crumbs = new TextBlock { Classes = { "help-crumbs" }, TextWrapping = TextWrapping.Wrap };
        if (classify(contents) == HelpTargetKind.Page)
            AddLink(crumbs, "Help", contents, command: false, upper: false);
        else
        {
            crumbs.Inlines!.Add(new Run("Help"));
            plain.Append("Help");
        }
        const string separator = " › ";
        crumbs.Inlines!.Add(new Run(separator));
        plain.Append(separator);
        var categoryPage = "category:" + HelpLibrary.CategorySlug(category);
        if (classify(categoryPage) == HelpTargetKind.Page)
            AddLink(crumbs, category, categoryPage, command: false, upper: false);
        else
        {
            crumbs.Inlines.Add(new Run(category));
            plain.Append(category);
        }
        plain.Append('\n');
        return crumbs;
    }

    Control Draw(Block block)
    {
        switch (block)
        {
            case Heading heading:
            {
                var selector = heading.Level switch { 1 => "h1", 2 => "h2", _ => "h3" };
                var text = Inlines(heading.Inlines, "help-" + selector, Look.Uppercase(selector, ActualThemeVariant));
                plain.Append('\n');
                return text;
            }
            case Paragraph paragraph:
            {
                var text = Inlines(paragraph.Inlines, "help-p");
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
        var panel = new StackPanel();
        var number = 1;
        foreach (var item in list.Items)
        {
            var marker = list.Ordered ? $"{number++}." : "•";
            plain.Append(marker).Append(' ');
            var body = new StackPanel { Classes = { "helpItem" } };
            foreach (var block in item)
                body.Children.Add(Draw(block));
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            Grid.SetColumn(body, 1);
            row.Children.Add(new TextBlock { Text = marker, Classes = { "help-p", "helpMarker" } });
            row.Children.Add(body);
            panel.Children.Add(new Border { Classes = { "help-li" }, Child = row });
        }
        return panel;
    }

    Control DrawTable(Table table)
    {
        var grid = new Grid();
        var columns = Math.Max(table.Header.Count, table.Rows.Select(r => r.Count).DefaultIfEmpty(0).Max());
        for (var c = 0; c < columns; c++)
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

        void Row(IReadOnlyList<IReadOnlyList<CoreInline>> cells, int row, string styleClass)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (var c = 0; c < cells.Count; c++)
            {
                var cell = Inlines(cells[c], styleClass);
                plain.Length--;                       // the cell's own line end becomes a tab
                plain.Append(c == cells.Count - 1 ? '\n' : '\t');
                Grid.SetRow(cell, row);
                Grid.SetColumn(cell, c);
                grid.Children.Add(cell);
            }
        }

        Row(table.Header, 0, "help-th");
        for (var r = 0; r < table.Rows.Count; r++)
            Row(table.Rows[r], r + 1, "help-td");
        plain.Append('\n');
        return new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Content = grid };
    }

    /// <summary>A code block in its syntax colours; a <c>bb run</c> block has Run and "Open in a new tab" above it.</summary>
    Control DrawCode(CodeBlock code)
    {
        var text = new SelectableTextBlock { TextWrapping = TextWrapping.NoWrap };
        text.Inlines!.AddRange(Highlighter.Runs(code.Text, palette, Catalog ?? CommandCatalog.Default));
        plain.Append(code.Text).Append("\n\n");
        var pre = new Border
        {
            Classes = { "help-pre" },
            Child = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Content = text },
        };
        if (!IsRunnable(code))
            return pre;

        var open = new Button { Content = "Open in a new tab", Classes = { "tool" } };
        open.Click += (_, _) => onOpenCode(code.Text);
        var run = new Button { Content = "Run", Classes = { "run", "help-run" } };
        run.Click += (_, _) => onRunCode(code.Text);
        var bar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Classes = { "helpCodeBar" },
            Children = { open, run },
        };
        return new StackPanel { Classes = { "helpCode" }, Children = { bar, pre } };
    }

    static bool IsRunnable(CodeBlock code)
    {
        var words = code.Info.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words is ["bb", "run", ..];
    }

    /// <summary>One wrapping text block of the inlines, with the style class given; appends their text and a line end
    /// to the plain text.</summary>
    /// <param name="upper">The rule writes its text in capitals (Avalonia has no text-transform).</param>
    TextBlock Inlines(IReadOnlyList<CoreInline> inlines, string styleClass, bool upper = false)
    {
        var block = new TextBlock { Classes = { styleClass }, TextWrapping = TextWrapping.Wrap };
        foreach (var inline in inlines)
        {
            switch (inline)
            {
                case TextRun text:
                {
                    var words = upper ? text.Text.ToUpperInvariant() : text.Text;
                    Avalonia.Controls.Documents.Inline run = new Run(words);
                    if (text.Italic)
                        run = new Italic { Inlines = { run } };
                    if (text.Bold)
                        run = new Bold { Inlines = { run } };
                    block.Inlines!.Add(run);
                    plain.Append(words);
                    break;
                }
                case CodeRun code when isCommandName(code.Text.Trim()):
                    AddLink(block, code.Text, "command:" + code.Text.Trim(), command: true, upper);
                    break;
                case CodeRun code:
                {
                    var words = upper ? code.Text.ToUpperInvariant() : code.Text;
                    block.Inlines!.Add(new Run(words) { Classes = { "help-code" } });
                    plain.Append(words);
                    break;
                }
                case LinkRun link:
                    AddLinkRun(block, link, upper);
                    break;
            }
        }
        plain.Append('\n');
        return block;
    }

    void AddLinkRun(TextBlock block, LinkRun link, bool upper)
    {
        var words = upper ? link.Text.ToUpperInvariant() : link.Text;
        switch (classify(link.Target))
        {
            case HelpTargetKind.External:
                // Never opened: the words, then where it points.
                block.Inlines!.Add(new Run($"{words} ({link.Target})"));
                plain.Append(words).Append(" (").Append(link.Target).Append(')');
                break;
            case HelpTargetKind.Missing:
                block.Inlines!.Add(new Run(words));
                plain.Append(words);
                break;
            default:
                AddLink(block, link.Text, link.Target, command: false, upper);
                break;
        }
    }

    /// <param name="command">A command's name: drawn in the code font, still in the link colour.</param>
    void AddLink(TextBlock block, string text, string target, bool command, bool upper)
    {
        var words = upper ? text.ToUpperInvariant() : text;
        var label = new TextBlock { Text = words, Classes = { "help-a" } };
        if (command)
            label.Classes.Add("helpCommand");
        label.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(label).Properties.IsLeftButtonPressed)
                return;
            e.Handled = true;
            onLink(target);
        };
        block.Inlines!.Add(new InlineUIContainer(label) { BaselineAlignment = BaselineAlignment.TextBottom });
        linkTargets.Add(target);
        plain.Append(words);
    }
}
