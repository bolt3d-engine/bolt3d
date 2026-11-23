namespace Bolt.Blitz.Tests;

public class ParseProgramMessageTests
{
    [Theory]
    [InlineData("x = )")]
    [InlineData("x = 1 +")]
    public void Parse_failures_read_as_Expecting(string src)
    {
        var ex = Assert.Throws<BlitzCompileException>(() => BlitzGrammar.ParseProgram("m.bb", src));
        Assert.Contains("): Expecting", ex.Message);
    }

    [Fact]
    public void A_stray_block_terminator_is_named_as_in_Blitz3D()
    {
        // parser.cpp: Print takes an optional expression list, so "Next" ends the statement and exp() names the terminator.
        var ex = Assert.Throws<BlitzCompileException>(() => BlitzGrammar.ParseProgram("m.bb", "Print Next"));
        Assert.Contains("): 'Next' without 'For'", ex.Message);
    }
}
