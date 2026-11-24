using Bolt.Blitz.Tests.Conformance;

namespace Bolt.Blitz.Tests.Final;

/// <summary>Final review P1: a Select over an int with constant case values is one switch. Everything Blitz3D shows must
/// stay as the compare chain gave it; with BOLT_ORACLE=1 each output is compared with real Blitz3D 1.98 (the class name
/// puts these tests in the Conformance filter).</summary>
[Collection(BlitzProgramsCollection.Name)]
public class SelectSwitchConformanceTests
{
    [Fact]
    public void The_first_case_with_a_value_wins_and_Default_takes_the_rest()
    {
        const string source = """
            For i = -2 To 6
             Select i
              Case 1, 3
               Print "a" + i
              Case 3, 4, -2
               Print "b" + i
              Case 2 * 3
               Print "c" + i
              Default
               Print "d" + i
             End Select
            Next
            """;
        Assert.Equal("b-2\nd-1\nd0\na1\nd2\na3\nb4\nd5\nc6\n", BlitzRun.Output(source));
    }

    [Fact]
    public void Sparse_and_extreme_values_and_float_constants_converted_to_int()
    {
        const string source = """
            Data 1000000, -2147483647, 2147483647, 7, 2
            For k = 1 To 5
             Read v
             Select v
              Case 1000000 : Print "million"
              Case -2147483647 : Print "min"
              Case 2147483647 : Print "max"
              Case 2.4 : Print "two"
              Case 6.6 : Print "seven"
             End Select
            Next
            """;
        Assert.Equal("million\nmin\nmax\nseven\ntwo\n", BlitzRun.Output(source));
    }

    [Fact]
    public void The_selector_runs_once_and_Exit_Goto_and_an_empty_Select_still_work()
    {
        const string source = """
            Function Next1()
             n = n + 1
             Print "sel"
             Return 2
            End Function
            Global n
            Select Next1()
             Case 1 : Print "one"
             Case 2 : Print "two"
            End Select
            Select Next1()
            End Select
            While True
             Select 5
              Case 5 : Print "exit" : Exit
             End Select
             Print "not here"
            Wend
            Goto inside
            Select 9
             Case 1
              .inside
              Print "jumped in"
            End Select
            Print "end " + n
            """;
        Assert.Equal("sel\ntwo\nsel\nexit\njumped in\nend 2\n", BlitzRun.Output(source));
    }

    [Fact]
    public void Non_constant_or_non_int_selects_keep_the_compare_chain()
    {
        const string source = """
            a = 2
            Select 2
             Case a : Print "var"
             Case 2 : Print "const"
            End Select
            Select "x"
             Case "y" : Print "y"
             Case "x" : Print "x"
            End Select
            Select 1.5
             Case 1 : Print "one"
             Case 1.5 : Print "one and a half"
            End Select
            """;
        Assert.Equal("var\nx\none and a half\n", BlitzRun.Output(source));
    }
}
