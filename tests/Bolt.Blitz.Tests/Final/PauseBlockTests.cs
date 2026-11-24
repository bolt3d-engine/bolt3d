using Bolt.Blitz.Tests.Conformance;

namespace Bolt.Blitz.Tests.Final;

/// <summary>Final review, item 6: each scope has one pause block that every statement's pause check jumps to and returns
/// from. Stepping still stops at every statement (and at the loops' Wend, Until and Next), with the locals of the moment.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class PauseBlockTests
{
    static (string Output, PauseRecorder Debugger) Step(string source)
    {
        var host = new TestHost();
        var debugger = new PauseRecorder { Answer = _ => DebugAction.Step };
        BlitzProgram.LoadFromText(BlitzRun.File, source, new BlitzRunOptions { Host = host, Debugger = debugger }).Run();
        return (host.Output.ToString(), debugger);
    }

    [Fact]
    public void Stepping_through_loops_and_a_function_stops_at_every_statement_and_resumes_where_it_was()
    {
        const string source = """
            Stop
            t = 10
            For i = 1 To 2
             t = t + Twice(i)
            Next
            While t > 15
             t = t - 1
            Wend
            Print t
            Function Twice(n)
             Local d = n * 2
             Return d
            End Function
            """;
        var (output, debugger) = Step(source);
        Assert.Equal("15\n", output);
        Assert.Equal([1, 2, 3, 4, 11, 12, 5, 4, 11, 12, 5, 6, 7, 8, 9], debugger.Lines);
        // In Twice, the second time: n = 2, then d = 4 before the Return.
        var returns = debugger.Pauses.Where(p => p.Position.Line == 12).ToList();
        Assert.Equal(2, returns[1].Locals.Single(l => l.Name == "n").Value);
        Assert.Equal(4, returns[1].Locals.Single(l => l.Name == "d").Value);
        Assert.Equal(["twice", ""], returns[1].Stack.Select(f => f.Function));
        // In the main program, after the loop: t = 16 at the While's body.
        Assert.Equal(16, debugger.Pauses.First(p => p.Position.Line == 7).Locals.Single(l => l.Name == "t").Value);
    }

    [Fact]
    public void A_large_main_program_with_many_locals_compiles_and_steps()
    {
        var lines = Enumerable.Range(0, 400).Select(k => $"v{k} = {k} + v{(k + 399) % 400}").ToList();
        var source = "Stop\n" + string.Join("\n", lines) + "\nPrint v399";
        var (output, debugger) = Step(source);
        Assert.Equal("79800\n", output);
        Assert.Equal(Enumerable.Range(1, 402).ToArray(), debugger.Lines);
        Assert.Equal(400, debugger.Pauses[^1].Locals.Count);
    }
}
