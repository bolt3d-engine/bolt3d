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

    /// <summary>Categories whose command pages are not written yet. A batch of pages deletes its categories' lines here (and
    /// then the strict rules below hold for every page of the category). Kept as a literal list, sorted.</summary>
    static readonly string[] PendingCategoryList =
    [
    ];

    /// <summary>The pending categories, less any named in the environment variable BOLT_HELP_CHECK (titles separated by
    /// semicolons). A writer sets it to hold a category's pages to the strict rules before the category leaves the list,
    /// so that several batches can be written at once without editing this file.</summary>
    static readonly HashSet<string> PendingCategories = new(
        PendingCategoryList.Except((Environment.GetEnvironmentVariable("BOLT_HELP_CHECK") ?? "")
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)), StringComparer.Ordinal);

    static IReadOnlyList<CommandInfo> AllCommands { get; } = CommandCatalog.Default.All.ToList();

    static IReadOnlyList<CommandInfo> AllBoltCommands { get; } = AllCommands.Where(c => c.Origin == CommandOrigin.Bolt).ToList();

    /// <summary>Every command whose page file exists. The structural rules run over these.</summary>
    static IReadOnlyList<CommandInfo> WrittenCommands { get; } =
        AllCommands.Where(c => File.Exists(CommandFile(c))).ToList();

    /// <summary>The commands of written categories only: the rules that need a finished page (example, see also, compile,
    /// first sentence) run over these, so a page of a pending category is held to them from the day its category is
    /// written.</summary>
    static IReadOnlyList<CommandInfo> FinishedCommands { get; } = AllCommands.Where(c => !PendingCategories.Contains(c.Category)).ToList();

    /// <summary>Finished commands whose page exists. A missing page is reported once, by EveryWrittenCommandHasAPage; the
    /// other rules skip it, so a category split between two batches can be checked while the other half is unwritten.</summary>
    static IEnumerable<CommandInfo> FinishedWithPage => FinishedCommands.Where(c => File.Exists(CommandFile(c)));

    static IEnumerable<CommandInfo> FinishedImplemented => FinishedWithPage.Where(c => c.Implemented);

    static IEnumerable<CommandInfo> FinishedNotImplemented => FinishedWithPage.Where(c => !c.Implemented);

    static IEnumerable<CodeBlock> BbBlocks(CommandInfo c) =>
        AllBlocks(BlocksOfFile(CommandFile(c))).OfType<CodeBlock>().Where(b => FirstWord(b.Info) == "bb");

    static string FirstWord(string info) => info.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";

    static string Sentences(CommandInfo c) => BlocksOfFile(CommandFile(c)).FirstOrDefault() is Paragraph p ? PlainText(p.Inlines) : "";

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
    public void BoltHasOneHundredAndSeventyThreeCommands()
    {
        Assert.Equal(173, AllBoltCommands.Count);
    }

    /// <summary>Fails once with every collected message, one per line, so a batch of pages is fixed from one run.</summary>
    static void AssertNone(List<string> failures) =>
        Assert.True(failures.Count == 0, Environment.NewLine + string.Join(Environment.NewLine, failures));

    [Fact]
    public void PendingCategoriesAreRealAndSorted()
    {
        var real = CommandCatalog.Default.Categories.ToHashSet(StringComparer.Ordinal);
        var failures = PendingCategoryList.Where(c => !real.Contains(c)).Select(c => $"PendingCategories names '{c}', which is no category").ToList();
        AssertNone(failures);
        Assert.Equal(PendingCategoryList.OrderBy(c => c, StringComparer.Ordinal).ToList(), PendingCategoryList.ToList());
        Assert.Equal(PendingCategoryList.Length, PendingCategoryList.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void EveryWrittenCommandHasAPage()
    {
        var failures = new List<string>();
        var files = Directory.Exists(commandsFolder) ? Directory.GetFiles(commandsFolder, "*.md").Select(Path.GetFileName).ToHashSet(StringComparer.OrdinalIgnoreCase) : [];
        foreach (var command in FinishedCommands.Where(c => !files.Contains(c.Name + ".md")))
            failures.Add($"docs/help/commands/{command.Name}.md is missing");
        // Nothing else lives there: a page for a name that is no command would never be shown.
        foreach (var file in files.Where(f => !AllCommands.Any(c => string.Equals(c.Name + ".md", f, StringComparison.OrdinalIgnoreCase))))
            failures.Add($"docs/help/commands/{file} is a page for no command");
        AssertNone(failures);
    }

    [Fact]
    public void CommandPagesHaveNoTitleOrSignature()
    {
        var failures = new List<string>();
        foreach (var command in WrittenCommands)
        {
            var blocks = BlocksOfFile(CommandFile(command));
            if (blocks.Count == 0 || blocks[0] is not Paragraph)
                failures.Add($"{command.Name}: the page must open with a paragraph");
            if (blocks.Any(b => b is Heading { Level: 1 }))
                failures.Add($"{command.Name}: the page has a level-1 heading");
        }
        AssertNone(failures);
    }

    [Fact]
    public void CommandPagesNameTheirParameters()
    {
        var failures = new List<string>();
        foreach (var command in WrittenCommands)
        {
            var blocks = BlocksOfFile(CommandFile(command));
            var headings = blocks.OfType<Heading>().Where(h => h.Level == 2).Select(h => PlainText(h.Inlines)).ToList();
            var hasParameters = headings.Contains("Parameters");
            if (command.Implemented)
            {
                if (command.Parameters.Count > 0 != hasParameters)
                    failures.Add($"{command.Name}: Parameters heading {(hasParameters ? "present but the command has none" : "missing")}");
                if (command.ReturnsValue != headings.Contains("Returns"))
                    failures.Add($"{command.Name}: Returns heading {(command.ReturnsValue ? "missing" : "present but the command returns nothing")}");
            }
            else
            {
                if (headings.Contains("Returns"))
                    failures.Add($"{command.Name}: a not-implemented page has no Returns");
                if (command.Parameters.Count == 0 && hasParameters)
                    failures.Add($"{command.Name}: no parameters to list");
            }
            if (headings.Count != headings.Distinct().Count())
                failures.Add($"{command.Name}: a heading is repeated");
            if (!hasParameters)
                continue;

            var at = blocks.ToList().FindIndex(b => b is Heading h && PlainText(h.Inlines) == "Parameters");
            if (at + 1 >= blocks.Count || blocks[at + 1] is not ListBlock { Ordered: false } list)
            {
                failures.Add($"{command.Name}: Parameters must be followed by a bulleted list");
                continue;
            }
            _ = SignatureText.Of(command, out var spans);
            var signature = SignatureText.Of(command);
            if (command.Parameters.Count != list.Items.Count)
            {
                failures.Add($"{command.Name}: {command.Parameters.Count} parameters but {list.Items.Count} items");
                continue;
            }
            for (var i = 0; i < spans.Count; i++)
            {
                var name = signature.Substring(spans[i].Start, spans[i].Length);   // with its # or $ sign
                var item = list.Items[i][0] is Paragraph para ? PlainText(para.Inlines) : "";
                if (!item.StartsWith(name + ":", StringComparison.Ordinal))
                    failures.Add($"{command.Name}: parameter {i + 1} should be '{name}', the item reads '{item}'");
            }
        }
        AssertNone(failures);
    }

    [Fact]
    public void CommandPageSectionsAreInOrder()
    {
        string[] order = ["Parameters", "Returns", "Things to know", "See also", "Example"];
        var failures = new List<string>();
        foreach (var command in WrittenCommands)
        {
            var headings = BlocksOfFile(CommandFile(command)).OfType<Heading>().Select(h => PlainText(h.Inlines)).ToList();
            var allowed = command.Implemented ? order : ["Parameters", "See also"];
            foreach (var h in headings.Where(h => !allowed.Contains(h)))
                failures.Add($"{command.Name}: the heading '{h}' is not allowed here");
            if (command.Implemented && !headings.Contains("See also"))
                failures.Add($"{command.Name}: See also is required");
            var sorted = headings.OrderBy(h => Array.IndexOf(order, h)).ToList();
            if (!sorted.SequenceEqual(headings))
                failures.Add($"{command.Name}: the sections are in the order {string.Join(", ", headings)}; they belong in {string.Join(", ", sorted)}");
        }
        AssertNone(failures);
    }

    [Fact]
    public void ImplementedCommandPagesHaveAnExample()
    {
        var failures = new List<string>();
        foreach (var command in FinishedImplemented)
        {
            var blocks = BlocksOfFile(CommandFile(command));
            var at = blocks.ToList().FindIndex(b => b is Heading h && PlainText(h.Inlines) == "Example");
            if (at < 0)
                failures.Add($"{command.Name}: no Example heading");
            else if (!blocks.Skip(at).Any(b => b is CodeBlock cb && FirstWord(cb.Info) == "bb"))
                failures.Add($"{command.Name}: no bb block after the Example heading");
        }
        AssertNone(failures);
    }

    [Fact]
    public void NotImplementedPagesSaySo()
    {
        var failures = new List<string>();
        foreach (var command in FinishedNotImplemented)
        {
            var text = string.Concat(InlineGroups(BlocksOfFile(CommandFile(command))).Select(PlainText));
            if (!text.Contains("Bolt does not have this command.", StringComparison.Ordinal))
                failures.Add($"{command.Name}: lacks the sentence 'Bolt does not have this command.'");
            if (BbBlocks(command).Any())
                failures.Add($"{command.Name}: a not-implemented page has no bb block");
        }
        AssertNone(failures);
    }

    [Fact]
    public void EveryBbBlockOnACommandPageCompiles()
    {
        // As a file in docs/help/commands, so that "../media/x.png" resolves as it does for the Run button.
        var main = Path.Combine(helpFolder, "commands", "help-block.bb");
        var failures = new List<string>();
        foreach (var command in FinishedImplemented)
        {
            var n = 0;
            foreach (var block in BbBlocks(command))
            {
                n++;
                var found = CompileCheck.Check(main, path => string.Equals(path, main, StringComparison.OrdinalIgnoreCase) ? block.Text : CompileCheck.ReadDisk(path),
                    CancellationToken.None);
                foreach (var d in found)
                    failures.Add($"commands/{command.Name}, block {n}: {d.Severity} line {d.Line}: {d.Text}");
            }
        }
        AssertNone(failures);
    }

    static readonly string[] mediaExtensions = [".png", ".bmp", ".jpg", ".tga", ".wav", ".ogg", ".mp3", ".b3d", ".x", ".3ds", ".md2", ".ttf"];

    [Fact]
    public void MediaPathsInCommandPagesExist()
    {
        var commands = Path.Combine(helpFolder, "commands");
        var failures = new List<string>();
        foreach (var command in FinishedImplemented)
            foreach (var block in BbBlocks(command))
                foreach (var line in block.Text.Split('\n'))
                    foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(line, "\"([^\"]*)\""))
                    {
                        var path = m.Groups[1].Value;
                        if (path.StartsWith("../", StringComparison.Ordinal))
                        {
                            var full = Path.GetFullPath(Path.Combine(commands, path));
                            if (!(full.StartsWith(Path.GetFullPath(helpFolder), StringComparison.OrdinalIgnoreCase) && (File.Exists(full) || Directory.Exists(full))))
                                failures.Add($"commands/{command.Name}: {path} is no file or folder under docs/help");
                        }
                        else if (mediaExtensions.Any(e => path.EndsWith(e, StringComparison.OrdinalIgnoreCase))
                                 && !System.Text.RegularExpressions.Regex.IsMatch(line, @"(?i)\b(Save|Write)\w*"))
                            failures.Add($"commands/{command.Name}: {path} is media outside ../media/ and ../sprites/ and the block does not create it");
                    }
        AssertNone(failures);
    }

    [Fact]
    public void SeeAlsoNamesCommands()
    {
        var failures = new List<string>();
        foreach (var command in FinishedWithPage)
        {
            var blocks = BlocksOfFile(CommandFile(command));
            var at = blocks.ToList().FindIndex(b => b is Heading h && PlainText(h.Inlines) == "See also");
            if (at < 0 || at + 1 >= blocks.Count || blocks[at + 1] is not ListBlock list)
            {
                if (command.Implemented)
                    failures.Add($"{command.Name}: See also is missing or has no list");
                continue;
            }
            if (list.Items.Count < (command.Implemented ? 2 : 1) || list.Items.Count > 6)
                failures.Add($"{command.Name}: See also has {list.Items.Count} items");
            foreach (var item in list.Items)
            {
                if (item[0] is not Paragraph { Inlines: [CodeRun run] })
                    failures.Add($"{command.Name}: a See also item is not one code span");
                else if (!CommandCatalog.Default.TryGet(run.Text, out var target))
                    failures.Add($"{command.Name}: See also names '{run.Text}', which is no command");
                else if (string.Equals(target!.Name, command.Name, StringComparison.OrdinalIgnoreCase))
                    failures.Add($"{command.Name}: See also names itself");
            }
        }
        AssertNone(failures);
    }

    [Fact]
    public void FirstSentencesAreWhole()
    {
        var failures = new List<string>();
        foreach (var command in FinishedWithPage)
        {
            var sentence = library.FirstSentence(command.Name);
            if (sentence is null)
            {
                failures.Add($"{command.Name}: no first sentence");
                continue;
            }
            if (!sentence.EndsWith('.'))
                failures.Add($"{command.Name}: the first sentence does not end with a full stop: {sentence}");
            if (sentence.Length < 20)
                failures.Add($"{command.Name}: the first sentence is short: {sentence}");
            var firstWord = new string(sentence.TakeWhile(char.IsLetterOrDigit).ToArray());
            if (string.Equals(firstWord, command.Name, StringComparison.OrdinalIgnoreCase))
                failures.Add($"{command.Name}: the first sentence starts with the command's name");
            var opening = Sentences(command);
            foreach (var abbreviation in new[] { "e.g.", "i.e.", "etc." })
                if (opening.Contains(abbreviation, StringComparison.Ordinal))
                    failures.Add($"{command.Name}: the first paragraph contains '{abbreviation}'");
        }
        AssertNone(failures);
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
                    Assert.True(target.Kind is HelpTargetKind.Page or HelpTargetKind.Example
                        || (target.Kind == HelpTargetKind.External && link.Target.StartsWith("https://", StringComparison.Ordinal)),
                        $"{id}: {link.Target} -> {target.Kind}");
                }
        }
    }

    /// <summary>A category's introduction is not a page of its own (EveryLinkResolves does not see it): the editor and the
    /// web site show it under category:..., so its links are written from the help folder (tutorials/..., cookbook/...)
    /// and must resolve from there.</summary>
    [Fact]
    public void CategoryPageLinksResolveFromTheIdTheyAreShownUnder()
    {
        foreach (var category in CommandCatalog.Default.Categories)
        {
            var shownAs = library.PageIdForCategory(category);
            foreach (var inlines in InlineGroups(library.Get(shownAs).Blocks))
                foreach (var link in inlines.OfType<LinkRun>())
                {
                    var target = library.Resolve(shownAs, link.Target);
                    Assert.True(target.Kind is HelpTargetKind.Page or HelpTargetKind.Example or HelpTargetKind.External,
                        $"{shownAs}: {link.Target} -> {target.Kind}");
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
            Assert.DoesNotContain("Channel", text, StringComparison.OrdinalIgnoreCase);
            // A window of a runnable block is small: command pages 640 x 480 at most, the other pages 800 x 600 (the tutorials').
            var onCommandPage = ((string)args[0]).StartsWith("commands/", StringComparison.Ordinal);
            var (maxWidth, maxHeight) = onCommandPage ? (640, 480) : (800, 600);
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text,
                         @"(?im)^\s*Graphics(?:3D)?\s*\(?\s*(\d+)\s*,\s*(\d+)"))
            {
                Assert.True(int.Parse(m.Groups[1].Value) <= maxWidth && int.Parse(m.Groups[2].Value) <= maxHeight, $"{args[0]}: {m.Value.Trim()}");
            }
            // Graphics3D is allowed on command pages (3D commands need it), in the cookbook's recipes and in the last two tutorials,
            // whose last block is the whole program.
            if (!onCommandPage && !((string)args[0]).StartsWith("cookbook/", StringComparison.Ordinal)
                && (string)args[0] is not ("tutorials/05-first-3d" or "tutorials/06-shadows"))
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
        Assert.Contains("146 commands", PlainText(library.Get("index").Blocks.OfType<Paragraph>().SelectMany(p => p.Inlines)));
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
