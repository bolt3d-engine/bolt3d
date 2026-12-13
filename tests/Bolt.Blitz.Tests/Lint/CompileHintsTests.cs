namespace Bolt.Blitz.Tests.Lint;

/// <summary>The hints printed after compile errors whose messages do not say what is wrong.</summary>
public class CompileHintsTests
{
    static string? HintFor(string program, params (string Name, string Text)[] others)
    {
        var files = new Dictionary<string, string> { ["p.bb"] = program };
        foreach (var (name, text) in others) files[name] = text;
        var e = Assert.Throws<BlitzCompileException>(() => BlitzProgram.LoadFromText("p.bb", program, readInclude: f => files.GetValueOrDefault(f)));
        return CompileHints.For(e, f => files.GetValueOrDefault(f), files.Keys);
    }

    [Theory]
    [InlineData("a=1\nIf a And Not b Then Print 1", "Not right after And")]
    [InlineData("If a Or Not b Then Print 1", "Not right after Or")]
    [InlineData("last = 3", "'last' is a reserved word")]
    [InlineData("Local first = 3", "'first' is a reserved word")]
    [InlineData("Local x, before", "'before' is a reserved word")]
    [InlineData("x = 1e9", "no exponent notation")]
    [InlineData("Print arr(1)\nDim arr(10)", "'arr' is an array")]
    [InlineData("If c Then F(1,2) Else F(3,4)\nFunction F(a,b)\nEnd Function", "without parentheses: F a, b")]
    public void A_confusing_error_gets_a_hint(string program, string hint) =>
        Assert.Contains(hint, HintFor(program));

    [Fact]
    public void An_array_dimmed_in_a_file_included_later_gets_the_hint()
    {
        Assert.Contains("'grid' is an array", HintFor("Print grid(1)\nInclude \"data.bb\"", ("data.bb", "Dim grid(10)")));
    }

    [Theory]
    [InlineData("Print foo(1)")]
    [InlineData("x = (1 + ")]
    [InlineData("For i = 1 To 3\nPrint i")]
    public void Errors_that_say_what_is_wrong_get_no_hint(string program) => Assert.Null(HintFor(program));
}
