using System.Text;

namespace Bolt.Ide.Core;

/// <summary>The help the panes show: written pages (Markdown files under the help folder) and pages generated for every
/// command and source symbol. Either folder may be null or absent.</summary>
public sealed class HelpLibrary
{
    const string CommandPrefix = "command:";
    const string CommandsFolder = "commands/";
    const string CategoryPrefix = "category:";
    const string CategoriesFolder = "categories/";
    const int MaxHits = 50;

    static readonly Dictionary<string, string> keywordPages = BuildKeywordPages();

    readonly string? helpFolder;
    readonly string? examplesFolder;
    readonly CommandCatalog catalog;
    readonly Dictionary<string, string> files = new(StringComparer.OrdinalIgnoreCase);     // page id → file
    readonly Dictionary<string, string> introductions = new(StringComparer.OrdinalIgnoreCase);   // category slug → file
    readonly Dictionary<string, string> categoryBySlug = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, HelpPage> written = new(StringComparer.OrdinalIgnoreCase);

    public HelpLibrary(string? helpFolder, string? examplesFolder, CommandCatalog catalog)
    {
        this.helpFolder = helpFolder;
        this.examplesFolder = examplesFolder;
        this.catalog = catalog;
        foreach (var title in catalog.Categories)
            categoryBySlug[CategorySlug(title)] = title;
        ScanHelpFolder();
        AllPageIds = files.Keys.Order(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Written pages only.</summary>
    public IReadOnlyList<string> AllPageIds { get; }

    /// <summary>Lower case; each run of characters other than letters and digits becomes one "-"; trimmed.</summary>
    public static string CategorySlug(string title)
    {
        var slug = new StringBuilder();
        var gap = false;
        foreach (var ch in title ?? "")
        {
            if (char.IsLetterOrDigit(ch))
            {
                if (gap && slug.Length > 0)
                    slug.Append('-');
                gap = false;
                slug.Append(char.ToLowerInvariant(ch));
            }
            else
            {
                gap = true;
            }
        }
        return slug.ToString();
    }

    public string PageIdForCategory(string title) => CategoryPrefix + CategorySlug(title);

    public string PageIdForCommand(string name) =>
        CommandPrefix + (catalog.TryGet(name, out var command) ? command.Name : name);

    /// <summary>A command's page; else the language page of a keyword (even before it is written); else null.</summary>
    public string? PageIdForWord(string word)
    {
        word = word.Trim();
        if (word.Length == 0)
            return null;
        if (catalog.TryGet(word, out var command))
            return CommandPrefix + command.Name;
        return keywordPages.GetValueOrDefault(word.ToLowerInvariant());
    }

    /// <summary>Never throws: an unknown id gives a page titled "Not found" naming it.</summary>
    public HelpPage Get(string pageId)
    {
        pageId ??= "";
        if (pageId.StartsWith(CommandPrefix, StringComparison.OrdinalIgnoreCase))
            return GetCommandPage(pageId[CommandPrefix.Length..].Trim()) ?? NotFound(pageId);
        if (pageId.StartsWith(CategoryPrefix, StringComparison.OrdinalIgnoreCase))
            return GetCategoryPage(pageId[CategoryPrefix.Length..].Trim()) ?? NotFound(pageId);
        return GetWritten(pageId, null) ?? NotFound(pageId);
    }

    public HelpPage ForSymbol(Symbol symbol)
    {
        var declaration = symbol.Detail.Length > 0 ? symbol.Detail : symbol.Name + symbol.Tag;
        var where = $"{Describe(symbol.Kind)} declared in {Path.GetFileName(symbol.File)}, line {symbol.Line}.";
        var blocks = new List<Block> { Text(where) };
        if (symbol.Owner is not null)
            blocks.Add(Text("Belongs to " + symbol.Owner + "."));
        blocks.Add(new Paragraph([new LinkRun("Go to the source", $"source:{symbol.File}|{symbol.Line}")]));
        return new HelpPage("symbol:" + symbol.Name, symbol.Name, declaration, blocks);
    }

    public HelpTarget Resolve(string fromPageId, string target)
    {
        target ??= "";
        if (target.StartsWith(CommandPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var name = target[CommandPrefix.Length..].Trim();
            return catalog.TryGet(name, out var command)
                ? new HelpTarget(HelpTargetKind.Page, CommandPrefix + command.Name)
                : Missing(target);
        }
        if (target.StartsWith(CategoryPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var slug = target[CategoryPrefix.Length..].Trim();
            return categoryBySlug.TryGetValue(slug, out var title)
                ? new HelpTarget(HelpTargetKind.Page, PageIdForCategory(title))
                : Missing(target);
        }
        if (target.StartsWith("example:", StringComparison.OrdinalIgnoreCase))
            return ResolveExample(target, target["example:".Length..]);
        // examples.md lists its programs as plain relative links (the format ExamplesList reads), so those open as examples too.
        if (target.EndsWith(".bb", StringComparison.OrdinalIgnoreCase) && !target.Contains(':'))
            return ResolveExample(target, target);
        foreach (var scheme in new[] { "http:", "https:", "mailto:", "file:" })
            if (target.StartsWith(scheme, StringComparison.OrdinalIgnoreCase))
                return new HelpTarget(HelpTargetKind.External, target);
        if (target.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
            return ResolvePage(fromPageId ?? "", target);
        return Missing(target);
    }

    public IReadOnlyList<HelpSearchHit> Search(string query)
    {
        query = (query ?? "").Trim();
        if (query.Length == 0)
            return [];

        var candidates = new List<HelpSearchHit>();
        foreach (var command in catalog.All)
            candidates.Add(new HelpSearchHit(command.Name, CommandPrefix + command.Name));
        foreach (var keyword in catalog.Keywords)
            if (keywordPages.TryGetValue(keyword, out var page) && !catalog.TryGet(keyword, out _))
                candidates.Add(new HelpSearchHit(keyword, page));
        foreach (var title in catalog.Categories)
            candidates.Add(new HelpSearchHit(title + " (category)", PageIdForCategory(title)));
        foreach (var id in AllPageIds)
            if (!IsCommandPageId(id))
                candidates.Add(new HelpSearchHit(Get(id).Title, id));

        var hits = new List<(int Rank, HelpSearchHit Hit)>();
        foreach (var candidate in candidates)
        {
            var at = candidate.Title.IndexOf(query, StringComparison.OrdinalIgnoreCase);
            if (at >= 0)
                hits.Add((at == 0 ? 0 : 1, candidate));
        }
        return hits.OrderBy(h => h.Rank).Select(h => h.Hit).Take(MaxHits).ToList();
    }

    /// <summary>The first sentence of the first paragraph of the command's written page; null when there is none.</summary>
    public string? FirstSentence(string commandName)
    {
        if (!files.ContainsKey(CommandsFolder + commandName))
            return null;
        var page = GetWritten(CommandsFolder + commandName, null);
        var paragraph = page?.Blocks.OfType<Paragraph>().FirstOrDefault();
        if (paragraph is null)
            return null;
        var text = PlainText(paragraph.Inlines).Trim();
        for (var i = 0; i < text.Length; i++)
            if (text[i] == '.' && (i + 1 == text.Length || char.IsWhiteSpace(text[i + 1])))
                return text[..(i + 1)];
        return text.Length > 0 ? text : null;
    }

    HelpPage? GetCommandPage(string name)
    {
        var known = catalog.TryGet(name, out var command);
        var declared = known ? command!.Name : name;
        var id = CommandPrefix + declared;
        var isFileName = name.Length > 0 && name.IndexOfAny(['/', '\\', '\0']) < 0;
        if (isFileName && files.ContainsKey(CommandsFolder + name) && GetWritten(CommandsFolder + name, declared) is { } page)
            return known
                ? page with { Id = id, Signature = SignatureText.Of(command!), Category = command!.Category, Origin = OriginOf(command) }
                : page with { Id = id, Signature = null };
        return known ? Generate(command!) : null;
    }

    HelpPage? GetCategoryPage(string slug)
    {
        if (!categoryBySlug.TryGetValue(slug, out var title))
            return null;
        var blocks = new List<Block>();
        if (introductions.TryGetValue(slug, out var file))
        {
            try
            {
                blocks.AddRange(Markdown.Parse(File.ReadAllText(file, Encoding.UTF8)));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
        var items = new List<IReadOnlyList<Block>>();
        foreach (var command in catalog.All.Where(c => c.Category == title))
        {
            var inlines = new List<Inline> { new LinkRun(command.Name, CommandPrefix + command.Name) };
            if (FirstSentence(command.Name) is { } sentence)
                inlines.Add(new TextRun(": " + sentence, false, false));
            items.Add([new Paragraph(inlines)]);
        }
        blocks.Add(new ListBlock(false, items));
        return new HelpPage(PageIdForCategory(title), title, null, blocks);
    }

    static HelpOrigin OriginOf(CommandInfo command) => !command.Implemented ? HelpOrigin.None : command.Origin == CommandOrigin.Bolt ? HelpOrigin.Bolt : HelpOrigin.Blitz3D;

    /// <summary>The page of a command without a written one. Its category and origin are the page's data, drawn by the
    /// view above and beside the title.</summary>
    HelpPage Generate(CommandInfo command)
    {
        var blocks = new List<Block>();
        if (!command.Implemented)
            blocks.Add(Text("Not implemented yet."));
        blocks.Add(new Paragraph([
            new TextRun("See all the commands of the category ", false, false),
            new LinkRun(command.Category, PageIdForCategory(command.Category)),
            new TextRun(".", false, false),
        ]));
        return new HelpPage(CommandPrefix + command.Name, command.Name, SignatureText.Of(command), blocks, command.Category, OriginOf(command));
    }

    /// <param name="titleOverride">The command's declared name for a command page; else the title is the first level-1 heading.</param>
    HelpPage? GetWritten(string pageId, string? titleOverride)
    {
        if (!files.TryGetValue(pageId, out var file))
            return null;
        var key = pageId;
        if (titleOverride is null && written.TryGetValue(key, out var cached))
            return cached;
        string text;
        try
        {
            text = File.ReadAllText(file, Encoding.UTF8);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
        var blocks = Markdown.Parse(text);
        var heading = blocks.OfType<Heading>().FirstOrDefault(h => h.Level == 1);
        var title = titleOverride ?? (heading is not null ? PlainText(heading.Inlines).Trim() : Path.GetFileNameWithoutExtension(file));
        string? signature = null;
        if (IsCommandPageId(pageId) && catalog.TryGet(pageId[CommandsFolder.Length..], out var command))
            signature = SignatureText.Of(command);
        var page = new HelpPage(pageId, title, signature, blocks);
        if (titleOverride is null)
            written[key] = page;
        return page;
    }

    bool IsCommandPageId(string id) =>
        id.StartsWith(CommandsFolder, StringComparison.OrdinalIgnoreCase) && catalog.TryGet(id[CommandsFolder.Length..], out _);

    static HelpPage NotFound(string pageId) =>
        new(pageId, "Not found", null, [Text($"There is no help page \"{pageId}\".")]);

    static HelpTarget Missing(string target) => new(HelpTargetKind.Missing, target);

    HelpTarget ResolveExample(string target, string relative)
    {
        relative = relative.Trim();
        if (examplesFolder is null || relative.Length == 0)
            return Missing(target);
        try
        {
            var folder = Path.GetFullPath(examplesFolder);
            var full = Path.GetFullPath(Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar)));
            var inside = full.StartsWith(folder.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            return inside && File.Exists(full) ? new HelpTarget(HelpTargetKind.Example, full) : Missing(target);
        }
        catch (ArgumentException)
        {
            return Missing(target);
        }
    }

    HelpTarget ResolvePage(string fromPageId, string target)
    {
        var segments = new List<string>();
        var from = fromPageId.StartsWith(CommandPrefix, StringComparison.OrdinalIgnoreCase) ? CommandsFolder + "x" : fromPageId;
        var slash = from.LastIndexOf('/');
        if (slash >= 0)
            segments.AddRange(from[..slash].Split('/'));
        foreach (var part in target.Replace('\\', '/').Split('/'))
        {
            if (part is "" or ".")
                continue;
            if (part == "..")
            {
                if (segments.Count == 0)
                    return Missing(target);
                segments.RemoveAt(segments.Count - 1);
            }
            else
            {
                segments.Add(part);
            }
        }
        var id = string.Join('/', segments);
        id = id[..^".md".Length];
        // Report the id as it is stored, not as it was written.
        var found = files.Keys.FirstOrDefault(k => string.Equals(k, id, StringComparison.OrdinalIgnoreCase));
        return found is null ? Missing(target) : new HelpTarget(HelpTargetKind.Page, found);
    }

    void ScanHelpFolder()
    {
        if (helpFolder is null || !Directory.Exists(helpFolder))
            return;
        try
        {
            var root = Path.GetFullPath(helpFolder);
            foreach (var file in Directory.EnumerateFiles(root, "*.md", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(root, file).Replace('\\', '/');
                var id = relative[..^".md".Length];
                // The introductions of the category pages are parts of those pages, not pages of their own.
                if (id.StartsWith(CategoriesFolder, StringComparison.OrdinalIgnoreCase))
                    introductions[id[CategoriesFolder.Length..]] = file;
                else
                    files[id] = file;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    static Paragraph Text(string text) => new([new TextRun(text, false, false)]);

    static string PlainText(IEnumerable<Inline> inlines) => string.Concat(inlines.Select(i => i switch
    {
        TextRun t => t.Text,
        CodeRun c => c.Text,
        LinkRun l => l.Text,
        _ => "",
    }));

    static string Describe(SymbolKind kind) => kind switch
    {
        SymbolKind.Function => "Function",
        SymbolKind.Type => "Type",
        SymbolKind.Field => "Field",
        SymbolKind.Global => "Global variable",
        SymbolKind.Const => "Constant",
        SymbolKind.Array => "Array",
        SymbolKind.Label => "Label",
        SymbolKind.Parameter => "Parameter",
        _ => "Local variable",
    };

    static Dictionary<string, string> BuildKeywordPages()
    {
        var pages = new Dictionary<string, string[]>
        {
            ["language/loops"] = ["while", "wend", "for", "to", "step", "next", "repeat", "until", "forever", "exit"],
            ["language/conditions"] = ["if", "then", "else", "elseif", "endif", "select", "case", "default"],
            ["language/functions"] = ["function", "return"],
            ["language/types"] = ["type", "field", "new", "delete", "each", "first", "last", "before", "after", "insert", "null", "object", "handle"],
            ["language/arrays"] = ["dim"],
            ["language/variables"] = ["global", "local", "const", "int", "float", "str", "true", "false", "pi"],
            ["language/operators"] = ["and", "or", "xor", "not", "shl", "shr", "sar", "mod", "abs", "sgn"],
            ["language/data"] = ["data", "read", "restore"],
            ["language/include"] = ["include"],
            ["language/goto"] = ["goto", "gosub"],
        };
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (page, words) in pages)
            foreach (var word in words)
                map[word] = page;
        return map;
    }
}
