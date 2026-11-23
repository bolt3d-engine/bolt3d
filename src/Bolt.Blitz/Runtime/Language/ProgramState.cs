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

    internal static readonly FieldInfo RuntimeField = Field(nameof(Runtime));
    internal static readonly FieldInfo StatementField = Field(nameof(Statement));

    static FieldInfo Field(string name) =>
        typeof(ProgramState).GetField(name, BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException($"ProgramState.{name} not found");
}
