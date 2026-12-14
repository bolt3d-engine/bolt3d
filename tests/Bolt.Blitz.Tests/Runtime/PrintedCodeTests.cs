using System.ComponentModel;
using System.Reflection;

namespace Bolt.Blitz.Tests.Runtime;

/// <summary>The public, hidden support class that printed C# calls, and the class that hands a printed program to the runtime.</summary>
[Collection(Conformance.BlitzProgramsCollection.Name)] // a run takes the process-wide slot
public class PrintedCodeTests
{
    [Fact] public void Every_runtime_method_a_tree_calls_has_a_printed_target()
    {
        var called = typeof(RuntimeMembers).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            .Where(f => f.FieldType == typeof(MethodInfo)).Select(f => (MethodInfo)f.GetValue(null)!)
            .Where(m => m.DeclaringType!.Assembly == typeof(PrintedCode).Assembly && !m.DeclaringType.IsPublic);
        var seen = 0;
        foreach (var method in called)
        {
            seen++;
            var key = method.IsGenericMethod ? method.GetGenericMethodDefinition() : method;
            Assert.True(RuntimeMembers.PrintedTargets.TryGetValue(key, out var name), method.DeclaringType!.Name + "." + method.Name);
            Assert.Contains(typeof(PrintedCode).GetMethods(), m => m.Name == name
                && m.GetParameters().Select(p => p.ParameterType.Name).SequenceEqual(method.GetParameters().Select(p => p.ParameterType.Name)));
        }
        Assert.True(seen > 30, "the census saw only " + seen);
    }

    [Fact] public void The_census_sees_the_math_the_trees_call()
    {
        var math = typeof(RuntimeMembers).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            .Where(f => f.FieldType == typeof(MethodInfo)).Select(f => (MethodInfo)f.GetValue(null)!)
            .Where(m => m.DeclaringType == typeof(BlitzMath)).Select(m => m.Name).ToHashSet();
        Assert.Superset(new HashSet<string> { "Divide", "Modulo", "Abs", "Sgn", "FloatEqual", "FloatNotEqual", "Pow" }, math);
    }

    [Fact] public void A_printed_program_reports_positions_from_its_table()
    {
        var p = new PrintedProgram(() => { PrintedCode.Statement = 1; throw new BlitzRuntimeException("boom"); }, () => { },
            ["main.bb", "lib/util.bb"], [0, 3, 1, 1, 9, 5], debug: false);
        var e = Assert.Throws<BlitzRuntimeException>(() => p.Run(new BlitzRunOptions { Host = new TestHost() }));
        Assert.Equal("lib/util.bb(9): boom", e.Message);
    }

    [Fact] public void A_printed_program_runs_its_new_run_first_and_ends_cleanly()
    {
        var order = new List<string>();
        var p = new PrintedProgram(() => order.Add("main:" + PrintedCode.Statement), () => order.Add("new"), ["main.bb"], [0, 1, 1], debug: false);
        p.Run(new BlitzRunOptions { Host = new TestHost() });
        Assert.Equal(["new", "main:-1"], order);
    }

    [Fact] public void Printed_support_is_hidden_from_completion()
    {
        foreach (var t in new[] { typeof(PrintedCode), typeof(PrintedProgram), typeof(PrintedDebug), typeof(BlitzObjectList), typeof(BlitzObjectHandles), typeof(BlitzData) })
        {
            Assert.True(t.IsPublic, t.Name);
            Assert.Equal(EditorBrowsableState.Never, t.GetCustomAttribute<EditorBrowsableAttribute>()!.State);
        }
    }

    [Fact] public void Forwarders_give_what_the_runtime_gives()
    {
        Assert.Equal(BlitzMath.Divide(7, 2), PrintedCode.Divide(7, 2));
        Assert.Throws<BlitzRuntimeException>(() => PrintedCode.Divide(1, 0));
        Assert.Equal(1, PrintedCode.Sgn(5));
        Assert.Equal(BlitzMath.Pow(2, 3), PrintedCode.Pow(2, 3));
        Assert.Equal(3, PrintedCode.Index(3, 4));
        Assert.Throws<BlitzRuntimeException>(() => PrintedCode.VectorIndex(4, 4));
        Assert.Equal(["", ""], PrintedCode.NewArray<string>(2));
        Assert.Equal(7, PrintedCode.At(7, 0));
        Assert.Throws<BlitzRuntimeException>(() => PrintedCode.Fail<int>("x"));
        PrintedCode.PushReturn(5);
        Assert.Equal(5, PrintedCode.PopReturn());
        Assert.Equal(-1, PrintedCode.PopReturn());
        Assert.True(PrintedCode.HasStack());
    }
}
