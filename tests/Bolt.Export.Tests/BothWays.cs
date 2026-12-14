namespace Bolt.Export.Tests;

/// <summary>Runs one Blitz program on a <see cref="Bolt.Blitz.TestHost"/> twice, once through the expression trees and
/// once through its printed C#, and gives the two transcripts, errors included as <c>file(line): message</c>. Trees are
/// the reference: a difference is a bug of the printer.</summary>
static class BothWays
{
    /// <summary>The transcripts of the trees and of the printed C#. Needs the whole-program printer (Task 8).</summary>
    public static (string Trees, string Printed) Run(string source, bool debug = false) =>
        throw new NotImplementedException("Task 8");
}
