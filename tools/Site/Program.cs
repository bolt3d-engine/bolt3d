using System.Net;
using System.Text;
using System.Text.Json;
using Bolt.Ide.Core;

namespace BoltSite;

/// <summary>Builds the website: the product page (home.html) and the help, made from docs/help by the same library the
/// editor shows it with. <c>dotnet run --project tools/Site -- &lt;output folder&gt;</c>, from the repository root. A link in the
/// help that leads nowhere is an error, so a broken page is never published.</summary>
static class Program
{
    const string Repository = "https://github.com/bolt3d-engine/bolt3d";

    static readonly CommandCatalog catalog = CommandCatalog.Default;
    static readonly List<string> broken = [];
    static string examples = "";
    static HelpLibrary help = null!;

    static int Main(string[] args)
    {
        if (args.Length != 1 || !File.Exists("Bolt.sln"))
        {
            Console.Error.WriteLine("usage, from the repository root: dotnet run --project tools/Site -- <output folder>");
            return 64;
        }
        var output = Path.GetFullPath(args[0]);
        examples = Path.GetFullPath("samples/blitz");
        help = new HelpLibrary(Path.GetFullPath("docs/help"), examples, catalog);

        var pages = help.AllPageIds.Where(id => !id.StartsWith("commands/", StringComparison.OrdinalIgnoreCase))
            .Concat(catalog.Categories.Select(help.PageIdForCategory))
            .Concat(catalog.All.Select(c => help.PageIdForCommand(c.Name)))
            .Select(help.Get).ToList();
        foreach (var page in pages)
            Write(output, Address(page.Id), HelpPageHtml(page));
        Write(output, "help/search.js", SearchIndex(pages));

        Write(output, "index.html", File.ReadAllText("tools/Site/home.html").Replace("{{program}}", Highlight(File.ReadAllText("tools/Site/crates.bb").TrimEnd())));
        Write(output, "features.html", File.ReadAllText("tools/Site/features.html"));
        // Pages of GitHub serves this for any address it does not have, at any depth, so its links are absolute.
        Write(output, "404.html", File.ReadAllText("tools/Site/404.html"));
        // help.css holds the editor's colours in its two themes; site.css builds on it.
        Write(output, "site.css", File.ReadAllText("docs/help/help.css") + "\n" + File.ReadAllText("tools/Site/site.css"));
        Write(output, "site.js", File.ReadAllText("tools/Site/site.js"));
        Directory.CreateDirectory(Path.Combine(output, "images"));
        foreach (var image in Directory.GetFiles("docs/images").Append("tools/Site/crates.png").Append("tools/Bolt.Ide/Assets/bolt3d.svg").Append("tools/Bolt.Ide/Assets/bolt3d.png"))
            File.Copy(image, Path.Combine(output, "images", Path.GetFileName(image)), overwrite: true);

        foreach (var link in broken)
            Console.Error.WriteLine(link);
        Console.WriteLine($"{pages.Count} help pages in {output}; {broken.Count} broken links");
        return broken.Count == 0 ? 0 : 1;
    }

    static void Write(string output, string address, string text)
    {
        var file = Path.Combine(output, address);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }

    /// <summary>Where a help page lives in the site.</summary>
    static string Address(string pageId) =>
        "help/" + (pageId.StartsWith("command:", StringComparison.Ordinal) ? "commands/" + pageId["command:".Length..]
            : pageId.StartsWith("category:", StringComparison.Ordinal) ? "categories/" + pageId["category:".Length..]
            : pageId) + ".html";

    /// <summary>The link from one page to another; relative, so that the site works under any address.</summary>
    static string Link(string fromPageId, string toPageId) => Up(fromPageId) + Address(toPageId);

    static string Up(string pageId) => string.Concat(Enumerable.Repeat("../", Address(pageId).Count(c => c == '/')));

    static string SearchIndex(List<HelpPage> pages)
    {
        var entries = pages.Select(p => new[] { p.Title, Address(p.Id)["help/".Length..],
            p.Category ?? (p.Id.StartsWith("category:", StringComparison.Ordinal) ? "Category" : "Guide") });
        return "window.helpPages=" + JsonSerializer.Serialize(entries) + ";\n";
    }

    static string HelpPageHtml(HelpPage page)
    {
        var body = new StringBuilder();
        if (page.Category is not null)
            body.Append($"<p class=\"crumbs\"><a href=\"{Link(page.Id, "index")}\">Help</a> › <a href=\"{Link(page.Id, help.PageIdForCategory(page.Category))}\">{Text(page.Category)}</a></p>\n");
        else if (page.Id != "index")
            body.Append($"<p class=\"crumbs\"><a href=\"{Link(page.Id, "index")}\">Help</a></p>\n");
        body.Append($"<h1>{Text(page.Title)}");
        if (page.Origin != HelpOrigin.None)
            body.Append($" <span class=\"mark\">{(page.Origin == HelpOrigin.Bolt ? "Bolt" : "Same as Blitz3D")}</span>");
        body.Append("</h1>\n");
        if (!string.IsNullOrEmpty(page.Signature))
            body.Append($"<div class=\"signature\">{Highlight(page.Signature)}</div>\n");
        // A written page's own first heading is its title, written above already.
        var blocks = page.Blocks;
        if (blocks is [Heading { Level: 1 } first, ..] && Plain(first.Inlines).Trim() == page.Title)
            blocks = blocks.Skip(1).ToList();
        foreach (var block in blocks)
            Append(body, block, page);

        var up = Up(page.Id);
        var description = blocks.OfType<Paragraph>().Select(p => Plain(p.Inlines)).FirstOrDefault() ?? page.Title;
        return $"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{Text(page.Title)} - Bolt3D help</title>
            <meta name="description" content="{Text(description)}">
            <link rel="icon" href="{up}images/bolt3d.svg">
            <link rel="stylesheet" href="{up}site.css">
            </head>
            <body class="help">
            <header class="bar">
            <a class="brand" href="{up}index.html"><img src="{up}images/bolt3d.svg" alt="" width="26" height="26">Bolt3D</a>
            <nav><a href="{up}features.html">Features</a><a href="{up}help/index.html">Help</a><a href="{Repository}">GitHub</a></nav>
            <div class="search"><input type="search" id="search" placeholder="Search help" aria-label="Search help" autocomplete="off" data-root="{up}help/"><ol id="hits" hidden></ol></div>
            </header>
            <div class="columns">
            <nav class="contents" aria-label="Contents">{Contents(page)}</nav>
            <main>
            {body}</main>
            </div>
            <script src="{up}help/search.js" defer></script>
            <script src="{up}site.js" defer></script>
            </body>
            </html>

            """;
    }

    static string Contents(HelpPage page)
    {
        var html = new StringBuilder();
        void Group(string title, IEnumerable<string> ids, string? current)
        {
            html.Append($"<h2>{title}</h2><ul>");
            foreach (var id in ids)
                html.Append($"<li><a href=\"{Link(page.Id, id)}\"{(id == current ? " aria-current=\"page\"" : "")}>{Text(help.Get(id).Title)}</a></li>");
            html.Append("</ul>");
        }
        Group("Tutorials", help.AllPageIds.Where(id => id.StartsWith("tutorials/", StringComparison.Ordinal)), page.Id);
        Group("The language", help.AllPageIds.Where(id => id.StartsWith("language/", StringComparison.Ordinal)), page.Id);
        Group("Commands", catalog.Categories.Select(help.PageIdForCategory), page.Category is null ? page.Id : help.PageIdForCategory(page.Category));
        return html.ToString();
    }

    static void Append(StringBuilder html, Block block, HelpPage page)
    {
        switch (block)
        {
            case Heading heading:
                var level = Math.Clamp(heading.Level, 2, 3);
                html.Append($"<h{level}>{Inlines(heading.Inlines, page)}</h{level}>\n");
                break;
            case Paragraph paragraph:
                html.Append($"<p>{Inlines(paragraph.Inlines, page)}</p>\n");
                break;
            case CodeBlock code:
                html.Append($"<pre><code>{(code.Info.StartsWith("bb", StringComparison.Ordinal) ? Highlight(code.Text) : Text(code.Text))}</code></pre>\n");
                break;
            case ListBlock list:
                var tag = list.Ordered ? "ol" : "ul";
                html.Append($"<{tag}>\n");
                foreach (var item in list.Items)
                {
                    html.Append("<li>");
                    if (item is [Paragraph only])
                        html.Append(Inlines(only.Inlines, page));
                    else
                        foreach (var inner in item)
                            Append(html, inner, page);
                    html.Append("</li>\n");
                }
                html.Append($"</{tag}>\n");
                break;
            case Table table:
                html.Append("<div class=\"wide\"><table><thead><tr>");
                foreach (var cell in table.Header)
                    html.Append($"<th>{Inlines(cell, page)}</th>");
                html.Append("</tr></thead><tbody>\n");
                foreach (var row in table.Rows)
                {
                    html.Append("<tr>");
                    foreach (var cell in row)
                        html.Append($"<td>{Inlines(cell, page)}</td>");
                    html.Append("</tr>\n");
                }
                html.Append("</tbody></table></div>\n");
                break;
            default:
                throw new InvalidOperationException($"{page.Id}: a block of kind {block.GetType().Name} has no HTML here");
        }
    }

    static string Inlines(IReadOnlyList<Inline> inlines, HelpPage page)
    {
        var html = new StringBuilder();
        foreach (var inline in inlines)
        {
            switch (inline)
            {
                case TextRun run:
                    var text = Text(run.Text);
                    if (run.Italic)
                        text = $"<em>{text}</em>";
                    if (run.Bold)
                        text = $"<strong>{text}</strong>";
                    html.Append(text);
                    break;
                // A command's name leads to its page, as in the editor.
                case CodeRun code when catalog.TryGet(code.Text.Trim(), out var command) && help.PageIdForCommand(command.Name) != page.Id:
                    html.Append($"<a href=\"{Link(page.Id, help.PageIdForCommand(command.Name))}\"><code>{Text(code.Text)}</code></a>");
                    break;
                case CodeRun code:
                    html.Append($"<code>{Text(code.Text)}</code>");
                    break;
                case LinkRun link:
                    html.Append(Href(link.Target, page) is { } address ? $"<a href=\"{Text(address)}\">{Text(link.Text)}</a>" : Text(link.Text));
                    break;
            }
        }
        return html.ToString();
    }

    static string? Href(string target, HelpPage page)
    {
        var found = help.Resolve(page.Id, target);
        switch (found.Kind)
        {
            case HelpTargetKind.Page:
                return Link(page.Id, found.Value.StartsWith("commands/", StringComparison.OrdinalIgnoreCase)
                    ? help.PageIdForCommand(found.Value["commands/".Length..]) : found.Value);
            case HelpTargetKind.Example:
                return $"{Repository}/blob/main/samples/blitz/{Path.GetRelativePath(examples, found.Value).Replace('\\', '/')}";
            case HelpTargetKind.External:
                return found.Value;
            default:
                broken.Add($"{page.Id}: the link to \"{target}\" leads nowhere");
                return null;
        }
    }

    /// <summary>Blitz source in the editor's syntax colours.</summary>
    static string Highlight(string code)
    {
        var html = new StringBuilder();
        foreach (var line in code.ReplaceLineEndings("\n").Split('\n'))
        {
            if (html.Length > 0)
                html.Append('\n');
            var position = 0;
            foreach (var token in Scanner.ScanLine(line))
            {
                html.Append(Text(line[position..token.Start]));
                var word = line.Substring(token.Start, token.Length);
                var colour = token.Kind switch
                {
                    TokenKind.Comment => "comment",
                    TokenKind.String => "string",
                    TokenKind.Number => "number",
                    TokenKind.Keyword => "keyword",
                    TokenKind.Label => "label",
                    TokenKind.Identifier when catalog.TryGet(word, out var command) => command.Origin == CommandOrigin.Bolt ? "bolt" : "command",
                    _ => null,
                };
                html.Append(colour is null ? Text(word) : $"<span class=\"s-{colour}\">{Text(word)}</span>");
                position = token.Start + token.Length;
            }
            html.Append(Text(line[position..]));
        }
        return html.ToString();
    }

    static string Plain(IEnumerable<Inline> inlines) => string.Concat(inlines.Select(i => i switch
    {
        TextRun t => t.Text,
        CodeRun c => c.Text,
        LinkRun l => l.Text,
        _ => "",
    }));

    static string Text(string text) => WebUtility.HtmlEncode(text);
}
