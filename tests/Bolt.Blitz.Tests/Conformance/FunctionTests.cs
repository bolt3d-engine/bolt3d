namespace Bolt.Blitz.Tests.Conformance;

/// <summary>User functions, Global variables and constants. Every expected output was printed by real Blitz3D 1.98 (run
/// them with BOLT_ORACLE=1 to check again), and the compile errors were confirmed on it. Runtime error lines are Bolt's
/// (Blitz3D's release build reports none); unbounded recursion crashes Blitz3D (access violation), so Bolt's
/// "Stack overflow!" is its own.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class FunctionTests
{
    static void Same(string source, string expected, string input = "") => Assert.Equal(expected, BlitzRun.Output(source, input));

    // ----- functions -----

    [Fact]
    public void Recursion()
    {
        const string source = """
            Function Fact(n)
             If n <= 1 Then Return 1
             Return n * Fact(n - 1)
            End Function
            Print Fact(10)
            """;
        Same(source, "3628800\n");
    }

    [Fact]
    public void Mutual_recursion_declared_in_reverse_order_and_a_call_before_the_definition()
    {
        const string source = """
            Print A(5)
            Function B(n)
             If n > 0 Then Return A(n - 1) * 2
             Return 0
            End Function
            Function A(n)
             If n > 0 Then Return B(n - 1) + 1
             Return 0
            End Function
            """;
        Same(source, "7\n");
    }

    [Fact]
    public void Defaults_are_filled_at_the_call_and_the_result_is_converted_to_the_function_type()
    {
        // An int function returning 8.5 / 5.5 rounds to even, as the FPU does.
        const string source = """
            Const K = 5
            Function Dfl(a, b = K, c$ = "x", d# = 1.5)
             Return a + b + Len(c) + d
            End Function
            Print Dfl(1) + " " + Dfl(1, 2) + " " + Dfl(1, 2, "abc", 2.6)
            """;
        Same(source, "8 6 9\n");
    }

    [Fact]
    public void String_and_float_parameters_and_returns()
    {
        const string source = """
            Function R#(a$)
             Return a
            End Function
            Function Q(a#)
             Return a
            End Function
            Function Fl#(x#)
             Return x / 3
            End Function
            Function Ret$(a)
             Return a
            End Function
            Print R("2.75")
            Print Q(2.5) + " " + Q(3.5) + " " + Q(-2.5)
            Print Fl(1)
            Print 1 + Fl(2) + 1
            Print Ret(5) + Ret(7)
            """;
        Same(source, "2.75\n2 4 -2\n0.333333\n2.66667\n57\n");
    }

    [Fact]
    public void Return_without_a_value_or_falling_off_the_end_gives_the_type_default()
    {
        const string source = """
            Function Z#()
            End Function
            Function S$()
            End Function
            Function I()
             If 1 Then Return
            End Function
            Print Z() + "|" + S() + "|" + I()
            """;
        Same(source, "0.0||0\n");
    }

    [Fact]
    public void Locals_are_zeroed_on_every_call()
    {
        const string source = """
            Function Count()
             n = n + 1
             Local s$
             s = s + "a"
             Return n + Len(s)
            End Function
            Print Count() + " " + Count()
            """;
        Same(source, "2 2\n");
    }

    [Fact]
    public void Parameters_are_passed_by_value()
    {
        const string source = """
            Function Bump(a)
             a = a + 1
             Return a
            End Function
            x = 1
            Print Bump(x) + " " + x
            """;
        Same(source, "2 1\n");
    }

    [Fact]
    public void A_call_as_a_statement_discards_its_result()
    {
        const string source = """
            Global g
            Function F(a)
             g = g + a
             Return 99
            End Function
            F 2
            F(3)
            Print g
            """;
        Same(source, "5\n");
    }

    [Fact]
    public void Labels_and_Goto_inside_a_function()
    {
        const string source = """
            Function Loop(n)
             .again
             t = t + n
             n = n - 1
             If n > 0 Then Goto again
             Return t
            End Function
            Print Loop(4)
            """;
        Same(source, "10\n");
    }

    // ----- scoping -----

    [Fact]
    public void Function_variables_are_separate_from_main_locals()
    {
        const string source = """
            Local m = 4
            Function M()
             m = m + 1
             Return m
            End Function
            Print M() + " " + m
            """;
        Same(source, "1 4\n");
    }

    [Fact]
    public void Parameters_and_locals_named_like_a_global_hide_it()
    {
        const string source = """
            Global g = 7
            Function F(g)
             Return g * 2
            End Function
            Function L()
             Local g = 3
             g = g + 1
             Return g
            End Function
            Print F(1) + " " + L() + " " + g
            """;
        Same(source, "2 4 7\n");
    }

    [Fact]
    public void A_global_changed_in_a_function_is_read_in_main()
    {
        const string source = """
            Global g = 3
            Function Change()
             g = g * 10
            End Function
            Change()
            Print g
            """;
        Same(source, "30\n");
    }

    [Fact]
    public void A_function_sees_a_global_declared_after_it_and_its_current_value()
    {
        const string source = """
            Function F()
             Return g
            End Function
            Function Set()
             g = 3
             Return g
            End Function
            Print F()
            Global g = 5
            Print F()
            Print Set() + " " + g
            """;
        Same(source, "0\n5\n3 3\n");
    }

    [Fact]
    public void String_and_float_globals_start_empty_and_zero()
    {
        const string source = """
            Global s$, f#
            Function Add$(t$)
             s = s + t
             Return s
            End Function
            Print "[" + s + "] " + f
            s = "x"
            Print Add("y") + Add("z") + s
            Print s + Add("w")
            """;
        Same(source, "[] 0.0\nxyxyzxyz\nxyzxyzw\n");
    }

    [Fact]
    public void A_global_is_a_For_counter()
    {
        Same("Global i\nFor i = 1 To 3 : Print i : Next", "1\n2\n3\n");
    }

    [Fact]
    public void Constants_fold_in_functions()
    {
        const string source = """
            Const N = 3, NAME$ = "k"
            Function F$()
             Return NAME + (N * 2)
            End Function
            Print F()
            """;
        Same(source, "k6\n");
    }

    // ----- evaluation order with calls that change a global (Blitz3D 1.98) -----

    [Fact]
    public void Calls_that_change_a_global_run_in_Blitz3D_order()
    {
        const string source = """
            Global g = 1
            Function F()
             g = g + 10
             Return 100
            End Function
            Function H()
             g = g * 2
             Return 1000
            End Function
            Function Two(a, b)
             Return a * 10000 + b
            End Function
            Print F() + g
            g = 1
            Print g + F()
            g = 1
            Print g - F()
            g = 1
            Print Two(g, H())
            g = 1
            Print Two(H(), g)
            g = 1
            Print Two(F(), H())
            g = 1
            Print Two(Two(1, F()), g)
            g = 1
            x = 5
            Print x * F() + g
            g = 1
            Print Two(g, Two(H(), g))
            g = 1
            Print Two(Two(g, 1), H())
            g = 1
            y# = 2
            Print y * F() + g
            g = 1
            Print Str(g) + F()
            g = 1
            Print F() - g
            g = 1
            Print g * F()
            g = 1
            Print (g + 0) + F()
            """;
        Same(source, "111\n111\n-99\n11000\n10000002\n1001000\n101000011\n511\n10020002\n100011000\n211.0\n1100\n89\n1100\n101\n");
    }

    // ----- runs -----

    [Fact]
    public void A_second_run_starts_with_fresh_globals()
    {
        var host = new TestHost();
        var program = BlitzRun.Load("Global g\nFunction F()\n g = g + 1\n Return g\nEnd Function\nPrint F()", host);
        program.Run();
        program.Run();
        Assert.Equal("1\n1\n", host.Output.ToString());
    }

    [Fact]
    public void Deep_recursion_works()
    {
        const string source = """
            Function D(n)
             If n = 0 Then Return 0
             Return D(n - 1) + 1
            End Function
            Print D(5000)
            """;
        Same(source, "5000\n");
    }

    // ----- runtime errors -----

    [Fact]
    public void An_error_two_calls_deep_reports_the_innermost_line_and_stops()
    {
        const string source = """
            Function Inner(z)
             Return 10 / z
            End Function
            Function Outer(z)
             v = Inner(z)
             Print "after inner"
             Return v
            End Function
            Print "start"
            Print Outer(0)
            Print "after"
            """;
        var host = new TestHost();
        var e = Assert.Throws<BlitzRuntimeException>(() => BlitzRun.Load(source, host).Run());
        Assert.Equal("m.bb(2): Integer divide by zero", e.Message);
        Assert.Equal("start\n", host.Output.ToString());
    }

    [Fact]
    public void An_error_after_a_call_returns_reports_the_callers_line()
    {
        const string source = """
            Function F()
             x = 1
             Return 0
            End Function
            Print 10 / F()
            """;
        Assert.Equal("m.bb(5): Integer divide by zero", BlitzRun.Fails(source).Message);
    }

    [Fact]
    public void Unbounded_recursion_is_a_stack_overflow_at_a_Blitz_line()
    {
        const string source = """
            Function F()
             F()
            End Function
            Print "a"
            F()
            Print "b"
            """;
        var host = new TestHost();
        var e = Assert.Throws<BlitzRuntimeException>(() => BlitzRun.Load(source, host).Run());
        Assert.Equal("m.bb(2): Stack overflow!", e.Message);
        Assert.Equal("a\n", host.Output.ToString());
    }

    [Fact]
    public void Unbounded_recursion_with_parameters_and_locals_is_a_stack_overflow()
    {
        const string source = """
            Function G#(a, b#, c$)
             Local d = a + 1, e$ = c + "x"
             Return G(d, b * 2, Left(e, 3)) + 1
            End Function
            Print G(1, 1, "")
            """;
        Assert.Equal("m.bb(3): Stack overflow!", BlitzRun.Fails(source).Message);
    }

    [Fact]
    public void Unbounded_recursion_of_a_function_with_a_large_frame_is_a_stack_overflow()
    {
        // 300 float locals, each read once before it is written (the first reads the last).
        var locals = string.Concat(Enumerable.Range(0, 300).Select(k => $" v{k}# = n * {k} + v{(k + 299) % 300}#\n"));
        const string sum = "v0 + v150 + v299";
        var source = $"Function Big#(n)\n{locals} Return Big(n + 1) + {sum}\nEnd Function\nPrint Big(0)";
        Assert.Equal("m.bb(302): Stack overflow!", BlitzRun.Fails(source).Message);
    }

    // ----- compile errors (Blitz3D 1.98) -----

    [Theory]
    [InlineData("g = 5\nGlobal g\nPrint g", "Duplicate variable name", 2)]
    [InlineData("Global g = g + 1\nPrint g", "Duplicate variable name", 1)]
    [InlineData("Global g\nGlobal g", "Duplicate variable name", 2)]
    [InlineData("Local g = 1\nGlobal g = 2", "Duplicate variable name", 2)]
    [InlineData("Global g = 1\nLocal g = 2", "Duplicate variable name", 2)]
    [InlineData("Function F#()\n Return 1.5\nEnd Function\nPrint F%()", "incorrect function return type", 4)]
    [InlineData("Global g = 1\nPrint g#", "Variable type mismatch", 2)]
    [InlineData("Function F(a)\n Return a\nEnd Function\nPrint F(1, 2)", "Too many parameters", 4)]
    [InlineData("Function F(a, b)\n Return a\nEnd Function\nPrint F()", "Not enough parameters", 4)]
    [InlineData("Function F(a, a)\nEnd Function", "Duplicate variable name", 1)]
    [InlineData("Function F()\n Global q\nEnd Function", "'Global' can only appear in main program", 2)]
    public void Global_and_call_errors(string source, string text, int line)
    {
        var e = BlitzRun.CompileError(source);
        Assert.Equal(text, e.Text);
        Assert.Equal(line, e.Position.Line);
    }

    [Fact]
    public void Gosub_inside_a_function_stays_an_error()
    {
        var e = BlitzRun.CompileError("Function F()\n .a\n Gosub a\nEnd Function");
        Assert.Equal("'Gosub' may not be used inside a function", e.Text);
    }

    // More parameters than Func<> takes (16): the field's delegate type is made for the function. With a Type among them it
    // must live in the program's own collectible assembly (SCP - Containment Breach has such functions).
    [Fact]
    public void A_function_with_more_than_sixteen_parameters_and_a_Type_among_them()
    {
        const string source = """
            Type P
             Field v
            End Type
            Function Sum(a,b,c,d,e,f,g,h,i,j,k,l,m,n,o,q, x.P, s$="!")
             Return a+b+c+d+e+f+g+h+i+j+k+l+m+n+o+q+x\v
            End Function
            Function Make.P(a,b,c,d,e,f,g,h,i,j,k,l,m,n,o,q,r)
             x.P = New P
             x\v = a+r
             Return x
            End Function
            Function Many#(a#,b#,c#,d#,e#,f#,g#,h#,i#,j#,k#,l#,m#,n#,o#,q#,r#,s#,t#,u#)
             Return a+u
            End Function
            p.P = Make(1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,99)
            Print p\v
            Print Sum(1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16, p)
            Print Many(1.5,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,2)
            """;
        Same(source, "100\n236\n3.5\n");
    }
}
