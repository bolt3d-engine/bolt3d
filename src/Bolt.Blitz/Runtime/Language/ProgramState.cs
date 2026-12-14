using System.Runtime.CompilerServices;

namespace Bolt.Blitz;

/// <summary>The static slots compiled code reads and writes. Plain static fields, read with <c>Expression.Field(null, ...)</c>:
/// they cost nothing measurable, where an AsyncLocal costs 5-8x per command call (docs/reports/m1-storage.md, Question 1).
/// The price: one Blitz program runs at a time per process (<see cref="Runtime"/> is that one "running" check).</summary>
static class ProgramState
{
    /// <summary>The runtime of the running program, passed to commands that take one; null when none runs.</summary>
    internal static BlitzRuntime? Runtime;

    /// <summary>The running program's storage instance (globals, function delegates), typed object because each program
    /// emits its own class; compiled code casts it (ProgramStorage). Null when none runs.</summary>
    internal static object? Program;

    /// <summary>The id of the statement that runs now, stored by compiled code before each statement; -1 before the
    /// first (<see cref="BlitzProgram.Run"/> stores that at its start: no initialiser here, which would give the class a
    /// static constructor). A runtime error is reported at this statement.</summary>
    internal static int Statement;

    /// <summary>The most Gosubs that may be pending at once. Blitz3D keeps return addresses on the machine stack and
    /// crashes beyond about 250,000 (measured on Blitz3D 1.98); Bolt allows four times that, then stops the program with
    /// Blitz3D's "Stack overflow!" rather than growing without bound.</summary>
    internal const int GosubLimit = 1_000_000;

    const int InitialReturnSites = 64;

    // The pending Gosubs: the number of each one's return site, innermost last.
    static int[]? returnSites;   // made on the first Gosub (a static initialiser would give the class a static constructor)
    static int gosubDepth;

    /// <summary>The error of unbounded recursion: Blitz3D's own panic text, as for Gosub. Blitz3D 1.98 itself crashes
    /// (access violation) there.</summary>
    internal static BlitzRuntimeException StackOverflow() => new("Stack overflow!");

    /// <summary>Empties the Gosub stack, for a new run. The array is kept unless an earlier run grew it.</summary>
    internal static void ResetGosubs()
    {
        if (returnSites is { Length: not InitialReturnSites }) returnSites = null;
        gosubDepth = 0;
    }

    /// <summary>A Gosub: remembers the return site it came from.</summary>
    internal static void PushReturn(int site)
    {
        var sites = returnSites;
        if (sites is null || gosubDepth == sites.Length) sites = GrowReturnSites();
        sites[gosubDepth++] = site;
    }

    /// <summary>A Return: the return site of the innermost pending Gosub, or -1 when none is pending.</summary>
    internal static int PopReturn() => gosubDepth == 0 ? -1 : returnSites![--gosubDepth];

    static int[] GrowReturnSites()
    {
        if (returnSites is not { } sites) return returnSites = new int[InitialReturnSites];
        if (sites.Length >= GosubLimit) throw new BlitzRuntimeException("Stack overflow!");
        Array.Resize(ref returnSites, Math.Min(sites.Length * 2, GosubLimit));
        return returnSites;
    }

    /// <summary>The stack (in bytes) a function may use, below the half of the reserve kept for commands and the host:
    /// the budget the stack checks measure against (see Context).</summary>
    internal const int StackBudget = 64 * 1024;

    const int StackStep = 32 * 1024;

    /// <summary>Whether <paramref name="bytes"/> (more than the budget) and the budget for commands are left: steps down
    /// StackStep bytes at a time (each step is well under the reserve that the check before it guaranteed) and checks
    /// again, until what is left to find fits the budget. Only paths through very large frames use it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool HasStackFor(int bytes)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) return false;
        return bytes <= StackBudget || Deeper(bytes - StackStep);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool Deeper(int bytes)
    {
        Span<byte> step = stackalloc byte[StackStep];
        step[0] = 1;
        step[^1] = 1;
        return HasStackFor(bytes) && step[0] + step[^1] == 2;
    }
}
