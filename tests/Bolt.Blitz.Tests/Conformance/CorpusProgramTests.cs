namespace Bolt.Blitz.Tests.Conformance;

/// <summary>The bundled programs that need no window (the basic tutorials that only Print and Input), run whole from the
/// corpus. Every expected output (in <see cref="BasicTutorials.TextOnly"/>) was printed by real Blitz3D 1.98 (run with
/// BOLT_ORACLE=1 to check again). Left out: hello.bb (empty), goto1.bb (loops forever printing), "if then.bb" and "if
/// then1.bb" (VWait, KeyHit), "random numbers.bb" (MouseWait) and every program that opens graphics; all 25 run in a
/// window in Bolt.Blitz.SmokeTests' TutorialTests.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class CorpusProgramTests
{
    public static TheoryData<string> TextOnlyFiles => new(BasicTutorials.TextOnly.Select(t => t.File));

    [Theory]
    [MemberData(nameof(TextOnlyFiles))]
    public void Basic_tutorial_prints_what_Blitz3D_prints(string file)
    {
        var (_, typed, expected) = BasicTutorials.TextOnly.Single(t => t.File == file);
        Assert.Equal(expected, BlitzRun.Output(BasicTutorials.Source(file), string.Concat(typed.Select(line => line + "\n"))));
    }
}
