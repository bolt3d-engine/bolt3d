using Bolt.Ide.Core;

namespace Bolt.Ide.Tests.Core;

/// <summary>The written help in docs/help: a page for each of Bolt's own commands, the language pages, the index.</summary>
public class HelpContentTests
{
    static readonly string[] languagePages =
        ["variables", "operators", "conditions", "loops", "functions", "types", "arrays", "data", "include", "goto"];

    static readonly string repo = ScannerTests.RepoRoot();
    static readonly string helpFolder = Path.Combine(repo, "docs", "help");
    static readonly string commandsFolder = Path.Combine(helpFolder, "commands");
    static readonly string samples = Path.Combine(repo, "samples", "blitz");
    static readonly HelpLibrary library = new(helpFolder, samples, CommandCatalog.Default);

    /// <summary>Categories whose command pages are not written yet; later tasks remove them one by one.</summary>
    static readonly HashSet<string> PendingCategories = new(StringComparer.Ordinal) { "Physics 2D", "Physics 3D", "Collision" };

    static IReadOnlyList<CommandInfo> AllBoltCommands { get; } =
        CommandCatalog.Default.All.Where(c => c.Origin == CommandOrigin.Bolt).ToList();

    static IReadOnlyList<CommandInfo> BoltCommands { get; } =
        AllBoltCommands.Where(c => !PendingCategories.Contains(c.Category)).ToList();

    static IReadOnlyList<Block> BlocksOfFile(string path) => Markdown.Parse(File.ReadAllText(path, System.Text.Encoding.UTF8));

    static string CommandFile(CommandInfo c) => Path.Combine(commandsFolder, c.Name + ".md");

    static string PlainText(IEnumerable<Inline> inlines) => string.Concat(inlines.Select(i => i switch
    {
        TextRun t => t.Text,
        CodeRun c => c.Text,
        LinkRun l => l.Text,
        _ => "",
    }));

    static IEnumerable<Block> AllBlocks(IEnumerable<Block> blocks)
    {
        foreach (var block in blocks)
        {
            yield return block;
            if (block is ListBlock list)
                foreach (var inner in AllBlocks(list.Items.SelectMany(item => item)))
                    yield return inner;
        }
    }

    static IEnumerable<IReadOnlyList<Inline>> InlineGroups(IEnumerable<Block> blocks)
    {
        foreach (var block in AllBlocks(blocks))
        {
            switch (block)
            {
                case Heading h: yield return h.Inlines; break;
                case Paragraph p: yield return p.Inlines; break;
                case Table t:
                    foreach (var cell in t.Header.Concat(t.Rows.SelectMany(r => r)))
                        yield return cell;
                    break;
            }
        }
    }

    [Fact]
    public void BoltHasOneHundredAndFourteenCommands()
    {
        Assert.Equal(114, AllBoltCommands.Count);
    }

    [Fact]
    public void EveryBoltCommandHasAPage()
    {
        var files = Directory.Exists(commandsFolder) ? Directory.GetFiles(commandsFolder, "*.md").Select(Path.GetFileName).ToHashSet() : [];
        foreach (var command in BoltCommands)
            Assert.True(files.Contains(command.Name + ".md"), $"docs/help/commands/{command.Name}.md is missing");
        // Nothing else lives there: a page for a name that is no command would never be shown.
        foreach (var file in files)
            Assert.Contains(BoltCommands, c => c.Name + ".md" == file);
    }

    [Fact]
    public void CommandPagesHaveNoTitleOrSignature()
    {
        foreach (var command in BoltCommands)
        {
            var blocks = BlocksOfFile(CommandFile(command));
            Assert.NotEmpty(blocks);
            Assert.True(blocks[0] is Paragraph, $"{command.Name}: the page must open with a paragraph");
            Assert.DoesNotContain(blocks, b => b is Heading { Level: 1 });
        }
    }

    [Fact]
    public void CommandPagesNameTheirParameters()
    {
        foreach (var command in BoltCommands)
        {
            var blocks = BlocksOfFile(CommandFile(command));
            var headings = blocks.OfType<Heading>().Where(h => h.Level == 2).Select(h => PlainText(h.Inlines)).ToList();
            Assert.Equal(command.Parameters.Count > 0, headings.Contains("Parameters"));
            Assert.Equal(command.ReturnsValue, headings.Contains("Returns"));
            Assert.Equal(headings.Count, headings.Distinct().Count());
            if (command.Parameters.Count == 0)
                continue;

            var at = blocks.ToList().FindIndex(b => b is Heading h && PlainText(h.Inlines) == "Parameters");
            var list = Assert.IsType<ListBlock>(blocks[at + 1]);
            Assert.False(list.Ordered);
            _ = SignatureText.Of(command, out var spans);
            var signature = SignatureText.Of(command);
            Assert.Equal(command.Parameters.Count, list.Items.Count);
            for (var i = 0; i < spans.Count; i++)
            {
                var name = signature.Substring(spans[i].Start, spans[i].Length);   // with its # or $ sign
                var item = PlainText(((Paragraph)list.Items[i][0]).Inlines);
                Assert.True(item.StartsWith(name + ":", StringComparison.Ordinal), $"{command.Name}: parameter {i + 1} should be '{name}', the item reads '{item}'");
            }
        }
    }

    [Fact]
    public void CommandPageSectionsAreInOrder()
    {
        string[] order = ["Parameters", "Returns", "Things to know", "See also", "Example"];
        foreach (var command in BoltCommands)
        {
            var headings = BlocksOfFile(CommandFile(command)).OfType<Heading>().Select(h => PlainText(h.Inlines)).ToList();
            Assert.All(headings, h => Assert.Contains(h, order));
            Assert.Equal(headings.OrderBy(h => Array.IndexOf(order, h)).ToList(), headings);
            Assert.Contains("See also", headings);
        }
    }

    [Fact]
    public void EveryKeywordPageExists()
    {
        var keywordPages = CommandCatalog.Default.Keywords
            .Select(k => library.PageIdForWord(k))
            .Where(id => id is not null && !id.StartsWith("command:", StringComparison.Ordinal))
            .Distinct().ToList();
        Assert.NotEmpty(keywordPages);
        foreach (var id in keywordPages)
            Assert.Contains(id, library.AllPageIds);
        foreach (var page in languagePages)
            Assert.Contains("language/" + page, keywordPages);
    }

    [Fact]
    public void EveryLinkResolves()
    {
        foreach (var id in library.AllPageIds)
        {
            var page = library.Get(id);
            Assert.NotEqual("Not found", page.Title);
            foreach (var inlines in InlineGroups(page.Blocks))
                foreach (var link in inlines.OfType<LinkRun>())
                {
                    var target = library.Resolve(id, link.Target);
                    Assert.True(target.Kind is HelpTargetKind.Page or HelpTargetKind.Example, $"{id}: {link.Target} -> {target.Kind}");
                }
        }
    }

    public static IEnumerable<object[]> RunnableBlocks()
    {
        foreach (var id in library.AllPageIds)
        {
            var n = 0;
            foreach (var block in AllBlocks(library.Get(id).Blocks).OfType<CodeBlock>())
            {
                n++;
                var words = block.Info.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (words.Length > 0 && words[0] == "bb" && words.Contains("run"))
                    yield return [id, n, block.Text];
            }
        }
    }

    [Fact]
    public void EveryBbCodeBlockCompiles()
    {
        var checkedBlocks = 0;
        foreach (var args in RunnableBlocks())
        {
            var (id, n, text) = ((string)args[0], (int)args[1], (string)args[2]);
            // As a file in samples/blitz, so that relative media paths resolve as they would for the reader.
            var main = Path.Combine(samples, "help-block.bb");
            var found = CompileCheck.Check(main, path => string.Equals(path, main, StringComparison.OrdinalIgnoreCase) ? text : CompileCheck.ReadDisk(path),
                CancellationToken.None);
            Assert.True(found.Count == 0, $"{id}, block {n}: " + string.Join("; ", found.Select(d => $"{d.Severity} line {d.Line}: {d.Text}")));
            checkedBlocks++;
        }
        Assert.True(checkedBlocks >= 15, $"only {checkedBlocks} runnable blocks");
    }

    [Fact]
    public void RunnableBlocksOpenNoLargeWindowAndPlayNoSound()
    {
        foreach (var args in RunnableBlocks())
        {
            var text = (string)args[2];
            Assert.DoesNotContain("Sound", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Music", text, StringComparison.OrdinalIgnoreCase);
            // Whatever the page, a window of a runnable block is small: Graphics width and height at most 800 x 600
            // (the tutorials' pages use 800 x 600; the other pages 640 x 480).
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text,
                         @"(?im)^\s*Graphics(?:3D)?\s*\(?\s*(\d+)\s*,\s*(\d+)"))
            {
                Assert.True(int.Parse(m.Groups[1].Value) <= 800 && int.Parse(m.Groups[2].Value) <= 600, $"{args[0]}: {m.Value.Trim()}");
            }
            // The tutorials' last block is the whole program, which is meant to open an 800x600 window (3D in the last two, the only pages allowed Graphics3D).
            if ((string)args[0] is not ("tutorials/05-first-3d" or "tutorials/06-shadows"))
                Assert.DoesNotContain("Graphics3D", text, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void EveryBbFragmentScansWithoutUnknownTokens()
    {
        var count = 0;
        foreach (var id in library.AllPageIds.Where(i => i.StartsWith("commands/", StringComparison.Ordinal) || i.StartsWith("language/", StringComparison.Ordinal)))
            foreach (var block in AllBlocks(library.Get(id).Blocks).OfType<CodeBlock>().Where(b => b.Info.Split(' ')[0] == "bb"))
                foreach (var line in block.Text.Split('\n'))
                {
                    count++;
                    foreach (var token in Scanner.ScanLine(line))
                        Assert.True(token.Kind != TokenKind.Unknown, $"{id}: unknown token '{line.Substring(token.Start, token.Length)}' in: {line}");
                }
        Assert.True(count > 100, $"only {count} lines scanned");
    }

    [Fact]
    public void IndexLinksEveryLanguagePageAndCategory()
    {
        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var inlines in InlineGroups(library.Get("index").Blocks))
            foreach (var link in inlines.OfType<LinkRun>())
            {
                var target = library.Resolve("index", link.Target);
                if (target.Kind == HelpTargetKind.Page)
                    targets.Add(target.Value);
            }
        foreach (var page in languagePages)
            Assert.Contains("language/" + page, targets);
        foreach (var category in CommandCatalog.Default.Categories)
            Assert.Contains(library.PageIdForCategory(category), targets);
        Assert.Contains("examples", targets);
    }

    [Fact]
    public void IndexMarksExactlyTheCategoriesOfBoltsOwnCommands()
    {
        var items = library.Get("index").Blocks.OfType<ListBlock>().SelectMany(l => l.Items)
            .Select(item => (Paragraph)item[0]).Where(p => p.Inlines[0] is LinkRun { Target: var t } && t.StartsWith("category:", StringComparison.Ordinal))
            .ToDictionary(p => ((LinkRun)p.Inlines[0]).Text, p => PlainText(p.Inlines));
        foreach (var category in CommandCatalog.Default.Categories)
        {
            var own = CommandCatalog.Default.All.Where(c => c.Category == category).All(c => c.Origin == CommandOrigin.Bolt);
            Assert.Equal(own, items[category].EndsWith("(Bolt's own).", StringComparison.Ordinal));
        }
        Assert.Contains("114 commands", PlainText(library.Get("index").Blocks.OfType<Paragraph>().SelectMany(p => p.Inlines)));
    }

    [Fact]
    public void EveryCategoryHasAnIntroduction()
    {
        var folder = Path.Combine(helpFolder, "categories");
        var slugs = CommandCatalog.Default.Categories.Select(HelpLibrary.CategorySlug).ToHashSet();
        var files = Directory.GetFiles(folder, "*.md").Select(f => Path.GetFileNameWithoutExtension(f)).ToList();
        foreach (var slug in slugs)
        {
            Assert.Contains(slug, files);
            var blocks = BlocksOfFile(Path.Combine(folder, slug + ".md"));
            Assert.NotEmpty(blocks);
            Assert.DoesNotContain(blocks, b => b is Heading);
        }
        foreach (var file in files)
            Assert.Contains(file, slugs);
    }
}
