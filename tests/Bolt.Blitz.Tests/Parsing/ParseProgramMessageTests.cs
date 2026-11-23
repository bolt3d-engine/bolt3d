namespace Bolt.Blitz.Tests;

public class ParseProgramMessageTests
{
    static string Error(string src) => Assert.Throws<BlitzCompileException>(() => BlitzGrammar.ParseProgram("m.bb", src)).Message;

    // parser.cpp parsePrimary: exp( "expression" ) where an expression must start; after a binary operator the operand is required.
    [Theory]
    [InlineData("x = )", "m.bb(1,5): Expecting expression")]
    [InlineData("x = 1 +", "m.bb(1,8): Expecting expression")]
    [InlineData("Print (1 + ", "m.bb(1,12): Expecting expression")]
    [InlineData("If Then x=1", "m.bb(1,4): Expecting expression")]
    [InlineData("For i = To 5", "m.bb(1,9): Expecting expression")]
    [InlineData("x = 1 * -", "m.bb(1,10): Expecting expression")]
    [InlineData("x = Not", "m.bb(1,8): Expecting expression")]
    [InlineData("x = f(1,)", "m.bb(1,9): Expecting expression")]
    [InlineData("Print 1,", "m.bb(1,9): Expecting expression")]
    [InlineData("Local a = ", "m.bb(1,11): Expecting expression")]
    [InlineData("While\nWend", "m.bb(1,6): Expecting expression")]
    [InlineData("x = 1 +\ny = 2", "m.bb(1,8): Expecting expression")]
    public void A_missing_expression_is_named_where_it_should_start(string src, string message) =>
        Assert.Equal(message, Error(src));

    // parseArrayDecl reads an optional expression sequence, then requires ')': "Dim a(" is "Expecting ')'" in Blitz3D.
    [Theory]
    [InlineData("Dim a(", "m.bb(1,7): Expecting ')'")]
    [InlineData("Dim a()", "m.bb(1,7): can't have a 0 dimensional array")]
    [InlineData("x = (1", "m.bb(1,7): Expecting ')'")]
    [InlineData("x = f(1 2)", "m.bb(1,9): Expecting ')'")]
    [InlineData("x = New", "m.bb(1,8): Expecting identifier")]
    [InlineData("x = p\\", "m.bb(1,7): Expecting identifier")]
    [InlineData("x = p\\next", "m.bb(1,7): Expecting identifier")]
    [InlineData("x = v[1", "m.bb(1,8): Expecting ']'")]
    [InlineData("Function F(object)\nEnd Function", "m.bb(1,12): Expecting identifier")]
    [InlineData("Function F(a,)\nEnd Function", "m.bb(1,14): Expecting identifier")]
    [InlineData("Goto 5", "m.bb(1,6): Expecting identifier")]
    [InlineData("For i = 1 5\nNext", "m.bb(1,11): Expecting 'To'")]
    [InlineData("x = 1 )", "m.bb(1,7): Expecting end-of-file")]
    [InlineData("x$ = \"a\" + ", "m.bb(1,12): Expecting expression")]
    public void Other_parse_errors_name_what_a_Blitz_programmer_would_write(string src, string message) =>
        Assert.Equal(message, Error(src));

    [Theory]
    [InlineData("x = ")]
    [InlineData("Local 5")]
    [InlineData("Global 5")]
    [InlineData("Const 5 = 1")]
    [InlineData("Dim 5(1)")]
    [InlineData("Type 5\nEnd Type")]
    [InlineData("Type T\n Field 5\nEnd Type")]
    [InlineData("Read 5")]
    [InlineData("For 5 = 1 To 2\nNext")]
    [InlineData("Insert a 5")]
    [InlineData("x = Object.5 h")]
    [InlineData("Delete Each 5")]
    [InlineData(".5")]
    [InlineData("Include 5")]
    [InlineData("x = $")]
    public void Messages_never_name_character_classes(string src)
    {
        var message = Error(src);
        Assert.Contains("Expecting ", message);
        Assert.DoesNotContain("letter", message);
        Assert.DoesNotContain("digit", message);
        Assert.DoesNotContain(" or ", message.Replace("'Before' or 'After'", "").Replace("'Until' or 'Forever'", ""));
    }

    [Fact]
    public void A_stray_block_terminator_is_named_as_in_Blitz3D()
    {
        // parser.cpp: Print takes an optional expression list, so "Next" ends the statement and exp() names the terminator.
        Assert.Equal("m.bb(1,7): 'Next' without 'For'", Error("Print Next"));
    }
}
