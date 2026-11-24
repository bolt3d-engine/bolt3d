using Bolt.Blitz.Oracle;

namespace Bolt.Blitz.Tests.Oracle;

/// <summary>The pure source rewriter; needs no Blitz3D.</summary>
public class OracleSourceTests
{
    const string P = OracleSource.Prefix;

    [Theory]
    [InlineData("PrintScore", "PrintScore")]
    [InlineData("WriteLine f,x", "WriteLine f,x")]
    [InlineData("WriteFile(\"a\")", "WriteFile(\"a\")")]
    [InlineData("WriteString f,x", "WriteString f,x")]
    [InlineData("InputBox", "InputBox")]
    [InlineData("Print_x = 1", "Print_x = 1")]
    [InlineData("Data \"Print\"", "Data \"Print\"")]
    [InlineData("x = 1 ; Print x", "x = 1 ; Print x")]
    [InlineData("Print \"abc", "o_r4c1e_print \"abc")]
    [InlineData("Print \"abc\nPrint 2", "o_r4c1e_print \"abc\no_r4c1e_print 2")]
    [InlineData("a$ = Input$(\"?\")", "a$ = o_r4c1e_input$(\"?\")")]
    [InlineData("pRiNt 1 : wRITE 2", "o_r4c1e_print 1 : o_r4c1e_write 2")]
    [InlineData("x=1:Print x", "x=1:o_r4c1e_print x")]
    [InlineData("If a Then Print 1 Else Print 2", "If a Then o_r4c1e_print 1 Else o_r4c1e_print 2")]
    public void Rename(string source, string expected) => Assert.Equal(expected, OracleSource.Rename(source));

    [Fact]
    public void PrefixIsTheOneUsedInTheTable() => Assert.Equal("o_r4c1e_", P);

    [Fact]
    public void RewriteAppendsDefinitionsAndKeepsLines()
    {
        var text = OracleSource.Rewrite("Print 1");
        Assert.StartsWith("o_r4c1e_print 1\n", text);
        Assert.Contains("Function o_r4c1e_print(", text);
    }

    [Fact]
    public void DrawingTextAlsoCallsTheRealPrintAndWrite()
    {
        var text = OracleSource.Rewrite("Print 1", drawText: true);
        Assert.StartsWith("o_r4c1e_print 1\n", text);
        Assert.Contains("o_r4c1e_emit o_r4c1e_s$ + Chr$(10) : Print o_r4c1e_s$", text);
        Assert.Contains("o_r4c1e_emit o_r4c1e_s$ : Write o_r4c1e_s$", text);
        Assert.Contains(": Print o_r4c1e_prompt$ + o_r4c1e_line$", text);
        Assert.DoesNotContain(": Print", OracleSource.Rewrite("Print 1"));
    }
}
