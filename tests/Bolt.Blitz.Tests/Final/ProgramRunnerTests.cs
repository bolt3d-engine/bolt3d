namespace Bolt.Blitz.Tests.Final;

/// <summary>Running a compiled program needs no compiler: a hand-made <see cref="CompiledProgram"/> runs and reports
/// its error position.</summary>
[Collection(Conformance.BlitzProgramsCollection.Name)]
public class ProgramRunnerTests
{
    [Fact]
    public void A_hand_made_program_runs_and_reports_its_error_position()
    {
        var positions = new[] { new SourcePosition("a.bb", 1, 1), new SourcePosition("a.bb", 2, 1) };
        var compiled = new CompiledProgram(
            () => { ProgramState.Statement = 1; throw new BlitzRuntimeException("boom"); },
            positions, () => new object(), Debug: false,
            new DebugTables([""], [[]], [], positions));
        var e = Assert.Throws<BlitzRuntimeException>(() =>
            new ProgramRunner(compiled, "a.bb", new BlitzRunOptions { Host = new TestHost() }).Run());
        Assert.Equal("a.bb(2): boom", e.Message);
    }
}
