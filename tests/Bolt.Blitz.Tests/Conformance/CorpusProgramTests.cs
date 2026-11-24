using System.Text;

namespace Bolt.Blitz.Tests.Conformance;

/// <summary>The bundled programs that need no window (the basic tutorials that only Print and Input), run whole from the
/// corpus. Every expected output was printed by real Blitz3D 1.98 (run with BOLT_ORACLE=1 to check again). Left out:
/// hello.bb (empty), goto1.bb (loops forever printing), "if then.bb" and "if then1.bb" (VWait, KeyHit), "random
/// numbers.bb" (MouseWait) and every program that opens graphics.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class CorpusProgramTests
{
    static string Tutorial(string name) =>
        Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(Corpus.Root, "_release", "tutorials", "basic_tuts", name)));

    [Theory]
    [InlineData("array2.bb", "", "")]
    [InlineData("step.bb", "", "0\n2\n4\n6\n8\n10\n")]
    [InlineData("variables1.bb", "", "1111\nVic 20\n")]
    [InlineData("variables2.bb", "", "1111\nVic 20\n")]
    [InlineData("print.bb", "", "Hello sheep\nHello cup of tea\n")]
    [InlineData("simple maths.bb", "", "4\n4\n0\n1\n")]
    [InlineData("variables.bb", "", "4\n")]
    [InlineData("maths.bb", "", "650\n546\n0\n")]
    [InlineData("variables3.bb", "", "Welcome to the world of programming.\n")]
    [InlineData("input1.bb", "Sam\n", "Enter your name:  Sam\nYour name is: \nSam\nHello \nSam\n")]
    [InlineData("goto.bb", "", "Emily & Ellis were here today\nSo was George and his furry animals\n")]
    [InlineData("end if.bb", "", "Welcome to the machine - Commodore and Atari...\n")]
    [InlineData("input.bb", "3\n4\n",
        "Type a number: 3\nType another number: 4\nYour two numbers are \n3\n4\nIf you add your two numbers together they equal: \n7\n")]
    [InlineData("array1.bb", "", "Thursday\n")]
    [InlineData("array.bb", "", "Monday\nWednesday\nFriday\nSunday\n")]
    public void Basic_tutorial_prints_what_Blitz3D_prints(string file, string input, string expected) =>
        Assert.Equal(expected, BlitzRun.Output(Tutorial(file), input));

    [Fact]
    public void For_next_loop_tutorial_counts_to_100() =>
        Assert.Equal(string.Concat(Enumerable.Range(0, 101).Select(i => i + "\n")), BlitzRun.Output(Tutorial("for next loop.bb")));
}
