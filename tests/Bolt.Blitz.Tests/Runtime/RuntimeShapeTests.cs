using System.Reflection;
using Bolt.Blitz.Tests.Final;

namespace Bolt.Blitz.Tests.Runtime;

/// <summary>The runtime classes compiled code calls keep no Reflection and (the hot ones) no static constructor, so that a
/// native build needs neither: the lookups live in <see cref="RuntimeMembers"/>.</summary>
[Collection(Conformance.BlitzProgramsCollection.Name)]
public class RuntimeShapeTests
{
    static readonly Type[] runtime = [typeof(ProgramState), typeof(DebugState), typeof(BlitzArrays), typeof(BlitzObjects), typeof(BlitzData), typeof(BlitzMath)];

    [Fact] public void Runtime_classes_hold_no_reflection()
    {
        foreach (var type in runtime)
            Assert.DoesNotContain(type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic),
                f => typeof(MemberInfo).IsAssignableFrom(f.FieldType));
    }

    // Native code checks a class's static constructor on every access to its fields: none of these may have one.
    [Fact] public void Hot_runtime_classes_have_no_static_constructor()
    {
        foreach (var type in new[] { typeof(ProgramState), typeof(DebugState), typeof(BlitzArrays), typeof(BlitzObjects) })
            Assert.Null(type.TypeInitializer);
    }

    [Fact] public void A_paused_program_reads_globals_through_the_table()
    {
        var debugger = new PauseRecorder();
        BlitzProgram.LoadFromText("g.bb", "Global score = 7\nStop", new BlitzRunOptions { Host = new TestHost(), Debugger = debugger }).Run();
        Assert.Equal(7, debugger.Pauses.Last().Globals.Single(g => g.Name == "score").Value);
    }
}
