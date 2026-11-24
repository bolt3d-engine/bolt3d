using System.Reflection;

namespace Bolt.Blitz;

/// <summary>The static slots compiled code reads and writes. Plain static fields, read with <c>Expression.Field(null, ...)</c>:
/// they cost nothing measurable, where <see cref="BlitzRuntime.Current"/> (an AsyncLocal) costs 5-8x per command call
/// (docs/reports/m1-storage.md, Question 1). The price: one Blitz program runs at a time per process.</summary>
static class ProgramState
{
    /// <summary>The runtime of the running program, passed to commands that take one; null when none runs.</summary>
    internal static BlitzRuntime? Runtime;

    /// <summary>The id of the statement that runs now, stored by compiled code before each statement; -1 before the
    /// first. A runtime error is reported at this statement.</summary>
    internal static int Statement = -1;

    /// <summary>The most Gosubs that may be pending at once. Blitz3D keeps return addresses on the machine stack and
    /// crashes beyond about 250,000 (measured on Blitz3D 1.98); Bolt allows four times that, then stops the program with
    /// Blitz3D's "Stack overflow!" rather than growing without bound.</summary>
    internal const int GosubLimit = 1_000_000;

    const int InitialReturnSites = 64;

    // The pending Gosubs: the number of each one's return site, innermost last.
    static int[] returnSites = new int[InitialReturnSites];
    static int gosubDepth;

    internal static readonly FieldInfo RuntimeField = Field(nameof(Runtime));
    internal static readonly FieldInfo StatementField = Field(nameof(Statement));
    internal static readonly MethodInfo PushReturnMethod = Method(nameof(PushReturn));
    internal static readonly MethodInfo PopReturnMethod = Method(nameof(PopReturn));

    /// <summary>Empties the Gosub stack, for a new run.</summary>
    internal static void ResetGosubs()
    {
        returnSites = new int[InitialReturnSites];
        gosubDepth = 0;
    }

    /// <summary>A Gosub: remembers the return site it came from.</summary>
    internal static void PushReturn(int site)
    {
        if (gosubDepth == returnSites.Length) GrowReturnSites();
        returnSites[gosubDepth++] = site;
    }

    /// <summary>A Return: the return site of the innermost pending Gosub, or -1 when none is pending.</summary>
    internal static int PopReturn() => gosubDepth == 0 ? -1 : returnSites[--gosubDepth];

    static void GrowReturnSites()
    {
        if (returnSites.Length >= GosubLimit) throw new BlitzRuntimeException("Stack overflow!");
        Array.Resize(ref returnSites, Math.Min(returnSites.Length * 2, GosubLimit));
    }

    static FieldInfo Field(string name) =>
        typeof(ProgramState).GetField(name, BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException($"ProgramState.{name} not found");

    static MethodInfo Method(string name) =>
        typeof(ProgramState).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException($"ProgramState.{name} not found");
}
