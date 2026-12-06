using System.Text;
using System.Text.RegularExpressions;

namespace Bolt.Ide.Core;

public abstract record Block;
public sealed record Heading(int Level, IReadOnlyList<Inline> Inlines) : Block;
public sealed record Paragraph(IReadOnlyList<Inline> Inlines) : Block;

/// <param name="Info">The fence's words, e.g. "bb run".</param>
public sealed record CodeBlock(string Info, string Text) : Block;
public sealed record ListBlock(bool Ordered, IReadOnlyList<IReadOnlyList<Block>> Items) : Block;
public sealed record Table(IReadOnlyList<IReadOnlyList<Inline>> Header, IReadOnlyList<IReadOnlyList<IReadOnlyList<Inline>>> Rows) : Block;

public abstract record Inline;
public sealed record TextRun(string Text, bool Bold, bool Italic) : Inline;
public sealed record CodeRun(string Text) : Inline;
public sealed record LinkRun(string Text, string Target) : Inline;

/// <summary>The small Markdown subset the help pages use: ATX headings, fenced code, one-level lists, pipe tables, and the
/// inlines bold, italic, code and link. Anything else is paragraph text.</summary>
public static class Markdown
{
    static readonly Regex headingLine = new(@"^ {0,3}(#{1,6})(?:[ \t]+(.*))?$", RegexOptions.CultureInvariant);
    static readonly Regex itemLine = new(@"^( {0,3})([-*]|\d+\.)[ \t]+(.*)$", RegexOptions.CultureInvariant);
    static readonly Regex separatorCell = new(@"^:?-+:?$", RegexOptions.CultureInvariant);

    /// <summary>Never throws: text it cannot make sense of becomes one paragraph.</summary>
    public static IReadOnlyList<Block> Parse(string text)
    {
        try
        {
            return ParseBlocks(text ?? "");
        }
        catch (Exception)
        {
            return [new Paragraph([new TextRun(text ?? "", false, false)])];
        }
    }

    static List<Block> ParseBlocks(string text)
    {
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var blocks = new List<Block>();
        var i = 0;
        while (i < lines.Length)
        {
            var line = lines[i];
            if (line.Trim().Length == 0)
            {
                i++;
            }
            else if (IsFence(line))
            {
                var info = line.Trim()[3..].Trim();
                var body = new List<string>();
                i++;
                while (i < lines.Length && !IsFence(lines[i]))
                    body.Add(lines[i++]);
                i++;    // the closing fence; an unclosed one ran to the end
                blocks.Add(new CodeBlock(info, string.Join("\n", body)));
            }
            else if (headingLine.Match(line) is { Success: true } heading)
            {
                blocks.Add(new Heading(heading.Groups[1].Length, ParseInlines(heading.Groups[2].Value.Trim())));
                i++;
            }
            else if (IsTableStart(lines, i))
            {
                blocks.Add(ParseTable(lines, ref i));
            }
            else if (itemLine.IsMatch(line))
            {
                blocks.Add(ParseList(lines, ref i));
            }
            else
            {
                blocks.Add(ParseParagraph(lines, ref i));
            }
        }
        return blocks;
    }

    static bool IsFence(string line) => line.TrimStart().StartsWith("```", StringComparison.Ordinal);

    static bool StartsBlock(string[] lines, int i)
    {
        var line = lines[i];
        if (IsFence(line) || headingLine.IsMatch(line) || IsTableStart(lines, i))
            return true;
        var item = itemLine.Match(line);
        return item.Success && (item.Groups[2].Value is "-" or "*" or "1.");
    }

    static Paragraph ParseParagraph(string[] lines, ref int i)
    {
        var parts = new List<string> { lines[i].Trim() };
        i++;
        while (i < lines.Length && lines[i].Trim().Length > 0 && !StartsBlock(lines, i))
            parts.Add(lines[i++].Trim());
        return new Paragraph(ParseInlines(string.Join(" ", parts)));
    }

    static ListBlock ParseList(string[] lines, ref int i)
    {
        var ordered = char.IsDigit(itemLine.Match(lines[i]).Groups[2].Value[0]);
        var items = new List<string>();
        while (i < lines.Length)
        {
            var line = lines[i];
            var item = itemLine.Match(line);
            if (line.Trim().Length == 0)
            {
                var next = i + 1;
                while (next < lines.Length && lines[next].Trim().Length == 0)
                    next++;
                if (next < lines.Length && LeadingSpaces(lines[next]) < 2 && itemLine.IsMatch(lines[next]))
                {
                    i = next;
                    continue;
                }
                break;
            }
            if (LeadingSpaces(line) >= 2 && items.Count > 0)
            {
                items[^1] += " " + line.Trim();     // a continuation, or a nested list kept as text
            }
            else if (item.Success)
            {
                items.Add(item.Groups[3].Value.Trim());
            }
            else if (items.Count > 0 && !IsFence(line) && !headingLine.IsMatch(line) && !IsTableStart(lines, i))
            {
                items[^1] += " " + line.Trim();
            }
            else
            {
                break;
            }
            i++;
        }
        return new ListBlock(ordered, items.Select(t => (IReadOnlyList<Block>)[new Paragraph(ParseInlines(t))]).ToList());
    }

    static int LeadingSpaces(string line)
    {
        var n = 0;
        while (n < line.Length && line[n] is ' ' or '\t')
            n++;
        return n;
    }

    static bool IsTableStart(string[] lines, int i)
    {
        if (i + 1 >= lines.Length || !lines[i].Contains('|'))
            return false;
        var separator = SplitRow(lines[i + 1]);
        return separator.Count > 0 && separator.All(c => separatorCell.IsMatch(c)) && separator.Count == SplitRow(lines[i]).Count;
    }

    static Table ParseTable(string[] lines, ref int i)
    {
        var header = SplitRow(lines[i]);
        i += 2;
        var rows = new List<IReadOnlyList<IReadOnlyList<Inline>>>();
        while (i < lines.Length && lines[i].Trim().Length > 0 && lines[i].Contains('|'))
        {
            var cells = SplitRow(lines[i++]);
            rows.Add(Enumerable.Range(0, header.Count).Select(c => ParseInlines(c < cells.Count ? cells[c] : "")).ToList());
        }
        return new Table(header.Select(ParseInlines).ToList(), rows);
    }

    /// <summary>The trimmed cells of a pipe row; <c>\|</c> is a literal pipe.</summary>
    static List<string> SplitRow(string line)
    {
        var text = line.Trim();
        var cells = new List<string>();
        var cell = new StringBuilder();
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\\' && i + 1 < text.Length && text[i + 1] == '|')
            {
                cell.Append('|');
                i++;
            }
            else if (text[i] == '|')
            {
                cells.Add(cell.ToString().Trim());
                cell.Clear();
            }
            else
            {
                cell.Append(text[i]);
            }
        }
        cells.Add(cell.ToString().Trim());
        if (text.StartsWith('|'))
            cells.RemoveAt(0);
        if (text.EndsWith('|') && !text.EndsWith("\\|", StringComparison.Ordinal) && cells.Count > 0)
            cells.RemoveAt(cells.Count - 1);
        return cells;
    }

    static List<Inline> ParseInlines(string text)
    {
        var runs = new List<Inline>();
        Scan(text, false, false, runs, 0);
        return runs;
    }

    static void Scan(string s, bool bold, bool italic, List<Inline> runs, int depth)
    {
        var pending = new StringBuilder();
        void Flush()
        {
            if (pending.Length > 0)
                runs.Add(new TextRun(pending.ToString(), bold, italic));
            pending.Clear();
        }

        var i = 0;
        while (i < s.Length)
        {
            var c = s[i];
            if (c == '`' && s.IndexOf('`', i + 1) is var close && close > i + 1)
            {
                Flush();
                runs.Add(new CodeRun(s[(i + 1)..close]));
                i = close + 1;
            }
            else if (c == '*' && i + 1 < s.Length && s[i + 1] == '*')
            {
                var end = depth < 8 ? FindBoldEnd(s, i + 2) : -1;
                if (end > i + 2)
                {
                    Flush();
                    Scan(s[(i + 2)..end], true, italic, runs, depth + 1);
                    i = end + 2;
                }
                else
                {
                    pending.Append("**");
                    i += 2;
                }
            }
            else if (c == '*' && i + 1 < s.Length && !char.IsWhiteSpace(s[i + 1]) && s[i + 1] != '*'
                     && depth < 8 && FindItalicEnd(s, i + 1) is var stop && stop > i + 1)
            {
                Flush();
                Scan(s[(i + 1)..stop], bold, true, runs, depth + 1);
                i = stop + 1;
            }
            else if (c == '[' && TryLink(s, i, out var label, out var target, out var next))
            {
                Flush();
                runs.Add(new LinkRun(label, target));
                i = next;
            }
            else
            {
                pending.Append(c);
                i++;
            }
        }
        Flush();
    }

    /// <summary>The index of the last star of the first run of two or more stars at or after <paramref name="from"/>.</summary>
    static int FindBoldEnd(string s, int from)
    {
        var j = s.IndexOf("**", from, StringComparison.Ordinal);
        if (j < 0)
            return -1;
        while (j + 2 < s.Length && s[j + 2] == '*')
            j++;
        return j;
    }

    static int FindItalicEnd(string s, int from)
    {
        for (var j = s.IndexOf('*', from); j >= 0; j = s.IndexOf('*', j + 1))
            if (!char.IsWhiteSpace(s[j - 1]))
                return j;
        return -1;
    }

    static bool TryLink(string s, int start, out string label, out string target, out int next)
    {
        label = target = "";
        next = start;
        var close = s.IndexOf(']', start + 1);
        if (close < 0 || close + 1 >= s.Length || s[close + 1] != '(')
            return false;
        var end = s.IndexOf(')', close + 2);
        if (end < 0)
            return false;
        label = s[(start + 1)..close];
        if (label.Length >= 2 && label[0] == '`' && label[^1] == '`')
            label = label[1..^1];
        target = s[(close + 2)..end].Trim();
        next = end + 1;
        return true;
    }
}
