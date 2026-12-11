using System.Text.RegularExpressions;
using Bolt.Ide.Core;

namespace Bolt.Ide.Tests.Core;

/// <summary>The media of the example programs: every file outside the folders with credits of their own (the island, the level, the shark, each game) is credited in samples/blitz/CREDITS.md
/// (or listed there as made for Bolt), every row is whole, and a program that loads a credited work has a help page with
/// a "## Media" section and the author in its own header. The checks take their folders as arguments, so the last test
/// can show each of them fail on a tree that breaks the rules.</summary>
public sealed partial class ExampleMediaTests
{
    static readonly string repo = ScannerTests.RepoRoot();
    static readonly string samples = Path.Combine(repo, "samples", "blitz");
    static readonly string help = Path.Combine(repo, "docs", "help");

    static readonly string[] MediaExtensions = [".png", ".bmp", ".jpg", ".tga", ".wav", ".ogg", ".mp3", ".b3d", ".x", ".3ds", ".md2", ".ttf", ".jpeg", ".gif", ".dds", ".flac"];
    static readonly string[] Licences = ["CC0", "CC-BY 3.0", "CC-BY 4.0", "OGA-BY 3.0", "OGA-BY 4.0", "CC-BY-SA 3.0", "CC-BY-SA 4.0"];
    const long MaxCreditedBytes = 15L * 1024 * 1024;

    [GeneratedRegex(@"""([^""\r\n]*)""")]
    private static partial Regex Quoted();

    [GeneratedRegex(@"https://[^\s)>\]]+")]
    private static partial Regex Url();

    sealed record Row(string File, string Work, string Author, string Licence, string Page, string Changed);

    /// <summary>The table rows of CREDITS.md and the items of "## Made for Bolt" (paths; a folder ends with "/").</summary>
    sealed record Credits(List<Row> Rows, List<string> MadeForBolt);

    static string Plain(string cell) => cell.Trim().Trim('`').Trim();

    static Credits ReadCredits(string samplesFolder)
    {
        var rows = new List<Row>();
        var made = new List<string>();
        var inMade = false;
        var header = true;
        foreach (var line in File.ReadAllLines(Path.Combine(samplesFolder, "CREDITS.md")))
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                inMade = line.Trim() == "## Made for Bolt";
                continue;
            }
            if (inMade)
            {
                if (line.TrimStart().StartsWith("- ", StringComparison.Ordinal))
                {
                    var m = Regex.Match(line, "`([^`]+)`");
                    if (m.Success)
                        made.Add(m.Groups[1].Value);
                }
                continue;
            }
            if (!line.StartsWith('|'))
                continue;
            var cells = line.Trim().Trim('|').Split('|').Select(c => c.Trim()).ToArray();
            if (cells.Length != 6 || cells.All(c => c.All(ch => ch is '-' or ':' or ' ')))
                continue;
            if (header && Plain(cells[0]) == "File")
            {
                header = false;
                continue;
            }
            rows.Add(new Row(Plain(cells[0]), cells[1], cells[2], cells[3], cells[4], cells[5]));
        }
        return new Credits(rows, made);
    }

    static IEnumerable<string> Under(string folder, string pattern = "*") =>
        Directory.GetFiles(folder, pattern, SearchOption.AllDirectories);

    static string Relative(string root, string path) => Path.GetRelativePath(root, path).Replace('\\', '/');

    /// <summary>Folders whose media has a CREDITS.md of its own, linked from the main one: the island demo, the Quake 3
    /// level (GPL, with its licence text beside it) and the dancing shark.</summary>
    static readonly string[] OwnCredits = ["island/", "level/", "shark/", "games/nimbus-roll/", "games/emberwall/", "games/tensile/", "games/cargo-hill/", "games/dustline/"];

    static bool InIsland(string relative) => OwnCredits.Any(f => relative.StartsWith(f, StringComparison.OrdinalIgnoreCase));

    static bool IsMedia(string path) => MediaExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>Does the credit entry (a file, "folder/*" or a folder ending in "/") cover the relative path?</summary>
    static bool Covers(string entry, string relative)
    {
        if (entry.EndsWith("/*", StringComparison.Ordinal))
            return relative.StartsWith(entry[..^1], StringComparison.OrdinalIgnoreCase);
        if (entry.EndsWith('/'))
            return relative.StartsWith(entry, StringComparison.OrdinalIgnoreCase);
        return string.Equals(entry, relative, StringComparison.OrdinalIgnoreCase);
    }

    static IEnumerable<string> Files(string samplesFolder, string entry)
    {
        if (entry.EndsWith("/*", StringComparison.Ordinal) || entry.EndsWith('/'))
        {
            var folder = Path.Combine(samplesFolder, entry.TrimEnd('*', '/').Replace('/', Path.DirectorySeparatorChar));
            return Directory.Exists(folder) ? Under(folder) : [];
        }
        var file = Path.Combine(samplesFolder, entry.Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(file) ? [file] : [];
    }

    // ----- the checks: each returns what is wrong

    static List<string> MediaNotCredited(string samplesFolder)
    {
        var credits = ReadCredits(samplesFolder);
        var failures = new List<string>();
        foreach (var file in Under(samplesFolder).Where(IsMedia))
        {
            var relative = Relative(samplesFolder, file);
            if (InIsland(relative))
                continue;
            if (!credits.Rows.Any(r => Covers(r.File, relative)) && !credits.MadeForBolt.Any(e => Covers(e, relative)))
                failures.Add($"{relative} is in neither the table of CREDITS.md nor 'Made for Bolt'");
        }
        foreach (var entry in credits.MadeForBolt)
        {
            if (entry.EndsWith('/') && !entry.StartsWith("sprites/", StringComparison.Ordinal))
                failures.Add($"'Made for Bolt' lists the folder {entry}; only sprites/ may be a folder");
            if (!Files(samplesFolder, entry).Any())
                failures.Add($"'Made for Bolt' lists {entry}, which does not exist");
            foreach (var file in Files(samplesFolder, entry))
                if (credits.Rows.Any(r => Covers(r.File, Relative(samplesFolder, file))))
                    failures.Add($"'Made for Bolt' lists {entry}, which is also a row of the table");
        }
        return failures;
    }

    static List<string> BadRows(string samplesFolder)
    {
        var failures = new List<string>();
        foreach (var row in ReadCredits(samplesFolder).Rows)
        {
            if (!Files(samplesFolder, row.File).Any())
                failures.Add($"{row.File}: no such file or folder with files");
            if (!Licences.Contains(row.Licence))
                failures.Add($"{row.File}: the licence '{row.Licence}' is not an accepted one");
            if (Url().Match(row.Page) is not { Success: true } url || !url.Value.StartsWith("https://opengameart.org/", StringComparison.Ordinal))
                failures.Add($"{row.File}: the page '{row.Page}' is not an https://opengameart.org/ link");
            if (string.IsNullOrWhiteSpace(row.Author))
                failures.Add($"{row.File}: no author");
            if (string.IsNullOrWhiteSpace(row.Work))
                failures.Add($"{row.File}: no work");
            if (row.Changed is not ("yes" or "no"))
                failures.Add($"{row.File}: 'Changed' is '{row.Changed}', not yes or no");
        }
        return failures;
    }

    static string PageUrl(Row row) => Url().Match(row.Page).Value;

    static IEnumerable<ExampleEntry> Listed(string helpFolder, string samplesFolder) =>
        ExamplesList.Load(Path.Combine(helpFolder, "examples.md"), samplesFolder);

    static string ProgramText(string path) => File.ReadAllText(path, System.Text.Encoding.Latin1);

    static string HeaderComment(string text)
    {
        var block = new List<string>();
        foreach (var line in text.ReplaceLineEndings("\n").Split('\n'))
        {
            var t = line.Trim();
            if (t.Length == 0 && block.Count == 0)
                continue;
            if (!t.StartsWith(';'))
                break;
            block.Add(t);
        }
        return string.Join("\n", block);
    }

    static string? Section(string markdown, string heading)
    {
        var lines = markdown.ReplaceLineEndings("\n").Split('\n');
        var start = Array.FindIndex(lines, l => l.Trim() == heading);
        if (start < 0)
            return null;
        var rest = lines.Skip(start + 1).TakeWhile(l => !l.StartsWith("## ", StringComparison.Ordinal));
        return string.Join("\n", rest);
    }

    static List<string> ProgramsMissingMediaSection(string samplesFolder, string helpFolder)
    {
        var rows = ReadCredits(samplesFolder).Rows;
        var failures = new List<string>();
        foreach (var entry in Listed(helpFolder, samplesFolder).Where(e => !InIsland(Relative(samplesFolder, e.Path))))
        {
            var text = ProgramText(entry.Path);
            var folder = Path.GetDirectoryName(entry.Path)!;
            var used = new List<Row>();
            foreach (Match m in Quoted().Matches(text))
            {
                var relative = Relative(samplesFolder, Path.GetFullPath(Path.Combine(folder, m.Groups[1].Value.Replace('/', Path.DirectorySeparatorChar))));
                used.AddRange(rows.Where(r => Covers(r.File, relative)));
            }
            if (used.Count == 0)
                continue;
            var name = Relative(samplesFolder, entry.Path);
            var pagePath = entry.HelpPageId is null ? null : Path.Combine(helpFolder, entry.HelpPageId.Replace('/', Path.DirectorySeparatorChar) + ".md");
            if (pagePath is null || !File.Exists(pagePath))
            {
                failures.Add($"{name}: loads credited media but has no help page");
                continue;
            }
            var media = Section(File.ReadAllText(pagePath), "## Media");
            var comment = HeaderComment(text);
            if (media is null)
            {
                failures.Add($"{name}: its page has no '## Media' section");
                continue;
            }
            foreach (var row in used.DistinctBy(r => r.File))
            {
                if (!media.Contains(row.Author, StringComparison.Ordinal))
                    failures.Add($"{name}: '## Media' does not name the author {row.Author}");
                if (!media.Contains(PageUrl(row), StringComparison.Ordinal))
                    failures.Add($"{name}: '## Media' does not link {PageUrl(row)}");
                if (!media.Contains(row.Licence, StringComparison.Ordinal))
                    failures.Add($"{name}: '## Media' does not name the licence {row.Licence}");
                if (!comment.Contains(row.Author, StringComparison.Ordinal))
                    failures.Add($"{name}: the first comment block does not name the author {row.Author}");
                if (!comment.Contains(row.Licence, StringComparison.Ordinal))
                    failures.Add($"{name}: the first comment block does not name the licence {row.Licence}");
                if (!comment.Contains(PageUrl(row), StringComparison.Ordinal))
                    failures.Add($"{name}: the first comment block does not link {PageUrl(row)}");
            }
        }
        return failures;
    }

    static List<string> NewProgramsAndMediaBreakNamingRules(string samplesFolder, string helpFolder)
    {
        var failures = new List<string>();
        foreach (var entry in Listed(helpFolder, samplesFolder).Where(e => e.Group is "Examples" or "Games"))
            foreach (Match m in Quoted().Matches(ProgramText(entry.Path)))
            {
                var s = m.Groups[1].Value;
                if (s.Contains('\\') || Regex.IsMatch(s, @"^[A-Za-z]:[\\/]"))
                    failures.Add($"{Relative(samplesFolder, entry.Path)}: the string \"{s}\" has a backslash or a drive letter");
            }
        foreach (var file in Under(samplesFolder).Where(IsMedia))
        {
            var relative = Relative(samplesFolder, file);
            if (InIsland(relative))
                continue;
            if (Path.GetFileName(file) != Path.GetFileName(file).ToLowerInvariant())
                failures.Add($"{relative}: the file name is not lower case");
        }
        return failures;
    }

    // ----- the tests on the repository

    [Fact]
    public void EveryMediaFileIsCredited() => Assert.Empty(MediaNotCredited(samples));

    [Fact]
    public void EveryCreditRowIsWhole() => Assert.Empty(BadRows(samples));

    [Fact]
    public void ProgramsUsingCreditedMediaHaveAMediaSection() => Assert.Empty(ProgramsMissingMediaSection(samples, help));

    [Fact]
    public void NewMediaNamesAreLowerCase_AndProgramsUseNoBackslashOrDrive() =>
        Assert.Empty(NewProgramsAndMediaBreakNamingRules(samples, help));

    [Fact]
    public void NewMediaIsSmall()
    {
        var total = ReadCredits(samples).Rows.SelectMany(r => Files(samples, r.File)).Distinct().Sum(f => new FileInfo(f).Length);
        Assert.True(total <= MaxCreditedBytes, $"the credited files total {total} bytes, over {MaxCreditedBytes}");
    }

    [Fact]
    public void MediaNoticeExists()
    {
        var notice = File.ReadAllText(Path.Combine(samples, "MEDIA-LICENCE.md"));
        Assert.Contains("CREDITS.md", notice);
        Assert.Contains("belongs to its authors", notice);
    }

    [Fact]
    public void CreditsLinksTheIslandsCredits()
    {
        var credits = File.ReadAllText(Path.Combine(samples, "CREDITS.md"));
        Assert.Contains("(island/CREDITS.md)", credits);
        Assert.True(File.Exists(Path.Combine(samples, "island", "CREDITS.md")));
        foreach (var folder in OwnCredits)
        {
            Assert.Contains($"({folder}CREDITS.md)", credits);
            Assert.True(File.Exists(Path.Combine(samples, folder.TrimEnd('/'), "CREDITS.md")), folder);
        }
        Assert.Contains("`media/checker.png`", Section(credits, "## Made for Bolt"));   // media/ also holds downloaded works now
        Assert.Contains("`sprites/`", Section(credits, "## Made for Bolt"));
    }

    [Fact]
    public void EveryCategoryHasAnExample()
    {
        var failures = new List<string>();
        var categories = CommandCatalog.Default.All.Where(c => c.Implemented).Select(c => c.Category).Distinct().Order();
        foreach (var category in categories)
        {
            var file = Path.Combine(help, "categories", HelpLibrary.CategorySlug(category) + ".md");
            var text = File.ReadAllText(file);
            var linksExample = text.Contains("](example:", StringComparison.Ordinal) || text.Contains("](tutorials/", StringComparison.Ordinal)
                || text.Contains("](page:tutorials/", StringComparison.Ordinal);
            var none = text.Contains("There is no example for this category.", StringComparison.Ordinal);
            if (none && category != "MD2")
                failures.Add($"{category}: only MD2 may say there is no example");
            else if (!linksExample && !none)
                failures.Add($"{category}: its introduction links no example or tutorial");
        }
        Assert.True(failures.Count == 0, Environment.NewLine + string.Join(Environment.NewLine, failures));
    }

    // ----- the checks themselves: a tree that breaks every rule

    [Fact]
    public void TheChecksFindWhatIsWrong()
    {
        var root = Path.Combine(Path.GetTempPath(), "bolt-media-" + Guid.NewGuid().ToString("N"));
        try
        {
            var s = Path.Combine(root, "samples");
            var h = Path.Combine(root, "help");
            Directory.CreateDirectory(Path.Combine(s, "gems"));
            Directory.CreateDirectory(Path.Combine(s, "island"));
            Directory.CreateDirectory(Path.Combine(h, "examples"));
            File.WriteAllText(Path.Combine(s, "gems", "Gem.PNG"), "x");
            File.WriteAllText(Path.Combine(s, "gems", "stray.wav"), "x");
            File.WriteAllText(Path.Combine(s, "island", "free.png"), "x");
            File.WriteAllText(Path.Combine(s, "game.bb"), "; by Nobody\nLoadImage(\"gems/Gem.PNG\")\nx$ = \"C:\\a\\b.png\"\ny$ = \"C:/a.png\"\n");
            File.WriteAllText(Path.Combine(h, "examples.md"), "## Examples\n- [Game](game.bb): A game. (help: examples/game)\n");
            File.WriteAllText(Path.Combine(h, "examples", "game.md"), "# Game\n\n## Media\n\nSomeone Else, https://opengameart.org/other\n");
            File.WriteAllText(Path.Combine(s, "CREDITS.md"),
                "# Credits\n\n| File | Work | Author | Licence | Page | Changed |\n|---|---|---|---|---|---|\n"
                + "| `gems/Gem.PNG` | Gem | Somebody | GPL | https://example.com/x | maybe |\n"
                + "| `gone.png` | Gone |  | CC0 | https://opengameart.org/content/gone | no |\n\n## Made for Bolt\n\n- `gems/Gem.PNG`\n- `missing.png`\n- `other/`\n");

            var notCredited = MediaNotCredited(s);
            Assert.Contains("gems/stray.wav is in neither the table of CREDITS.md nor 'Made for Bolt'", notCredited);
            Assert.Contains(notCredited, f => f.Contains("gems/Gem.PNG, which is also a row"));
            Assert.Contains(notCredited, f => f.Contains("missing.png, which does not exist"));
            Assert.Contains(notCredited, f => f.Contains("other/; only sprites/ may be a folder"));
            var rows = BadRows(s);
            Assert.Contains(rows, f => f.Contains("gone.png: no such file"));
            Assert.Contains(rows, f => f.Contains("GPL"));
            Assert.Contains(rows, f => f.Contains("example.com"));
            Assert.Contains(rows, f => f.Contains("no author"));
            Assert.Contains(rows, f => f.Contains("maybe"));
            var pages = ProgramsMissingMediaSection(s, h);
            Assert.Contains(pages, f => f.StartsWith("game.bb: '## Media' does not name the author Somebody", StringComparison.Ordinal));
            Assert.Contains(pages, f => f.Contains("does not link https://example.com/x"));
            Assert.Contains(pages, f => f.Contains("the first comment block does not name the author Somebody"));
            Assert.Contains(pages, f => f.Contains("'## Media' does not name the licence GPL"));
            Assert.Contains(pages, f => f.Contains("the first comment block does not name the licence GPL"));
            Assert.Contains(pages, f => f.Contains("the first comment block does not link https://example.com/x"));
            var naming = NewProgramsAndMediaBreakNamingRules(s, h);
            Assert.Contains(naming, f => f.Contains("backslash or a drive letter"));
            Assert.Contains(naming, f => f.Contains("gems/Gem.PNG: the file name is not lower case"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
