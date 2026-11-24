namespace Bolt.Blitz.Tests.Conformance;

/// <summary>Details a port of Blitz programs trips over: statements with no separators, literals, Latin-1 text, names that
/// are both a variable and a function, very long lines and deep nesting. Every expected value was printed by real
/// Blitz3D 1.98 (run with BOLT_ORACLE=1 to check again); compile error texts and positions were confirmed on it.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class PortingTests
{
    static void Same(string source, string expected) => Assert.Equal(expected, BlitzRun.Output(source));

    static void Fails(string source, string text, int line, int column)
    {
        var e = BlitzRun.CompileError(source);
        Assert.Equal(text, e.Text);
        Assert.Equal(new SourcePosition(BlitzRun.File, line, column), e.Position);
    }

    // ----- statements and labels -----

    [Fact] public void Statements_need_no_separators() => Same("a=1 b=2 Print a+b", "3\n");

    [Fact] public void A_statement_may_follow_a_label_on_its_line() =>
        Same("Goto l\nPrint 1\n.l Print 2", "2\n");

    [Fact] public void A_Data_line_may_end_in_a_comment() =>
        Same("Data 1, 2 ; note\nRead a, b : Print a+b", "3\n");

    [Fact] public void A_colon_separates_the_statements_of_a_block_If() =>
        Same("If 1 : Print \"a\" : EndIf", "a\n");

    // ----- names -----

    [Fact] public void A_variable_and_a_function_may_share_a_name() =>
        Same("F = 5 : Print F + F()\nFunction F()\nReturn 1\nEnd Function", "6\n");

    [Fact] public void A_user_function_shadows_a_command() =>
        Same("Print Rnd(5)\nFunction Rnd(x)\nReturn x * 2\nEnd Function", "10\n");

    [Fact] public void A_function_and_a_later_Dim_of_the_same_name_coexist() =>
        Same("Print F()\nDim F(2)\nFunction F()\nReturn 1\nEnd Function", "1\n");

    [Fact(Skip = "Defect (Context.cs line 462): Bolt says \"Duplicate function name\"; Blitz3D 1.98 says \"duplicate identifier\" at the name of the second Function")]
    public void Two_functions_of_one_name_are_a_duplicate_identifier() =>
        // Blitz3D (declnode.cpp) says "duplicate identifier" at the name of the second Function.
        Fails("Function F()\nReturn 1\nEnd Function\nFunction F()\nReturn 2\nEnd Function\nPrint F()", "duplicate identifier", 4, 10);

    // ----- literals -----

    [Fact] public void Integer_literals_wrap_to_32_bits() =>
        Same("Print 2147483648 : Print -2147483648 : Print $FFFFFFFF : Print %11", "-2147483648\n-2147483648\n-1\n3\n");

    [Fact] public void Float_literal_forms() => Same("Print .5\nPrint 1.", "0.5\n1.0\n");

    [Fact] public void An_exponent_is_not_part_of_a_number() =>
        // 1e5 is the number 1 followed by the name e5 (a call, as nothing separates them).
        Fails("a = 1e5", "Function 'e5' not found", 1, 6);

    [Fact] public void A_second_decimal_point_ends_the_number_and_the_statement() =>
        Fails("a = 1.5.2", "Expecting end-of-file", 1, 8);

    [Fact] public void Source_text_is_Latin_1_in_strings_and_comments() =>
        Same("Print \"café©\" : Print Len(\"é\") ; ü", "café©\n1\n");

    // ----- case -----

    [Fact] public void Keywords_in_any_case()
    {
        const string source = """
            PRINT 1
            fOr I = 1 tO 3 sTeP 2 : pRiNt i : nExT
            iF 1 tHeN
            pRiNt "x"
            eNd iF
            fUnCtIoN f()
            rEtUrN 4
            eNd fUnCtIoN
            pRiNt F()
            sElEcT 2
            cAsE 2 : Print "two"
            dEfAuLt : Print "d"
            eNd sElEcT
            tYpE t
            fIeLd v
            eNd tYpE
            x.T = nEw T
            x\V = 3 : Print x\v
            """;
        Same(source, "1\n1\n3\nx\n4\ntwo\n3\n");
    }

    // ----- size -----

    [Fact] public void A_line_of_ten_thousand_characters()
    {
        var line = string.Concat(Enumerable.Repeat("a=a+1:", 1667));
        Same($"a=0\n{line}Print a", "1667\n");
    }

    [Fact] public void An_expression_nested_five_hundred_parentheses_deep() =>
        Same($"a = {new string('(', 500)}1{new string(')', 500)}\nPrint a", "1\n");
}
