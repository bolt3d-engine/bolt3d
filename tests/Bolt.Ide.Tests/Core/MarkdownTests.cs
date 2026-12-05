using System.Text;
using Bolt.Ide.Core;

namespace Bolt.Ide.Tests.Core;

public class MarkdownTests
{
    internal static string Dump(IEnumerable<Inline> inlines) => string.Concat(inlines.Select(i => i switch
    {
        TextRun t => (t.Bold ? "<b>" : "") + (t.Italic ? "<i>" : "") + t.Text + (t.Italic ? "</i>" : "") + (t.Bold ? "</b>" : ""),
        CodeRun c => "`" + c.Text + "`",
        LinkRun l => "[" + l.Text + "](" + l.Target + ")",
        _ => "?",
    }));

    internal static string Dump(IEnumerable<Block> blocks) => string.Join("\n", blocks.Select(b => b switch
    {
        Heading h => $"H{h.Level} {Dump(h.Inlines)}",
        Paragraph p => "P " + Dump(p.Inlines),
        CodeBlock c => $"CODE({c.Info}) {c.Text}",
        ListBlock l => (l.Ordered ? "OL " : "UL ") + string.Join(" | ", l.Items.Select(Dump)),
        Table t => "TABLE " + string.Join(",", t.Header.Select(Dump)) + " // "
                   + string.Join(" / ", t.Rows.Select(r => string.Join(",", r.Select(Dump)))),
        _ => "?",
    }));

    static string Parse(string text) => Dump(Markdown.Parse(text));

    [Fact]
    public void Headings() =>
        Assert.Equal("H1 Title\nH3 Third **x**".Replace("**x**", "<b>x</b>"), Parse("# Title\n\n### Third **x**"));

    [Fact]
    public void Paragraph_JoinsLinesUntilBlank() =>
        Assert.Equal("P one two\nP three", Parse("one\ntwo\n\nthree"));

    [Fact]
    public void Paragraph_IsInterruptedByHeading() =>
        Assert.Equal("P text\nH2 Next", Parse("text\n## Next"));

    [Fact]
    public void Inlines_BoldItalicCodeLink() =>
        Assert.Equal("P a <b>bold</b> b <i>it</i> c `x*y` d [txt](command:Cls) e",
            Parse("a **bold** b *it* c `x*y` d [txt](command:Cls) e"));

    [Fact]
    public void Inlines_BoldContainingItalic() =>
        Assert.Equal("P <b>a </b><b><i>b</i></b>", Parse("**a *b***"));

    [Fact]
    public void Inlines_UnmatchedMarkersStayText() =>
        Assert.Equal("P a * b ` c [d] **e", Parse("a * b ` c [d] **e"));

    [Fact]
    public void CodeBlock_WithInfo() =>
        Assert.Equal("CODE(bb run) Print 1\nPrint 2\nP after", Parse("```bb run\nPrint 1\nPrint 2\n```\nafter"));

    [Fact]
    public void CodeBlock_KeepsMarkdownLiteral() =>
        Assert.Equal("CODE() # not a heading\n- not a list", Parse("```\n# not a heading\n- not a list\n```"));

    [Fact]
    public void UnclosedFence_RunsToEnd() =>
        Assert.Equal("CODE(bb) a\n\nb", Parse("```bb\na\n\nb"));

    [Fact]
    public void BulletList() =>
        Assert.Equal("UL P one | P two <b>b</b>", Parse("- one\n* two **b**"));

    [Fact]
    public void OrderedList() =>
        Assert.Equal("OL P one | P two", Parse("1. one\n2. two"));

    [Fact]
    public void List_ContinuationLineJoinsItem() =>
        Assert.Equal("UL P one more | P two", Parse("- one\n  more\n- two"));

    [Fact]
    public void List_NestedListIsTextOfItem() =>
        Assert.Equal("UL P one - inner | P two", Parse("- one\n  - inner\n- two"));

    [Fact]
    public void List_ThenParagraph() =>
        Assert.Equal("UL P a | P b\nP after", Parse("- a\n- b\n\nafter"));

    [Fact]
    public void Table() =>
        Assert.Equal("TABLE A,B // 1,`two` / 3,[l](x.md)",
            Parse("| A | B |\n|---|:-:|\n| 1 | `two` |\n| 3 | [l](x.md) |"));

    [Fact]
    public void Table_WithoutOuterPipes() =>
        Assert.Equal("TABLE A,B // 1,2", Parse("A | B\n--- | ---\n1 | 2"));

    [Fact]
    public void PipeLineWithoutSeparator_IsParagraph() =>
        Assert.Equal("P a | b", Parse("a | b"));

    [Fact]
    public void Empty_GivesNoBlocks() => Assert.Empty(Markdown.Parse(""));

    [Fact]
    public void CrLf_IsAccepted() => Assert.Equal("H1 A\nP b", Parse("# A\r\n\r\nb\r\n"));

    [Fact]
    public void NeverThrows()
    {
        var random = new Random(12345);
        const string alphabet = "ab *`[]()|#-1.:\n\n  _\\>";
        for (var i = 0; i < 3000; i++)
        {
            var text = new StringBuilder();
            var length = random.Next(0, 120);
            for (var j = 0; j < length; j++)
                text.Append(alphabet[random.Next(alphabet.Length)]);
            var blocks = Markdown.Parse(text.ToString());
            Assert.NotNull(blocks);
        }
    }
}
