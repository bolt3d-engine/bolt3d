using System.Text;

namespace Bolt.Blitz.Tests.Conformance;

/// <summary>The 25 basic tutorials bundled with Blitz3D (<c>_release/tutorials/basic_tuts</c> of the corpus) and what
/// the 16 that only print (and read typed lines) print. Every expected transcript was printed by real Blitz3D 1.98 (the
/// test host's CorpusProgramTests checks them again with BOLT_ORACLE=1); the window tests in
/// Bolt.Blitz.SmokeTests compile this file too and expect the same transcripts in a window.</summary>
public static class BasicTutorials
{
    /// <summary>Every tutorial program, by file name.</summary>
    public static readonly string[] Files =
    [
        "array.bb", "array1.bb", "array2.bb", "counter.bb", "doublebuffering.bb", "end if.bb", "for next loop.bb",
        "goto.bb", "goto1.bb", "hello.bb", "if then.bb", "if then1.bb", "input.bb", "input1.bb", "maths.bb", "print.bb",
        "random numbers.bb", "simple maths.bb", "step.bb", "types1.bb", "types2.bb", "variables.bb", "variables1.bb",
        "variables2.bb", "variables3.bb",
    ];

    /// <summary>The 16 tutorials that only print: (file, the lines typed at its Input prompts, what it prints).</summary>
    public static readonly (string File, string[] Typed, string Expected)[] TextOnly =
    [
        ("array2.bb", [], ""),
        ("step.bb", [], "0\n2\n4\n6\n8\n10\n"),
        ("variables1.bb", [], "1111\nVic 20\n"),
        ("variables2.bb", [], "1111\nVic 20\n"),
        ("print.bb", [], "Hello sheep\nHello cup of tea\n"),
        ("simple maths.bb", [], "4\n4\n0\n1\n"),
        ("variables.bb", [], "4\n"),
        ("maths.bb", [], "650\n546\n0\n"),
        ("variables3.bb", [], "Welcome to the world of programming.\n"),
        ("input1.bb", ["Sam"], "Enter your name:  Sam\nYour name is: \nSam\nHello \nSam\n"),
        ("goto.bb", [], "Emily & Ellis were here today\nSo was George and his furry animals\n"),
        ("end if.bb", [], "Welcome to the machine - Commodore and Atari...\n"),
        ("input.bb", ["3", "4"],
            "Type a number: 3\nType another number: 4\nYour two numbers are \n3\n4\nIf you add your two numbers together they equal: \n7\n"),
        ("array1.bb", [], "Thursday\n"),
        ("array.bb", [], "Monday\nWednesday\nFriday\nSunday\n"),
        ("for next loop.bb", [], string.Concat(Enumerable.Range(0, 101).Select(i => i + "\n"))),
    ];

    /// <summary>The tutorial's source, read from the corpus as Blitz3D reads it (one byte a character).</summary>
    public static string Source(string file) =>
        Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(Corpus.Root, "_release", "tutorials", "basic_tuts", file)));
}
