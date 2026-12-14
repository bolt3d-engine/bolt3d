using System.Linq.Expressions;
using System.Reflection;
using System.Text;
using Bolt.Blitz;
using Bolt.Export;

namespace Bolt.Export.Tests;

/// <summary>Method bodies printed from expression trees: variables, statements, labels, jumps and switches. The unit tests
/// compare printed bodies exactly; the others run whole programs both ways (<see cref="BothWays"/>).</summary>
public class StatementTests
{
    /// <summary>The finished trees of a program bound in release mode.</summary>
    static ProgramTrees Trees(string source, bool debug = false) =>
        ProgramCompiler.Trees(BlitzProgram.Bind(ProgramLoader.LoadFromText("main.bb", source), new BlitzRunOptions { Debug = debug }));

    static string Body(LambdaExpression lambda, bool checksStack = false, ProgramStorage? storage = null) =>
        Body(new Names(storage), lambda, checksStack);

    static string Body(Names names, LambdaExpression lambda, bool checksStack = false)
    {
        var output = new StringBuilder();
        new StatementPrinter(names, output).Body(lambda, checksStack);
        return output.ToString().Replace("\r\n", "\n");
    }

    [Fact] public void Control_flow_runs_the_same()
    {
        foreach (var source in new[] {
            "For i = 1 To 3 : Print i : Next",
            "i = 0\nRepeat : i = i + 1 : Until i = 5\nPrint i",
            "While i < 3 : i = i + 1 : Wend : Print i",
            "x = 2\nSelect x\nCase 1 Print \"a\"\nCase 1 Print \"b\"\nCase 2, 3 Print \"c\"\nDefault Print \"d\"\nEnd Select",
            "Gosub a : Print \"back\" : End\n.a\nPrint \"in\" : Return",
            "Goto skip : Print \"no\"\n.skip\nPrint \"yes\"",
            "For i = 1 To 10 : If i = 3 Then Exit\nNext : Print i",
            "Restore d : Read a, b$ : Print a + b\n.d\nData 4, \"x\"" })
        {
            var (trees, printed) = BothWays.Run(source);
            Assert.Equal(trees, printed);
        }
    }

    /// <summary>The brief's case: the tree of <c>If x Then Goto a</c> is "unless x, jump past the Then; jump to a", and
    /// prints so. Above it: the declaration, Blitz's zeroing of x, and the main program's stack check.</summary>
    [Fact] public void An_if_with_a_goto_prints_as_if_and_goto()
    {
        var trees = Trees("If x Then Goto a\n.a");
        Assert.Equal("""
                    unchecked
                    {
                        int v0_x = default;
                        v0_x = default(int);
                        if (!B.HasStack())
                        {
                            throw B.StackOverflow();
                        }
                        if (!(v0_x != 0)) goto L0;
                        goto L1;
                        L0: ;
                        L1: ;
                    }

            """.Replace("\r\n", "\n"), Body(trees.Main, storage: trees.Storage));
    }

    /// <summary>A function's Return stores the result and jumps to the end, where the result is returned; a function that
    /// checks the stack keeps its frame first, so the call before the return is never a tail call. The parameter is
    /// named first (v0_n), then the hidden result (t1).</summary>
    [Fact] public void A_function_that_checks_the_stack_keeps_its_frame_before_return()
    {
        var trees = Trees("Function f(n)\nIf n > 0 Then Return f(n - 1)\nReturn n\nEnd Function\nPrint f(3)");
        var f = Assert.Single(trees.Functions);
        Assert.True(f.ChecksStack);
        var names = new Names(trees.Storage);
        Assert.Equal("""
                    unchecked
                    {
                        int t1 = default;
                        t1 = default(int);
                        if (!B.HasStack())
                        {
                            throw B.StackOverflow();
                        }
                        if (!(v0_n > 0)) goto L0;
                        B.Statement = 3;
                        t1 = P.F_f(v0_n - 1);
                        goto L1;
                        L0: ;
                        t1 = v0_n;
                        goto L1;
                        L1: ;
                        B.KeepFrame();
                        return t1;
                    }

            """.Replace("\r\n", "\n"), Body(names, f.Code, f.ChecksStack));
        Assert.Equal("v0_n", names.Local(f.Code.Parameters[0]));
        Assert.DoesNotContain("KeepFrame", Body(f.Code, checksStack: false, trees.Storage));
    }

    [Fact] public void A_label_no_goto_reaches_is_left_out()
    {
        LabelTarget used = Expression.Label("used"), unused = Expression.Label("unused");
        var lambda = Expression.Lambda<Action>(Expression.Block(Expression.Label(unused), Expression.Goto(used), Expression.Label(used)));
        Assert.Equal("""
                    unchecked
                    {
                        goto L0;
                        L0: ;
                    }

            """.Replace("\r\n", "\n"), Body(lambda));
    }

    /// <summary>A Select over constant ints is a switch whose cases jump to the bodies (a value met twice is dropped by the
    /// binder); with no match the Default body runs, then every body jumps to the end.</summary>
    [Fact] public void A_select_prints_as_a_switch_with_goto_cases()
    {
        var trees = Trees("x = 2\nSelect x\nCase 1 y = 1\nCase 2, 3, 1 y = 2\nDefault y = 3\nEnd Select");
        Assert.Equal("""
                    unchecked
                    {
                        int v0_x = default;
                        int v1_y = default;
                        v0_x = default(int);
                        v1_y = default(int);
                        if (!B.HasStack())
                        {
                            throw B.StackOverflow();
                        }
                        v0_x = 2;
                        switch (v0_x)
                        {
                            case 1: goto L0;
                            case 2: case 3: goto L1;
                        }
                        v1_y = 3;
                        goto L2;
                        L0: ;
                        v1_y = 1;
                        goto L2;
                        L1: ;
                        v1_y = 2;
                        goto L2;
                        L2: ;
                    }

            """.Replace("\r\n", "\n"), Body(trees.Main, storage: trees.Storage));
    }

    /// <summary>Statement shapes built by hand: a command statement (<c>{ command(…); 0 }</c>) is the call alone, a value
    /// C# takes no statement of is discarded through <c>_</c>, one with no effect is left out; branches and switch sections
    /// with more than one jump get braces or a <c>break</c>; nested blocks open out and declare their variables at the top.</summary>
    [Fact] public void Statements_print_as_CSharp_takes_them()
    {
        var (a, b, s) = (Expression.Variable(typeof(int), "a"), Expression.Variable(typeof(int), "$t"), Expression.Variable(typeof(string), "s"));
        var print = typeof(ConsoleCommands).GetMethod(nameof(ConsoleCommands.Print))!;
        var runtime = Expression.Field(null, typeof(ProgramState).GetField("Runtime", BindingFlags.NonPublic | BindingFlags.Static)!);
        var concat = typeof(string).GetMethod(nameof(string.Concat), [typeof(string), typeof(string)])!;
        var end = Expression.Label("end");
        var lambda = Expression.Lambda<Func<int, int>>(Expression.Block(typeof(int), [a],
            Expression.Block(typeof(int), Expression.Call(print, runtime, Expression.Constant("hi")), Expression.Constant(0)),
            Expression.Add(a, Expression.Constant(1)),
            Expression.Call(concat, s, s),
            a,
            Expression.Block([b, s], Expression.Assign(b, a)),
            Expression.IfThenElse(Expression.Equal(a, b),
                Expression.Assign(a, Expression.Constant(1)),
                Expression.Block(Expression.Assign(a, Expression.Constant(2)), Expression.Goto(end))),
            Expression.Switch(typeof(void), a, Expression.Assign(b, Expression.Constant(9)), null,
                Expression.SwitchCase(Expression.Assign(b, Expression.Constant(-1)), Expression.Constant(int.MinValue), Expression.Constant(-1))),
            Expression.Throw(Expression.New(typeof(BlitzRuntimeException).GetConstructor([typeof(string)])!, Expression.Constant("oops"))),
            Expression.Label(end),
            b), Expression.Parameter(typeof(int), "p"));
        Assert.Equal("""
                    unchecked
                    {
                        int v1_a = default;
                        int t2 = default;
                        string v3_s = default;
                        global::Bolt.Blitz.ConsoleCommands.Print(B.Runtime, "hi");
                        _ = v1_a + 1;
                        _ = v3_s + v3_s;
                        t2 = v1_a;
                        if (v1_a == t2)
                        {
                            v1_a = 1;
                        }
                        else
                        {
                            v1_a = 2;
                            goto L0;
                        }
                        switch (v1_a)
                        {
                            case int.MinValue: case -1:
                                t2 = -1;
                                break;
                            default:
                                t2 = 9;
                                break;
                        }
                        throw new global::Bolt.Blitz.BlitzRuntimeException("oops");
                        L0: ;
                        return t2;
                    }

            """.Replace("\r\n", "\n"), Body(lambda));
    }

    [Fact] public void Statements_the_binder_never_builds_are_refused()
    {
        static void Refused(Expression body, string kind)
        {
            var e = Assert.Throws<NotSupportedException>(() => Body(Expression.Lambda<Action>(body)));
            Assert.Contains(kind, e.Message);
        }
        var a = Expression.Variable(typeof(int), "a");
        var s = Expression.Variable(typeof(string), "s");
        Refused(Expression.Loop(Expression.Empty()), "Loop");
        Refused(Expression.TryFinally(Expression.Empty(), Expression.Empty()), "Try");
        var valued = Expression.Label(typeof(int), "v");
        Refused(Expression.Block([a], Expression.Assign(a, Expression.Label(valued, Expression.Constant(1)))), "Label");
        Refused(Expression.Block(Expression.Goto(valued, Expression.Constant(1), typeof(void)), Expression.Label(valued, Expression.Constant(0)), Expression.Empty()), "value");
        Refused(Expression.Block([s], Expression.Switch(s, Expression.SwitchCase(Expression.Empty(), Expression.Constant("x")))), "compares");
        Refused(Expression.Block([a], Expression.Switch(a, Expression.SwitchCase(Expression.Empty(), a))), "constant");
        var inside = Expression.Label("inside");
        Refused(Expression.Block([a], Expression.Goto(inside), Expression.IfThen(Expression.Equal(a, a), Expression.Label(inside))), "branch");
        // A binary node with a conversion lambda is refused, not visited for ever.
        var p = Expression.Parameter(typeof(string), "p");
        Refused(Expression.Block([s], Expression.Coalesce(s, Expression.Constant(""), Expression.Lambda<Func<string, string>>(p, p)), Expression.Empty()), "lambda");
    }

    // ----- printed bodies compile -----

    /// <summary>Printed bodies, put in methods of a class by hand (the program printer's job), compile with Roslyn; a
    /// recursive function's body also runs.</summary>
    [Fact] public void Printed_bodies_compile_and_run()
    {
        foreach (var debug in new[] { false, true })
        {
            var trees = Trees("""
                Function f(n)
                  If n > 0 Then Return f(n - 1)
                  Return n + 10
                End Function
                For i = 1 To 3 : x = x + i : Next
                Select x
                Case 6 : y = 1
                Case 2, 3 : y = 2
                Default : y = 3
                End Select
                While x > 0 : x = x - 1 : If x = 2 Then Exit
                Wend
                Repeat : x = x + 1 : Until x > 4
                Gosub a
                End
                .a
                y = f(3)
                Return
                """, debug);
            var names = new Names(trees.Storage);
            var code = new StringBuilder(StatementPrinter.Pragmas).Append('\n');
            code.Append("using B = global::Bolt.Blitz.PrintedCode;\nnamespace BoltGame;\npublic static class P\n{\n    public static void Main()\n    {\n");
            new StatementPrinter(names, code).Body(trees.Main, false);
            var f = Assert.Single(trees.Functions);
            var body = new StringBuilder();
            new StatementPrinter(names, body).Body(f.Code, f.ChecksStack);
            code.Append("    }\n\n    public static int F_f(int ").Append(names.Local(f.Code.Parameters[0])).Append(")\n    {\n").Append(body).Append("    }\n}\n");
            var type = RoslynBackend.CompileAssembly(code.ToString()).GetType("BoltGame.P")!;
            if (!debug) Assert.Equal(10, type.GetMethod("F_f")!.Invoke(null, [3]));
        }
    }

    // ----- every body of the samples and games -----

    /// <summary>Every body of every sample and game, in release and debug mode, prints: the statement shapes the binder
    /// builds are all known. (That the printed programs compile is <see cref="ProgramTests.Every_sample_prints_and_compiles"/>.)</summary>
    [Fact] public void Every_body_of_the_samples_prints()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "Bolt.sln"))) root = Path.GetDirectoryName(root)!;
        var programs = Directory.GetFiles(Path.Combine(root, "samples", "blitz"), "main.bb", SearchOption.AllDirectories);
        Assert.NotEmpty(programs);
        var bodies = 0;
        foreach (var file in programs)
            foreach (var debug in new[] { false, true })
            {
                var trees = ProgramCompiler.Trees(BlitzProgram.Bind(ProgramLoader.Load(file), new BlitzRunOptions { Debug = debug }));
                var names = new Names(trees.Storage);
                foreach (var (lambda, checks) in trees.Functions.Select(f => (f.Code, f.ChecksStack)).Prepend((trees.Main, false)))
                {
                    try { new StatementPrinter(names, new StringBuilder()).Body(lambda, checks); }
                    catch (NotSupportedException e) { Assert.Fail($"{Path.GetRelativePath(root, file)} (debug {debug}), {lambda.Name}: {e.Message}"); }
                    bodies++;
                }
            }
        Assert.True(bodies > 100, $"only {bodies} bodies");
    }
}
