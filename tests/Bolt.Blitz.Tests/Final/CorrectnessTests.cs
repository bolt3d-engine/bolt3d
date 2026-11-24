using System.Linq.Expressions;
using Bolt.Blitz.Tests.Conformance;

namespace Bolt.Blitz.Tests.Final;

public static class HostStopCommands
{
    [BlitzCommand] public static void Stop(BlitzRuntime runtime) => runtime.Host.WriteLine("host stop");
}

public static class BlankNameCommands
{
    [BlitzCommand("")] public static void Nameless() { }
}

public static class SpaceNameCommands
{
    [BlitzCommand("  ")] public static void Spaces() { }
}

/// <summary>Final review, items 1, 11, 12 and 16. The compile error texts and positions of item 1 were printed by real
/// Blitz3D 1.98 (the oracle) on 2026-11-24.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class CorrectnessTests
{
    // ----- item 1: a constant of an object type -----

    [Theory]
    [InlineData("Type T\nField a\nEnd Type\nConst c.T = Null\nPrint 1", 4)]
    [InlineData("Const c.T = Null\nType T\nField a\nEnd Type\nPrint 1", 1)]
    public void A_constant_of_an_object_type_is_Blitz3Ds_type_not_found(string source, int line)
    {
        var e = BlitzRun.CompileError(source);
        Assert.Equal("Type \"t\" not found", e.Text);
        Assert.Equal(line, e.Position.Line);
    }

    // ----- added: a second Function of one name (Blitz3D 1.98: "program.bb":4:10: duplicate identifier) -----

    [Fact]
    public void A_second_function_of_the_same_name_is_a_duplicate_identifier()
    {
        var e = BlitzRun.CompileError("Function F()\nEnd Function\nPrint 1\nFunction f()\nEnd Function");
        Assert.Equal("duplicate identifier", e.Text);
        Assert.Equal(4, e.Position.Line);
    }

    // ----- item 11: a host's own Stop command -----

    static BlitzProgram LoadWith(string source, TestHost host, Type commands, IBlitzDebugger? debugger = null)
    {
        var options = new BlitzRunOptions { Host = host, Debugger = debugger };
        options.Commands.Add(commands);
        return BlitzProgram.LoadFromText(BlitzRun.File, source, options);
    }

    [Fact]
    public void A_command_named_Stop_from_the_options_is_called_not_taken_for_the_debugger()
    {
        var host = new TestHost();
        var debugger = new PauseRecorder();
        LoadWith("Print 1\nStop\nPrint 2", host, typeof(HostStopCommands), debugger).Run();
        Assert.Equal("1\nhost stop\n2\n", host.Output.ToString());
        Assert.Empty(debugger.Pauses);
    }

    [Fact]
    public void The_built_in_Stop_still_pauses()
    {
        var host = new TestHost();
        var debugger = new PauseRecorder();
        var options = new BlitzRunOptions { Host = host, Debugger = debugger };
        BlitzProgram.LoadFromText(BlitzRun.File, "Print 1\nStop\nPrint 2", options).Run();
        Assert.Equal("1\n2\n", host.Output.ToString());
        Assert.Equal([2], debugger.Lines);
    }

    // ----- item 12: a condition uses a comparison's boolean directly -----

    static readonly SourcePosition At = new("m.bb", 1, 1);

    [Fact]
    public void The_truth_of_a_comparison_is_its_boolean_test()
    {
        var a = Expression.Parameter(typeof(int), "a");
        var b = Expression.Parameter(typeof(int), "b");
        var less = Conversions.Binary("<", new Typed(a, TypeTag.Int), new Typed(b, TypeTag.Int), At, _ => throw new InvalidOperationException());
        var truth = Conversions.Truth(less, At);
        Assert.Equal(ExpressionType.LessThan, truth.NodeType);
        var f = Expression.Lambda<Func<int, int, bool>>(truth, a, b).Compile();
        Assert.True(f(1, 2));
        Assert.False(f(2, 1));
    }

    [Fact]
    public void The_truth_of_a_comparison_whose_right_operand_is_stored_first_keeps_the_store()
    {
        // F(1) needs more registers than a, so Blitz3D runs it first: the tree stores it, then compares.
        var program = BlitzRun.Output("Function F(x)\nPrint \"f\"\nReturn x\nEnd Function\na = 0\nIf a < F(1) + F(2) * 3 Then Print \"yes\"");
        Assert.Equal("f\nf\nyes\n", program);
        var temporaries = new List<ParameterExpression>();
        ParameterExpression Temporary(Type t)
        {
            var p = Expression.Variable(t);
            temporaries.Add(p);
            return p;
        }
        var a = Expression.Parameter(typeof(float), "a");
        var call = new Typed(Expression.Call(typeof(MathF).GetMethod(nameof(MathF.Abs), [typeof(float)])!, a), TypeTag.Float) { Need = 3, Effects = true };
        var less = Conversions.Binary("<", new Typed(a, TypeTag.Float), call, At, Temporary);
        var truth = Conversions.Truth(less, At);
        Assert.Single(temporaries);
        var block = Assert.IsAssignableFrom<BlockExpression>(truth);
        Assert.Equal(typeof(bool), block.Type);
        var f = Expression.Lambda<Func<float, bool>>(Expression.Block(temporaries, truth), a).Compile();
        Assert.True(f(-1f));
        Assert.False(f(1f));
    }

    [Fact]
    public void Not_of_a_comparison_and_constant_conditions_still_work() =>
        Assert.Equal("1\n2\n3\n", BlitzRun.Output("a = 1\nIf Not (a = 2) Then Print 1\nIf a Then Print 2\nIf 1 Then Print 3\nIf 0 Then Print 4"));

    // ----- item 16: TestHost and blank command names -----

    [Fact]
    public void TestHost_accepts_CRLF_input()
    {
        var host = new TestHost("a\r\nb\r\n");
        Assert.Equal("a", host.ReadLine(""));
        Assert.Equal("b", host.ReadLine(""));
    }

    [Fact]
    public void TestHost_writes_the_prompt_before_it_fails_on_exhausted_input()
    {
        var host = new TestHost();
        Assert.Throws<BlitzRuntimeException>(() => host.ReadLine("Name? "));
        Assert.Equal("Name? ", host.Output.ToString());
    }

    [Theory]
    [InlineData(typeof(BlankNameCommands))]
    [InlineData(typeof(SpaceNameCommands))]
    public void A_blank_command_name_is_rejected(Type commands)
    {
        var e = Assert.Throws<ArgumentException>(() => new CommandRegistry([commands]));
        Assert.Contains("blank", e.Message);
        Assert.Throws<BlitzCompileException>(() => LoadWith("Print 1", new TestHost(), commands));
    }
}
