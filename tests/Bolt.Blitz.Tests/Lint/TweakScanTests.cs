namespace Bolt.Blitz.Tests.Lint;

/// <summary>The tweaks a program declares, found in its source without running it (bolt check --tweaks), and the
/// warnings about them.</summary>
public class TweakScanTests
{
    static IReadOnlyList<TweakSite> Scan(string program) => BlitzLint.TweaksText("p.bb", program);

    static List<string> Codes(string program) => BlitzLint.CheckText("p.bb", program).Select(d => d.Code).ToList();

    [Fact]
    public void Each_call_with_a_literal_name_is_found_with_its_default_range_and_place()
    {
        var sites = Scan("""
            jump# = Tweak("player/jump", 7.5, 2, 15) * 2
            If TweakOn("fx/fog", True) Then grip = TweakInt( "player/grip" , -3, -10, 10)
            """);
        Assert.Equal(3, sites.Count);
        Assert.Equal(new TweakSite("p.bb", 1, 9, "player/jump", TweakKind.Float, "7.5", "2", "15"), sites[0]);
        Assert.Equal(new TweakSite("p.bb", 2, 4, "fx/fog", TweakKind.Switch, "True", null, null), sites[1]);
        Assert.Equal(new TweakSite("p.bb", 2, 40, "player/grip", TweakKind.Int, "-3", "-10", "10"), sites[2]);
    }

    [Fact]
    public void Comments_strings_and_a_program_s_own_Tweak_function_are_not_tweaks()
    {
        Assert.Empty(Scan("; x = Tweak(\"a\", 1, 0, 2)\nPrint \"x = Tweak(1)\""));
        Assert.Empty(Scan("x = Tweak(\"a\", 1, 0, 2)\nFunction Tweak(n$, d#, l#, h#)\nReturn d\nEnd Function"));
    }

    [Fact]
    public void A_name_that_is_not_literal_text_is_found_without_a_name_and_warned_about()
    {
        var site = Assert.Single(Scan("n$ = \"a\" : x = Tweak(n$, 1, 0, 2)"));
        Assert.Null(site.Name);
        Assert.Equal([BlitzLint.TweakNameNotLiteral], Codes("n$ = \"a\" : x = Tweak(n$, 1, 0, 2)"));
        Assert.Empty(Codes("x = Tweak(\"a\", 1, 0, 2)"));
    }

    [Fact]
    public void A_literal_default_outside_its_literal_range_is_warned_about()
    {
        Assert.Equal([BlitzLint.TweakDefaultOutsideRange], Codes("x = Tweak(\"a\", 30, 0, 2)"));
        Assert.Equal([BlitzLint.TweakDefaultOutsideRange], Codes("x = TweakInt(\"a\", -5, 0, 2)"));
        Assert.Empty(Codes("x = Tweak(\"a\", 1.5, 2, 0)"));   // a range the wrong way round is swapped at run time
        Assert.Empty(Codes("x = Tweak(\"a\", d, 0, 2)"));     // not a literal: nothing to compare
    }

    [Fact]
    public void The_same_name_declared_differently_is_warned_about_once()
    {
        const string program = "x = Tweak(\"a\", 1, 0, 2)\ny = Tweak(\"A\", 1, 0, 2)\nz = Tweak(\"a\", 2, 0, 2)\nw = TweakInt(\"a\", 2, 0, 2)";
        var d = BlitzLint.CheckText("p.bb", program).Where(x => x.Code == BlitzLint.TweakDeclaredTwice).ToList();
        var one = Assert.Single(d);
        Assert.Equal(3, one.Line);
    }
}
