using Bolt.Ide.Core;

namespace Bolt.Ide.Tests.Core;

public class HelpLibraryTests : IDisposable
{
    readonly string root = Path.Combine(Path.GetTempPath(), "bolt-ide-help-" + Guid.NewGuid().ToString("N"));
    readonly string help;
    readonly string examples;
    readonly HelpLibrary library;

    public HelpLibraryTests()
    {
        help = Path.Combine(root, "help");
        examples = Path.Combine(root, "examples");
        Put("index.md", "# Bolt help\n\nWelcome. See [loops](language/loops.md).");
        Put("language/loops.md", "# Loops\n\nRepeat things.");
        Put("commands/lightshadows.md", "# LightShadows\n\nSwitches shadows on for a light. Second sentence.\n\n```bb\nLightShadows l, True\n```");
        Put("tutorials/01-first-window.md", "No heading here.");
        Directory.CreateDirectory(examples);
        File.WriteAllText(Path.Combine(examples, "a.bb"), "Print 1");
        library = new HelpLibrary(help, examples, CommandCatalog.Default);
    }

    public void Dispose() => Directory.Delete(root, true);

    void Put(string relative, string text)
    {
        var path = Path.Combine(help, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    static CommandInfo Cmd(string name)
    {
        Assert.True(CommandCatalog.Default.TryGet(name, out var c), name);
        return c;
    }

    [Fact]
    public void WrittenPage_IdsAndTitles()
    {
        Assert.Equal(["commands/lightshadows", "index", "language/loops", "tutorials/01-first-window"], library.AllPageIds);
        Assert.Equal("Bolt help", library.Get("index").Title);
        Assert.Equal("01-first-window", library.Get("tutorials/01-first-window").Title);
        Assert.Equal("index", library.Get("INDEX").Id.ToLowerInvariant());
    }

    [Fact]
    public void WrittenCommandPage_GetsSignatureFromCatalog()
    {
        var page = library.Get("command:LightShadows");
        Assert.Equal("LightShadows", page.Title);
        Assert.Equal(SignatureText.Of(Cmd("LightShadows")), page.Signature);
        Assert.Contains("CODE(bb)", MarkdownTests.Dump(page.Blocks));
        Assert.Equal(page.Blocks.Count, library.Get("command:lightshadows").Blocks.Count);
        Assert.Equal("command:LightShadows", library.Get("command:lightshadows").Id);
        Assert.Equal(Cmd("LightShadows").Category, page.Category);
        Assert.Equal(HelpOrigin.Bolt, page.Origin);
    }

    [Fact]
    public void GeneratedPage_ForCommandWithoutFile()
    {
        var cls = Cmd("Cls");
        var page = library.Get("command:cls");
        Assert.Equal("Cls", page.Title);
        Assert.Equal(SignatureText.Of(cls), page.Signature);
        Assert.Equal(cls.Category, page.Category);
        Assert.Equal(HelpOrigin.Blitz3D, page.Origin);
        var text = MarkdownTests.Dump(page.Blocks);
        Assert.DoesNotContain("Blitz3D command", text);
        Assert.DoesNotContain("Category:", text);
        Assert.DoesNotContain("Not implemented yet.", text);
        var links = page.Blocks.OfType<Paragraph>().SelectMany(p => p.Inlines).OfType<LinkRun>().ToList();
        var link = Assert.Single(links);
        Assert.Equal(library.PageIdForCategory(cls.Category), link.Target);
        Assert.DoesNotContain(page.Blocks, b => b is ListBlock);
    }

    static string Plain(IEnumerable<Inline> inlines) => string.Concat(inlines.Select(i => i switch
    {
        TextRun t => t.Text,
        CodeRun c => c.Text,
        LinkRun l => l.Text,
        _ => "",
    }));

    static IEnumerable<LinkRun> ListLinks(HelpPage page) =>
        page.Blocks.OfType<ListBlock>().SelectMany(l => l.Items).Select(item => ((Paragraph)item[0]).Inlines[0]).OfType<LinkRun>();

    [Fact]
    public void CategorySlug_Examples()
    {
        Assert.Equal("3d-world", HelpLibrary.CategorySlug("3D world"));
        Assert.Equal("not-implemented", HelpLibrary.CategorySlug("Not implemented"));
        Assert.Equal("camera-effects", HelpLibrary.CategorySlug("Camera effects"));
        Assert.Equal("category:maths", library.PageIdForCategory("Maths"));
    }

    [Fact]
    public void CategoryPage_ListsEveryCommandOfTheCategory()
    {
        var page = library.Get("category:maths");
        Assert.Equal("Maths", page.Title);
        Assert.Null(page.Category);
        Assert.Equal(HelpOrigin.None, page.Origin);
        var expected = CommandCatalog.Default.All.Where(c => c.Category == "Maths").Select(c => c.Name).ToList();
        Assert.NotEmpty(expected);
        Assert.Equal(expected, ListLinks(page).Select(l => l.Text).ToList());
        Assert.All(ListLinks(page), l => Assert.Equal("command:" + l.Text, l.Target));
    }

    [Fact]
    public void CategoryPage_ShowsIntroductionThenList()
    {
        Put("categories/maths.md", "Numbers and angles.");
        var fresh = new HelpLibrary(help, examples, CommandCatalog.Default);
        var page = fresh.Get("category:maths");
        Assert.Equal("Numbers and angles.", Plain(Assert.IsType<Paragraph>(page.Blocks[0]).Inlines));
        Assert.IsType<ListBlock>(page.Blocks[1]);
        Assert.Equal(2, page.Blocks.Count);
    }

    [Fact]
    public void CategoryPage_ListItemCarriesFirstSentenceOfWrittenPage()
    {
        var page = library.Get("category:" + HelpLibrary.CategorySlug(Cmd("LightShadows").Category));
        var item = page.Blocks.OfType<ListBlock>().Single().Items
            .Select(i => (Paragraph)i[0]).Single(p => ((LinkRun)p.Inlines[0]).Text == "LightShadows");
        Assert.Equal(": Switches shadows on for a light.", Plain(item.Inlines.Skip(1)));
        var plain = page.Blocks.OfType<ListBlock>().Single().Items
            .Select(i => (Paragraph)i[0]).First(p => ((LinkRun)p.Inlines[0]).Text != "LightShadows");
        Assert.Single(plain.Inlines);
    }

    [Fact]
    public void CategoryPage_WithoutIntroductionFile()
    {
        var page = library.Get("category:maths");
        Assert.Single(page.Blocks);
        Assert.IsType<ListBlock>(page.Blocks[0]);
    }

    [Fact]
    public void CategoryPage_UnknownSlug_IsNotFound()
    {
        Assert.Equal("Not found", library.Get("category:nope").Title);
        Assert.Equal("Not found", library.Get("category:").Title);
    }

    [Fact]
    public void Resolve_CategoryLink()
    {
        var found = library.Resolve("index", "category:3D-World");
        Assert.Equal(HelpTargetKind.Page, found.Kind);
        Assert.Equal("category:3d-world", found.Value);
        Assert.Equal(HelpTargetKind.Missing, library.Resolve("index", "category:nope").Kind);
    }

    [Fact]
    public void IntroductionFilesAreNotPages()
    {
        Put("categories/maths.md", "# Maths\n\nNumbers.");
        var fresh = new HelpLibrary(help, examples, CommandCatalog.Default);
        Assert.DoesNotContain(fresh.AllPageIds, id => id.StartsWith("categories", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("Not found", fresh.Get("categories/maths").Title);
        Assert.DoesNotContain(fresh.Search("Numbers"), h => h.PageId.StartsWith("categories", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CategorySlugsAreDistinct()
    {
        var slugs = CommandCatalog.Default.Categories.Select(HelpLibrary.CategorySlug).ToList();
        Assert.Equal(slugs.Count, slugs.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Search_FindsCategory()
    {
        Assert.Contains(library.Search("camera eff"), h => h.PageId == "category:camera-effects" && h.Title == "Camera effects (category)");
    }

    [Fact]
    public void GeneratedPage_BoltOwnCommand()
    {
        var page = library.Get("command:RenderCamera");
        Assert.Equal(Cmd("RenderCamera").Category, page.Category);
        Assert.Equal(HelpOrigin.Bolt, page.Origin);
        var text = MarkdownTests.Dump(page.Blocks);
        Assert.DoesNotContain("Bolt's own command", text);
        Assert.DoesNotContain("Category:", text);
    }

    [Fact]
    public void NonCommandPages_HaveNoCategoryOrOrigin()
    {
        var symbol = new Symbol(SymbolKind.Function, "Update", "#", "Update#(a,b$)", "game.bb", 12, null);
        foreach (var page in new[] { library.Get("index"), library.Get("language/loops"), library.Get("nonsense"), library.ForSymbol(symbol) })
        {
            Assert.Null(page.Category);
            Assert.Equal(HelpOrigin.None, page.Origin);
        }
    }

    [Fact]
    public void GeneratedPage_NotImplemented()
    {
        var page = library.Get("command:OpenMovie");
        var text = MarkdownTests.Dump(page.Blocks);
        Assert.Contains("Not implemented yet.", text);
        Assert.DoesNotContain("Blitz3D command", text);
        Assert.Equal(HelpOrigin.None, page.Origin);
    }

    [Fact]
    public void Resolve_Kinds()
    {
        Assert.Equal(new HelpTarget(HelpTargetKind.Page, "command:LightShadows"), library.Resolve("index", "command:lightshadows"));
        Assert.Equal(new HelpTarget(HelpTargetKind.Missing, "command:Nope"), library.Resolve("index", "command:Nope"));
        Assert.Equal(new HelpTarget(HelpTargetKind.Example, Path.GetFullPath(Path.Combine(examples, "a.bb"))), library.Resolve("index", "example:a.bb"));
        Assert.Equal(new HelpTarget(HelpTargetKind.Example, Path.GetFullPath(Path.Combine(examples, "a.bb"))), library.Resolve("index", "a.bb"));
        Assert.Equal(HelpTargetKind.Missing, library.Resolve("index", "b.bb").Kind);
        Assert.Equal(HelpTargetKind.Missing, library.Resolve("index", "example:b.bb").Kind);
        Assert.Equal(HelpTargetKind.Missing, library.Resolve("index", "example:../help/index.md").Kind);
        Assert.Equal(new HelpTarget(HelpTargetKind.Page, "language/loops"), library.Resolve("commands/LightShadows", "../language/loops.md"));
        Assert.Equal(new HelpTarget(HelpTargetKind.Page, "language/loops"), library.Resolve("index", "language/loops.md"));
        Assert.Equal(HelpTargetKind.Missing, library.Resolve("index", "language/none.md").Kind);
        Assert.Equal(HelpTargetKind.Missing, library.Resolve("index", "../../outside.md").Kind);
        Assert.Equal(new HelpTarget(HelpTargetKind.External, "https://x"), library.Resolve("index", "https://x"));
        Assert.Equal(HelpTargetKind.External, library.Resolve("index", "mailto:a@b").Kind);
        Assert.Equal(HelpTargetKind.External, library.Resolve("index", "http://x").Kind);
        Assert.Equal(HelpTargetKind.External, library.Resolve("index", "file:///x").Kind);
        Assert.Equal(new HelpTarget(HelpTargetKind.Missing, "nonsense"), library.Resolve("index", "nonsense"));
    }

    [Fact]
    public void PageIdForWord()
    {
        Assert.Equal("command:Flip", library.PageIdForWord("flip"));
        Assert.Equal("language/loops", library.PageIdForWord("Wend"));
        Assert.Equal("language/types", library.PageIdForWord("each"));
        Assert.Null(library.PageIdForWord("foo"));
        Assert.Equal("command:Cls", library.PageIdForCommand("cls"));
    }

    [Fact]
    public void Search_PrefixThenSubstring()
    {
        var hits = library.Search("light");
        Assert.NotEmpty(hits);
        var titles = hits.Select(h => h.Title).ToList();
        Assert.True(titles.IndexOf("LightShadows") >= 0 && titles.IndexOf("AmbientLight") >= 0);
        Assert.True(titles.IndexOf("LightShadows") < titles.IndexOf("AmbientLight"));
        Assert.Equal("command:LightShadows", hits.First(h => h.Title == "LightShadows").PageId);
        Assert.Empty(library.Search(""));
        Assert.Empty(library.Search("   "));
        Assert.True(library.Search("e").Count <= 50);
        Assert.Equal(50, library.Search("e").Count);
    }

    [Fact]
    public void Search_FindsKeywordsAndPageTitles()
    {
        Assert.Contains(library.Search("wend"), h => h.PageId == "language/loops");
        Assert.Contains(library.Search("Bolt help"), h => h.PageId == "index");
        Assert.Single(library.Search("lightshadows"), h => h.Title == "LightShadows");
    }

    [Fact]
    public void FirstSentence()
    {
        Assert.Equal("Switches shadows on for a light.", library.FirstSentence("LightShadows"));
        Assert.Null(library.FirstSentence("Cls"));
        Assert.Null(library.FirstSentence("Nonsense"));
    }

    [Fact]
    public void ForSymbol_NamesFileAndLine()
    {
        var symbol = new Symbol(SymbolKind.Function, "Update", "#", "Update#(a,b$)", @"C:\a\game.bb", 12, null);
        var page = library.ForSymbol(symbol);
        Assert.Equal("Update", page.Title);
        Assert.Equal("Update#(a,b$)", page.Signature);
        var links = page.Blocks.OfType<Paragraph>().SelectMany(p => p.Inlines).OfType<LinkRun>().ToList();
        Assert.Equal("source:" + symbol.File + "|12", Assert.Single(links).Target);
        Assert.Contains("12", MarkdownTests.Dump(page.Blocks));
    }

    [Fact]
    public void HelpLibrary_MissingFolder_GivesGeneratedPagesOnly()
    {
        foreach (var lib in new[] { new HelpLibrary(null, null, CommandCatalog.Default), new HelpLibrary(Path.Combine(root, "nope"), Path.Combine(root, "nope2"), CommandCatalog.Default) })
        {
            Assert.Equal("Not found", lib.Get("index").Title);
            Assert.Equal("Cls", lib.Get("command:Cls").Title);
            Assert.Empty(lib.AllPageIds);
            Assert.Equal(HelpTargetKind.Missing, lib.Resolve("index", "example:a.bb").Kind);
        }
    }

    [Fact]
    public void UnknownPage_NeverThrows()
    {
        foreach (var id in new[] { "", "nonsense", "command:", "command:Nope", "../x", "a/../../b", "command:\0" })
        {
            var page = library.Get(id);
            Assert.Equal("Not found", page.Title);
            Assert.Contains(id, MarkdownTests.Dump(page.Blocks));
        }
    }

    [Fact]
    public void RepositoryHelp_EveryLinkResolves()
    {
        var repo = ScannerTests.RepoRoot();
        var lib = new HelpLibrary(Path.Combine(repo, "docs", "help"), Path.Combine(repo, "samples", "blitz"), CommandCatalog.Default);
        Assert.Contains("index", lib.AllPageIds);
        Assert.Contains("examples", lib.AllPageIds);
        foreach (var id in lib.AllPageIds)
        {
            var page = lib.Get(id);
            Assert.NotEqual("Not found", page.Title);
            foreach (var link in LinksOf(page.Blocks))
            {
                var target = lib.Resolve(id, link.Target);
                Assert.True(target.Kind is HelpTargetKind.Page or HelpTargetKind.Example
                    || (target.Kind == HelpTargetKind.External && link.Target.StartsWith("https://", StringComparison.Ordinal)),
                    $"{id}: {link.Target} -> {target.Kind}");
            }
        }
    }

    [Fact]
    public void RepositoryHelp_CommandPagesNameCommands()
    {
        var folder = Path.Combine(ScannerTests.RepoRoot(), "docs", "help", "commands");
        if (!Directory.Exists(folder))
            return;
        foreach (var file in Directory.GetFiles(folder, "*.md"))
            Assert.True(CommandCatalog.Default.TryGet(Path.GetFileNameWithoutExtension(file), out _), file);
    }

    static IEnumerable<LinkRun> LinksOf(IEnumerable<Block> blocks)
    {
        foreach (var block in blocks)
        {
            IEnumerable<Inline> inlines = block switch
            {
                Heading h => h.Inlines,
                Paragraph p => p.Inlines,
                ListBlock l => LinksOf(l.Items.SelectMany(i => i)).Cast<Inline>(),
                Table t => t.Header.Concat(t.Rows.SelectMany(r => r)).SelectMany(c => c),
                _ => [],
            };
            foreach (var link in inlines.OfType<LinkRun>())
                yield return link;
        }
    }
}
