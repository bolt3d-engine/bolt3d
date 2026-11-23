namespace Bolt.Blitz.Tests;

public class DimScannerTests
{
    [Fact] public void Dim_scanner_finds_names_and_ignores_comments_and_strings() =>
        Assert.Equal(new[] { "grid", "map" }, DimScanner.Scan("Dim Map(3,3) : dim grid$(9)\n; Dim fake(1)\nPrint \"Dim alsofake(1)\"").OrderBy(x => x));

    [Fact] public void Several_arrays_in_one_statement_are_all_found() =>
        Assert.Equal(new[] { "a", "b", "c" }, DimScanner.Scan("Dim a(1), b$(f(2),3) , c.Foo(4)").OrderBy(x => x));

    [Fact] public void Words_that_merely_contain_dim_are_not_declarations() =>
        Assert.Empty(DimScanner.Scan("redim x(3)\nundim(4)\ndimension(5)"));

    [Fact] public void A_parenthesis_inside_a_string_does_not_end_the_dimensions() =>
        Assert.Equal(new[] { "a", "b" }, DimScanner.Scan("Dim a(Len(\")\")), b(2)").OrderBy(x => x));

    [Fact] public void Names_are_found_in_any_line_ending_style() =>
        Assert.Equal(new[] { "a", "b" }, DimScanner.Scan("Dim a(1)\rDim b(2)\r\n").OrderBy(x => x));

    [Fact] public void An_unterminated_string_ends_at_the_line_end() =>
        Assert.Equal(new[] { "b" }, DimScanner.Scan("Print \"Dim a(1)\nDim b(2)").OrderBy(x => x));

    [Fact] public void An_empty_source_declares_nothing() => Assert.Empty(DimScanner.Scan(""));
}
