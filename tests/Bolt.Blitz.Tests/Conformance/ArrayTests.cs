namespace Bolt.Blitz.Tests.Conformance;

/// <summary>Dim arrays and Blitz arrays. Every expected output was printed by real Blitz3D 1.98 (run them with BOLT_ORACLE=1
/// to check again; the oracle runs Blitz3D's release build, so order probes run Bolt with debug: false), and the compile
/// errors were confirmed on it. Runtime-error lines and texts are Bolt's: Blitz3D's release build checks no bounds, and a
/// negative size crashes it. Expectations marked "debug mode" follow Blitz3D's debug code generation (varnode.cpp: each
/// subscript is checked with a jumpge tile, which needs one more register), which the oracle cannot run.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class ArrayTests
{
    static void Same(string source, string expected, bool debug = true) => Assert.Equal(expected, BlitzRun.Output(source, debug: debug));

    static void Fails(string source, string message, bool debug = true)
    {
        var e = Assert.Throws<BlitzRuntimeException>(() => BlitzRun.Load(source, new TestHost(), debug).Run());
        Assert.Equal(message, e.Message);
    }

    // ----- Dim arrays -----

    [Fact]
    public void Fill_and_sum_one_and_two_dimensions_and_initial_values()
    {
        const string source = """
            Dim a(3)
            For i = 0 To 3 : a(i) = i * 10 : Next
            t = 0 : For i = 0 To 3 : t = t + a(i) : Next
            Print t
            Dim m#(2, 3)
            For i = 0 To 2 : For j = 0 To 3 : m(i, j) = i + j / 10.0 : Next : Next
            Print m(2, 3) + " " + m(1, 2)
            Dim s$(2)
            Print "[" + s(0) + s(2) + "]"
            Dim f#(1)
            Print f(1)
            Print a(3)
            Dim a(5)
            Print a(3) + " " + a(5)
            """;
        Same(source, "60\n2.3 1.2\n[]\n0.0\n30\n0 0\n");
    }

    [Fact]
    public void Index_n_is_legal_and_n_plus_one_fails_at_its_line()
    {
        Same("Dim a(3)\na(3) = 7\nPrint a(3)", "7\n");
        Fails("Dim a(3)\ni = 4\nPrint 1\nPrint a(i)", "m.bb(4): Array index out of bounds");
        Fails("Dim a(3)\ni = -1\na(i) = 1", "m.bb(3): Array index out of bounds");
        Fails("Dim a(3)\ni = 4\nPrint a(i)", "m.bb(3): Array index out of bounds", debug: false);
    }

    [Fact]
    public void Debug_mode_checks_every_dimension()
    {
        Fails("Dim m(3, 3)\nPrint m(0, 5)", "m.bb(2): Array index out of bounds");
        Fails("Dim m(3, 3)\nPrint m(4, 0)", "m.bb(2): Array index out of bounds");
        Fails("Dim m(3, 3)\nm(1, -1) = 2", "m.bb(2): Array index out of bounds");
        Fails("Dim c(2, 2, 2)\nPrint c(0, 0, 3)", "m.bb(2): Array index out of bounds");
    }

    [Fact]
    public void Release_mode_checks_only_the_flattened_index()
    {
        // The first subscript varies fastest: m(i, j) is element i + j * 4 of Dim m(3, 3).
        const string source = """
            Dim m(3, 3)
            For i = 0 To 3 : For j = 0 To 3 : m(i, j) = i * 10 + j : Next : Next
            Print m(4, 0)
            Print m(5, 1)
            Print m(0, 1)
            """;
        Same(source, "1\n12\n1\n", debug: false);
        Fails("Dim m(3, 3)\nPrint m(0, 4)", "m.bb(2): Array index out of bounds", debug: false);
    }

    [Fact]
    public void An_array_used_before_any_Dim_runs_is_out_of_bounds()
    {
        Fails("If 0 Then Dim a(3)\nPrint a(0)", "m.bb(2): Array index out of bounds");
        Fails("If 0 Then Dim a(3)\nPrint a(0)", "m.bb(2): Array index out of bounds", debug: false);
        Fails("If 0 Then Dim m(3, 3)\nPrint m(0, 0)", "m.bb(2): Array index out of bounds");
    }

    [Fact]
    public void Dim_in_a_function_and_in_a_loop_replaces_the_array_with_a_cleared_one()
    {
        const string source = """
            Function F(n)
             Dim a(n)
             a(n) = n
             Return a(n)
            End Function
            Dim a(1)
            Print F(4)
            Print a(4)
            For k = 1 To 3
             Dim b(k)
             b(k) = b(k) + k
             Print b(k)
            Next
            """;
        Same(source, "4\n4\n1\n2\n3\n");
    }

    [Fact]
    public void Arrays_are_program_wide_and_Dim_takes_expressions_and_converts_on_store()
    {
        const string source = """
            Dim a(2), c$(1)
            Function Show()
             Print a(2) + " " + c$(1)
            End Function
            a(2) = 7 : c(1) = "x"
            Show()
            n = 2
            Dim d(n * 2 + 1)
            d(5) = 3
            Print d(5)
            Dim e#(2)
            e(1) = "2.5"
            e(2) = 3
            Print e(1) + e(2)
            Dim g(2)
            g(1) = 2.5 : g(2) = 3.5
            Print g(1) + " " + g(2)
            Dim h$(1)
            h(0) = 2.5 : h(1) = 7
            Print h(0) + h(1)
            """;
        Same(source, "7 x\n3\n5.5\n2 4\n2.57\n");
    }

    [Fact]
    public void A_function_sees_an_array_dimmed_in_the_main_program_even_when_it_runs_before_the_Dim_line()
    {
        const string source = """
            Dim a(2)
            Function Show()
             Print a(2)
            End Function
            Show()
            a(2) = 7
            Show()
            Dim a(2)
            Show()
            """;
        Same(source, "0\n7\n0\n");
    }

    [Fact]
    public void A_name_is_an_array_only_after_its_first_Dim_in_the_source()
    {
        // parser.cpp keeps the Dims parsed so far (arrayDecls): before the Dim, a(2) is a call of the function a.
        const string source = """
            Function a(x)
             Return x * 100
            End Function
            Print a(2)
            Dim a(3)
            a(2) = 5
            Print a(2)
            """;
        Same(source, "200\n5\n");
        var e = BlitzRun.CompileError("Function Show()\n Print a(2)\nEnd Function\nDim a(2)\na(2) = 7\nShow()");
        Assert.Equal(("Function 'a' not found", 2), (e.Text, e.Position.Line));
        e = BlitzRun.CompileError("grid(1) = 5\nDim grid(10)");
        Assert.Equal(("Function 'grid' not found", 1), (e.Text, e.Position.Line));
    }

    [Fact]
    public void A_parameter_or_local_may_hide_an_array_in_a_function()
    {
        Same("Dim a(3)\nFunction F(a)\n Return a\nEnd Function\nPrint F(2)", "2\n");
        Same("Dim a(3)\nFunction F()\n Local a\n a = 5\n Return a\nEnd Function\nPrint F()", "5\n");
    }

    [Fact]
    public void Negative_sizes()
    {
        // Size -1 makes an array of no elements; Blitz3D crashes on a smaller one (its runtime-error dialog), Bolt stops
        // with the text of an access violation.
        Same("n = -1\nDim a(n)\nPrint \"ok\"\nDim b$(-1, 3)\nPrint \"ok2\"", "ok\nok2\n");
        Fails("n = -1\nDim a(n)\nPrint a(0)", "m.bb(3): Array index out of bounds");
        Fails("Print 1\nn = -3\nDim a(n)", "m.bb(3): Memory access violation");
    }

    [Fact]
    public void A_For_counter_may_be_an_array_element_whose_subscripts_run_at_every_use()
    {
        // ForNode::translate loads and stores the counter at each use: the subscript runs once for the first store, once
        // per test, and twice per step.
        const string source = """
            Dim a(5)
            Function F()
             Print "F"
             Return 1
            End Function
            For a(F()) = 1 To 3
             Print "body " + a(1)
            Next
            Print a(1)
            """;
        const string expected = "F\nF\nbody 1\nF\nF\nF\nbody 2\nF\nF\nF\nbody 3\nF\nF\nF\n4\n";
        Same(source, expected, debug: false);
        Same(source, expected);
    }

    [Fact]
    public void A_Read_stores_into_an_array_element()
    {
        Same("Dim arr(3)\nRead arr(1), arr(2)\nPrint arr(1) + arr(2)\nData 200, 300", "500\n");
    }

    // ----- evaluation order (codegen_x86: an element read is mem(add(mem(_a), mul(index, 4))), so it needs what its
    // subscripts need; a second subscript is add(first, mul(subscript, scale)), which folds a variable or constant first
    // subscript; debug mode wraps each step in a jumpge tile that needs one more) -----

    const string OrderFunctions = """
        Global g = 1
        Dim a(5)
        a(1) = 100 : a(2) = 200
        Function F()
         g = g + 10
         Return 1
        End Function
        Function H()
         a(1) = a(1) + 5
         Return 1000
        End Function

        """;

    [Fact]
    public void An_element_read_against_a_call_that_changes_it()
    {
        const string source = OrderFunctions + """
            Print a(F()) + g
            g = 1
            Print g + a(F())
            Print a(1) + H()
            Print H() + a(1)
            Print a(1) - H()
            Print H() - a(1)
            """;
        Same(source, "111\n111\n1100\n1110\n-890\n880\n", debug: false);
        // Debug mode (from the source, not oracle-run): a(1) needs two registers, more than H(), so it is read before H() runs in H() + a(1) and H() - a(1).
        Assert.Equal("111\n111\n1100\n1105\n-890\n885\n", DebugOutput(source));
    }

    /// <summary>What the program prints in debug mode, not compared with the oracle (which runs the release build).</summary>
    static string DebugOutput(string source)
    {
        var host = new TestHost();
        BlitzRun.Load(source, host, debug: true).Run();
        return host.Output.ToString();
    }

    const string Tracers = """
        Function X()
         Print "X"
         Return 1
        End Function
        Function Y()
         Print "Y"
         Return 1
        End Function
        Function Z()
         Print "Z"
         Return 1
        End Function

        """;

    [Fact]
    public void Subscripts_run_in_Blitz3D_order()
    {
        const string source = Tracers + """
            Dim m(5, 5)
            Dim c(3, 3, 3)
            Print m(X(), Y())
            Print c(X(), Y(), Z())
            Print c(1, Y(), Z())
            Print c(X(), 1, Z())
            Print c(X(), Y(), 1)
            """;
        Same(source, "Y\nX\n0\nY\nX\nZ\n0\nY\nZ\n0\nX\nZ\n0\nY\nX\n0\n", debug: false);
        // Debug mode (from the source, not oracle-run): the checked first subscript needs two registers, as much as the second, so it runs first.
        Assert.Equal("X\nY\n0\nX\nY\nZ\n0\nY\nZ\n0\nX\nZ\n0\nX\nY\n0\n", DebugOutput(source));
    }

    [Fact]
    public void A_variable_first_subscript_is_read_after_a_second_one_that_calls()
    {
        const string source = """
            Dim m(5, 5)
            Global i = 1
            Function F()
             i = 2
             Return 2
            End Function
            m(1, 2) = 12 : m(2, 2) = 22
            Print m(i, F())
            i = 1
            Print m(i + 0, F())
            """;
        Same(source, "22\n22\n", debug: false);
        // Debug mode (from the source, not oracle-run): the checked first subscript needs two registers, as many as the call,
        // so m(i, ...) reads i before F() runs.
        Assert.Equal("12\n12\n", DebugOutput(source));
    }

    [Fact]
    public void Calls_with_arguments_in_subscripts_run_left_to_right()
    {
        const string source = """
            Dim m(5, 5)
            Function F(t$, v)
             Print t
             Return v
            End Function
            m(1, 2) = 12
            Print m(F("a", 1), F("b", 2))
            i = 1
            Print m(i, F("c", 2))
            Dim c(3,3,3)
            Print c(F("x", 1), F("y", 1), F("z", 1))
            """;
        Same(source, "a\nb\n12\nc\n12\nx\ny\nz\n0\n", debug: false);
    }

    [Fact]
    public void Stores_evaluate_the_value_or_the_element_first_as_Blitz3D_does()
    {
        // An int or float store is move(value, mem(address)): the value first unless the address needs more; a string
        // store is __bbStrStore(address, value): the address first unless the value needs more.
        const string source = """
            Dim a(5)
            Dim s$(5)
            Dim r#(5)
            Function F(t$, v)
             Print t
             Return v
            End Function
            Function I()
             Print "I"
             Return 1
            End Function
            Function V()
             Print "V"
             Return 7
            End Function
            a(F("i", 1)) = F("v", 7)
            Print a(1)
            s(F("si", 1)) = F("sv", 8)
            Print s(1)
            r(F("fi", 1)) = F("fv", 9)
            Print r(1)
            a(I()) = V()
            s(I()) = V()
            r(I()) = V()
            a(I()) = V() + 1
            s(I()) = V() + 1
            """;
        Same(source, "v\ni\n7\nsi\nsv\n8\nfv\nfi\n9.0\nV\nI\nI\nV\nV\nI\nV\nI\nI\nV\n", debug: false);
        // Debug mode (from the source, not oracle-run): a checked address needs two registers, more than a call without arguments.
        Assert.Equal("v\ni\n7\nsi\nsv\n8\nfv\nfi\n9.0\nI\nV\nI\nV\nI\nV\nI\nV\nI\nV\n", DebugOutput(source));
    }

    // ----- compile errors (Blitz3D 1.98) -----

    [Theory]
    [InlineData("Dim a(3)\nDim a(2, 2)", "Duplicate identifier", 2)]
    [InlineData("Dim a(3)\nDim a#(3)", "Duplicate identifier", 2)]
    [InlineData("Function F()\n Dim z(3)\nEnd Function", "Array not found in main program", 2)]
    [InlineData("Dim a(3)\na = 5", "Identifier 'a' may not be used like this", 2)]
    [InlineData("Dim a(3)\nFunction F()\n a = 5\nEnd Function", "Identifier 'a' may not be used like this", 3)]
    [InlineData("x = 1\nDim x(3)", "Duplicate identifier", 2)]
    [InlineData("Global a\nDim a(3)", "Duplicate identifier", 2)]
    [InlineData("Dim a(3)\nPrint a(1, 2)", "incorrect number of dimensions", 2)]
    [InlineData("Dim a(3)\nPrint a#(1)", "array type mismtach", 2)]
    [InlineData("Dim a(3)\nLocal a", "Duplicate variable name", 2)]
    [InlineData("Dim a(3)\nGlobal a", "Duplicate variable name", 2)]
    [InlineData("Dim a(3)\nFunction F(a)\n Return a(1)\nEnd Function", "Array not found", 3)]
    [InlineData("Const K = 1\nK = 2", "Constants can not be assigned to", 2)]
    public void Dim_errors(string source, string text, int line)
    {
        var e = BlitzRun.CompileError(source);
        Assert.Equal((text, line), (e.Text, e.Position.Line));
    }

    [Fact]
    public void Arrays_of_objects_start_null()
    {
        Assert.Equal("1 1\n", BlitzRun.Output("Dim a.T(3)\nPrint (a(0) = Null) + \" \" + (a(3) = Null)\nType T\nField x\nEnd Type"));
    }

    // ----- Blitz arrays -----

    [Fact]
    public void Blitz_arrays_initial_values_bounds_globals_and_parameters_by_reference()
    {
        const string source = """
            Local a[3]
            Local f#[2]
            Local s$[1]
            Print a[0] + " " + a[3] + " " + f[2] + " [" + s[0] + s[1] + "]"
            For i = 0 To 3 : a[i] = i * i : Next
            Print a[0] + a[1] + a[2] + a[3]
            Global v#[3]
            v[3] = 2.5
            Print v[3]
            Function Fill(p[3])
             p[2] = 42
             Return p[1]
            End Function
            a[1] = 9
            Print Fill(a)
            Print a[2]
            Function G()
             v[1] = 1.5
            End Function
            G()
            Print v[1]
            Const N = 4
            Local c[N]
            c[N] = 8
            Print c[4]
            f[1] = "3.25"
            Print f[1]
            """;
        Same(source, "0 0 0.0 []\n14\n2.5\n9\n42\n1.5\n8\n3.25\n");
    }

    [Fact]
    public void A_local_Blitz_array_is_made_when_its_function_starts()
    {
        const string source = """
            Function F()
             Local a[2]
             a[1] = a[1] + 1
             Return a[1]
            End Function
            Print F() + F()
            For i = 1 To 3
             Local b[2]
             b[1] = b[1] + 1
             Print b[1]
            Next
            Local z[0]
            z[0] = 4
            Print z[0]
            Global g$[1]
            Print "[" + g[1] + "]"
            """;
        Same(source, "2\n1\n2\n3\n4\n[]\n");
    }

    [Fact]
    public void Blitz_array_sizes_may_use_a_later_constant_and_elements_take_Read_and_For()
    {
        // prognode.cpp: constants are declared before anything else, so a size may name one declared further down.
        const string source = """
            Global v[N]
            Function Total(p[N])
             t = 0
             For i = 0 To N : t = t + p[i] : Next
             Return t
            End Function
            Const N = 2
            Read v[0], v[1], v[N]
            Print Total(v)
            Local w$[1]
            Read w[1]
            Print "[" + w[0] + "|" + w[1] + "]"
            For v[1] = 1 To 3 : Print v[1] : Next
            Data 4, 5, 6.5, 7
            """;
        Same(source, "15\n[|7]\n1\n2\n3\n");
    }

    [Fact]
    public void A_Blitz_array_subscript_out_of_range_fails()
    {
        Fails("Local a[3]\ni = 4\nPrint a[i]", "m.bb(3): Blitz array index out of bounds");
        Fails("Local a[3]\ni = -1\na[i] = 1", "m.bb(3): Blitz array index out of bounds");
        Fails("Local a[3]\ni = 4\nPrint a[i]", "m.bb(3): Array index out of bounds", debug: false);
    }

    [Theory]
    [InlineData("Local a[3], b[3]\nb = a", "Blitz arrays can not be assigned to", 2)]
    [InlineData("n = 3\nLocal a[n]", "Blitz array sizes must be constant", 2)]
    [InlineData("Local a[3]\nPrint a[4]", "Blitz array subscript out of range", 2)]
    [InlineData("Function F(p[2])\nEnd Function\nLocal a[3]\nF(a)", "Illegal type conversion", 4)]
    [InlineData("Local a[3]\nPrint a", "Illegal type conversion", 2)]
    [InlineData("Local a[-1]", "Blitz array sizes must not be negative", 1)]
    [InlineData("Local a[3]\na[1] = 5\nPrint a[1, 2]", "Expecting ']'", 3)]
    [InlineData("Local a[3]\nPrint a(1)", "Function 'a' not found", 2)]
    [InlineData("x = 1\nPrint x[1]", "Variable must be a Blitz array", 2)]
    public void Blitz_array_errors(string source, string text, int line)
    {
        var e = BlitzRun.CompileError(source);
        Assert.Equal((text, line), (e.Text, e.Position.Line));
    }

    [Fact]
    public void Reading_data_into_a_whole_Blitz_array_is_refused()
    {
        // Blitz3D 1.98 compiles it and stores a string pointer over the array; Bolt refuses it as an assignment.
        var e = BlitzRun.CompileError("Local a[3]\nRead a\nData 1");
        Assert.Equal(("Blitz arrays can not be assigned to", 2), (e.Text, e.Position.Line));
    }

    // ----- from the A7 review -----

    [Fact]
    public void Storage_names_never_clash_whatever_the_blitz_names()
    {
        // The scale field of b and the elements of b_0 once had the same emitted name.
        const string source = """
            Type g
            Field v
            End Type
            Global g.g = New g
            g\v = 5
            Function g(x)
            Return x * 2
            End Function
            Print g(3) + g\v
            Type a
            Field w
            End Type
            Dim a.a(2)
            a(1) = New a : a(1)\w = 7
            Print a(1)\w
            Dim b(2,2) : Dim b_0(5)
            b(1,1) = 3 : b_0(5) = 4 : b(2,2) = 1
            Print b(1,1) + b_0(5) + b(2,2)
            """;
        Same(source, "11\n7\n8\n");
    }

    [Fact]
    public void Dim_arrays_and_global_blitz_arrays_are_fresh_on_a_second_run()
    {
        var host = new TestHost();
        var program = BlitzRun.Load("Global v[2]\nDim a(2)\nPrint a(1) + \" \" + v[1]\na(1) = 5 : v[1] = 6", host);
        program.Run();
        program.Run();
        Assert.Equal("0 0\n0 0\n", host.Output.ToString());
    }

    [Fact]
    public void A_recursive_function_keeps_each_calls_local_blitz_array()
    {
        const string source = """
            Function R(n)
            Local v[2]
            v[0] = n
            If n > 0 Then R(n - 1)
            Return v[0]
            End Function
            Function S(n)
            Local v[2]
            v[0] = n
            If n > 0 Then S(n - 1)
            Write v[0]
            End Function
            S(3) : Print ""
            Print R(4)
            """;
        Same(source, "0123\n4\n");
    }

    [Fact]
    public void A_store_whose_value_re_dims_the_array_writes_the_new_array()
    {
        // Release: an int store evaluates the value first, so the element's address is taken from the new array.
        const string source = """
            Dim a(3)
            Function F()
            Dim a(5)
            a(1) = 9
            Return 7
            End Function
            a(1) = F()
            Print a(1) + " " + a(5)
            Dim c(2) : c(0) = 1
            Function G()
            Dim c(1)
            Return 5
            End Function
            c(G() - 4) = G()
            Print c(1)
            """;
        Same(source, "7 0\n5\n", debug: false);
        // Debug mode (from the source, not oracle-run): the subscript's bound check makes the address need 2, so the
        // address is taken first, from the old array.
        var host = new TestHost();
        BlitzRun.Load(source, host).Run();
        Assert.Equal("9 0\n0\n", host.Output.ToString());
    }
}
