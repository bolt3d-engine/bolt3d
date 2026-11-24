namespace Bolt.Blitz.Tests.Conformance;

/// <summary>Data, Read and Restore. Every expected output was printed by real Blitz3D 1.98 (run them with BOLT_ORACLE=1 to
/// check again), and the compile errors were confirmed on it. Reading past the end is Bolt's "Out of data" (basic.cpp
/// _bbReadInt raises it; not probed on Blitz3D).</summary>
[Collection(BlitzProgramsCollection.Name)]
public class DataTests
{
    static void Same(string source, string expected, bool debug = true) => Assert.Equal(expected, BlitzRun.Output(source, debug: debug));

    [Fact]
    public void Read_converts_to_the_type_of_the_variable()
    {
        Same("Read a, b#, c$\nPrint a + \" \" + b + \" \" + c\nData 1, 2, 3", "1 2.0 3\n");
    }

    [Fact]
    public void The_conversion_table_of_Read()
    {
        // basic.cpp _bbReadInt/_bbReadFloat/_bbReadStr: a float read into an int is truncated (C conversion), strings go
        // through atoi and atof.
        const string source = """
            Read a, b#, c$
            Print a + " " + b + " " + c
            Read d, e, f, g
            Print d + " " + e + " " + f + " " + g
            Read h#, i#, j#
            Print h + " " + i + " " + j
            Read k$, l$, m$
            Print k + "|" + l + "|" + m
            Read n, o, p, q
            Print n + " " + o + " " + p + " " + q
            Read r#, s$
            Print r + " " + s
            Data 1, 2, 3
            Data "x", 1.5, 2.5, -2.7
            Data 7, 2.75, "3.5x"
            Data 4, 1.25, "hi"
            Data " 12abc", "-3", 3.5, 2147483647
            Data "", 123456789.0
            """;
        Same(source, "1 2.0 3\n0 1 2 -2\n7.0 2.75 3.5\n4|1.25|hi\n12 -3 3 2147483647\n0.0 1.23457e+008\n");
    }

    [Fact]
    public void Constant_expressions_Restore_and_Restore_label()
    {
        const string source = """
            Const K = 5
            Data K * 2, -3, -1.5, "a" + "b", 7 / 2, 2 ^ 3
            Read a, b, c#, d$, e, f#
            Print a + " " + b + " " + c + " " + d + " " + e + " " + f
            Restore
            Read a
            Print a
            Restore second
            Read a, b
            Print a + " " + b
            Restore lab1
            Read a
            Print a
            .lab1
            Data 100
            .second
            Data 200, 300
            Dim arr(3)
            Restore second
            Read arr(1), arr(2)
            Print arr(1) + arr(2)
            Function F()
             Restore lab1
             Read x
             Return x
            End Function
            Print F()
            Read y
            Print y
            """;
        Same(source, "10 -3 -1.5 ab 3 8.0\n10\n200 300\n100\n500\n100\n200\n");
    }

    [Fact]
    public void A_label_counts_the_values_of_the_Data_lines_above_it()
    {
        const string source = """
            .lab
            Data 1, 2
            .empty
            .lab2
            Data 3
            Restore empty
            Read a
            Print a
            Restore lab2
            Read a
            Print a
            Restore lab
            Read a
            Print a
            """;
        Same(source, "3\n3\n1\n");
        Same("Data 1 : Print 2\n.x : Data 3\nRestore x : Read a : Print a", "2\n3\n");
    }

    [Fact]
    public void True_and_Pi_are_constants()
    {
        Same("Data True, Pi\nRead a, b#\nPrint a + \" \" + b", "1 3.14159\n");
    }

    [Fact]
    public void Reading_into_an_element_reads_the_value_before_or_after_the_subscript_as_Blitz3D_stores()
    {
        // An int store evaluates its value (the read) before an equally complex subscript; a string store the subscript first.
        const string source = """
            Dim a(2)
            Function R()
             Read v
             Print "R" + v
             Return v
            End Function
            Read a(R())
            Print a(1) + " " + a(2)
            Dim s$(2)
            Read s(R())
            Print s(1) + " " + s(2)
            Data 2, 1, 2, 1
            """;
        Same(source, "R1\n2 0\nR2\n 1\n", debug: false);
    }

    [Fact]
    public void Reading_past_the_end_is_Out_of_data_at_the_Read()
    {
        var e = BlitzRun.Fails("Data 1\nRead a\nPrint a\nRead b, c");
        Assert.Equal("m.bb(4): Out of data", e.Message);
        e = BlitzRun.Fails("Print 1\nRead a");
        Assert.Equal("m.bb(2): Out of data", e.Message);
    }

    [Fact]
    public void Every_run_reads_from_the_first_value()
    {
        var host = new TestHost();
        var program = BlitzRun.Load("Read a\nPrint a\nData 4, 5", host);
        program.Run();
        program.Run();
        Assert.Equal("4\n4\n", host.Output.ToString());
    }

    [Theory]
    [InlineData("Function F()\n Data 1\nEnd Function", "'Data' can only appear in main program", 2)]
    [InlineData("If 1 Then\nData 1\nEndIf", "'Data' can only appear in main program", 2)]
    [InlineData("x = 1\nData x", "Data expression must be constant", 2)]
    [InlineData("Data Null", "Data expression must be constant", 1)]
    [InlineData("Restore nowhere", "Undefined label 'nowhere'", 1)]
    [InlineData("Const K = 1\nRead K\nData 1", "Constants can not be modified", 2)]
    public void Data_errors(string source, string text, int line)
    {
        var e = BlitzRun.CompileError(source);
        Assert.Equal((text, line), (e.Text, e.Position.Line));
    }
}
