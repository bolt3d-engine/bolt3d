namespace Bolt.Blitz.Tests.Conformance;

/// <summary>How toker.cpp and parser.cpp cut the text into tokens, checked end to end. Every expected value was printed (or
/// every compile error produced) by real Blitz3D 1.98; run with BOLT_ORACLE=1 to check again.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class LexicalConformanceTests
{
    static void Same(string source, string expected) => Assert.Equal(expected, BlitzRun.Output(source));

    static void Fails(string source, string text, int line, int column)
    {
        var e = BlitzRun.CompileError(source);
        Assert.Equal(text, e.Text);
        Assert.Equal(new SourcePosition(BlitzRun.File, line, column), e.Position);
    }

    // ----- unterminated strings: parser.cpp cuts the token with substr(1, size-2) whether or not a quote closes it -----

    [Fact] public void An_unterminated_string_loses_its_last_character() => Same("Print \"abc\nPrint \"next\"", "ab\nnext\n");

    [Fact] public void An_unterminated_string_loses_a_trailing_blank_and_keeps_the_rest() => Same("Print \"abc  \nPrint \"z\"", "abc \nz\n");

    [Fact] public void An_unterminated_one_character_string_is_empty() => Same("a$ = \"x\nPrint a$\nPrint Len(a$)", "\n0\n");

    [Fact] public void An_unterminated_string_before_CRLF_line_ends() => Same("Print \"abc\r\nPrint \"z\"\r\n", "ab\nz\n");

    [Fact] public void An_unterminated_string_ends_a_file_with_no_line_end()
    {
        // The oracle appends its own helper lines, so this one runs on Bolt only; on Blitz3D 1.98 (checked by hand, writing
        // to a file) a last line WriteLine f,"abc at the very end of a file wrote ab.
        var host = new TestHost();
        BlitzRun.Load("Print \"abc", host).Run();
        Assert.Equal("ab\n", host.Output.ToString());
    }

    [Fact] public void The_path_of_an_unterminated_Include_loses_its_last_character()
    {
        // Blitz3D 1.98 reports "Unable to open include file" for Include "nofile.bb with the closing quote and without it
        // alike (at columns 20 and 19); the path it opens is the cut one, here inc.b.
        var asked = new List<string>();
        BlitzProgram.LoadFromText("m.bb", "Include \"inc.bb\nPrint 1", new BlitzRunOptions { Host = new TestHost() },
            path => { asked.Add(path); return ""; });
        Assert.Equal(["inc.b"], asked);
    }

    // ----- two-word keywords join across exactly one space -----

    [Theory]
    [InlineData("If 1 Then\nPrint \"a\"\nEnd  If\nPrint \"done\"", 3, 8)]
    [InlineData("If 1 Then\nPrint \"a\"\nEnd\tIf\nPrint \"done\"", 3, 7)]
    public void End_If_with_two_blanks_or_a_tab_is_not_a_keyword(string source, int line, int column) =>
        Fails(source, "Expecting expression", line, column);

    [Fact] public void End_If_with_one_space_closes_the_If() =>
        Same("If 1 Then\nPrint \"a\"\nEnd If\nPrint \"done\"", "a\ndone\n");

    [Fact] public void Else_If_with_two_blanks_is_an_Else_holding_a_new_If() =>
        // Two EndIfs are needed; as the keywords Else If it would take one.
        Same("If 0 Then\nPrint \"a\"\nElse  If 1 Then\nPrint \"b\"\nEndIf\nEndIf\nPrint \"c\"", "b\nc\n");

    [Fact] public void Else_If_with_two_blanks_does_not_chain_to_the_one_EndIf() =>
        Assert.Throws<BlitzCompileException>(() =>
            BlitzRun.Load("If 0 Then\nPrint \"a\"\nElse  If 1 Then\nPrint \"b\"\nEndIf\nPrint \"c\"", new TestHost()));

    [Theory]
    [InlineData("F()\nFunction F()\nPrint \"f\"\nEnd  Function")]
    [InlineData("F()\nFunction F()\nPrint \"f\"\nEnd\tFunction")]
    [InlineData("Type T\nField a\nEnd  Type\nPrint \"t\"")]
    [InlineData("Type T\nField a\nEnd\tType\nPrint \"t\"")]
    [InlineData("Select 1\nCase 1\nPrint \"s\"\nEnd  Select")]
    [InlineData("Select 1\nCase 1\nPrint \"s\"\nEnd\tSelect")]
    public void Other_closing_keywords_with_two_blanks_or_a_tab_do_not_compile(string source) =>
        Assert.Throws<BlitzCompileException>(() => BlitzRun.Load(source, new TestHost()));

    // ----- a lone CR is a blank, not a line end (getline splits on LF; CRLF becomes LF in the text-mode read) -----

    [Fact] public void Lone_CRs_between_statements_are_blanks() => Same("Print \"x\"\rPrint \"y\"\r", "x\ny\n");

    [Fact] public void A_single_line_If_runs_past_a_lone_CR() =>
        // Print "a" and Print "b" are both the body of the one-line If, which is false.
        Same("If 0 Then Print \"a\"\rPrint \"b\"\r", "");

    [Fact] public void A_true_single_line_If_runs_both_statements() => Same("If 1 Then Print \"a\"\rPrint \"b\"\n", "a\nb\n");

    [Fact] public void A_comment_runs_over_a_lone_CR() => Same("Print \"x\" ; c\rPrint \"y\"\nPrint \"z\"\n", "x\nz\n");

    [Fact] public void CRLF_line_ends_are_line_ends() => Same("Print \"x\" : Print \"y\"\r\nPrint \"z\"\r\n", "x\ny\nz\n");
}
