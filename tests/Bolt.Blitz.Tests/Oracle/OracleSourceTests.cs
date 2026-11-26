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

    /// <summary>Blitz3D's toker joins End and If/Function/Type/Select only across exactly one space, so "End  If" is a plain End.</summary>
    [Fact]
    public void PictureModeRenamesOnlyPlainEnds() =>
        Assert.Equal("o_r4c1e_end : If x Then o_r4c1e_end\nEnd If\nend function : o_r4c1e_end  If : EndIf\nEnd Select\nEnd Type\n" +
            "o_r4c1e_end Iffy\n\"End\" ; End",
            OracleSource.Rename("End : If x Then End\nEnd If\nend function : End  If : EndIf\nEnd Select\nEnd Type\n" +
                "End Iffy\n\"End\" ; End", renameEnd: true));

    [Fact]
    public void EndsAreKeptOutsidePictureMode() => Assert.Equal("End", OracleSource.Rename("End"));

    [Fact]
    public void PictureModeSavesTheBackBufferAtTheEndOfTheMainProgram()
    {
        var text = OracleSource.Rewrite("Cls\nEnd", picturePath: @"C:\t\p.bmp");
        Assert.StartsWith("Cls\no_r4c1e_end\no_r4c1e_end\n", text);
        Assert.Contains("Function o_r4c1e_end()\n\tSaveBuffer BackBuffer(), \"C:\\t\\p.bmp\"\n\tEnd\nEnd Function", text.Replace("\r\n", "\n"));
        Assert.DoesNotContain("o_r4c1e_end", OracleSource.Rewrite("Cls\nEnd"));
    }

    /// <summary>The public form of the picture rewrite, so that another runner (Bolt, for the side-by-side page) takes its
    /// picture at the same moment real Blitz3D does.</summary>
    [Fact]
    public void ThePictureProgramIsThePictureModeRewrite() =>
        Assert.Equal(OracleSource.Rewrite("Print 1\nEnd", picturePath: @"C:\t\p.bmp"),
            Blitz3DOracle.PictureProgram("Print 1\nEnd", @"C:\t\p.bmp"));
}
