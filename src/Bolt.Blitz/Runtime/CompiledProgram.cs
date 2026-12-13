namespace Bolt.Blitz;

/// <summary>A compiled program: the main program as a delegate, the position of each statement id it stores, and the
/// factory of a fresh storage instance for a run (globals zeroed, arrays empty, every function bound to its compiled
/// delegate, Data read from the start), whether it was compiled in debug mode, and what its debugger shows.</summary>
sealed record CompiledProgram(Action Main, IReadOnlyList<SourcePosition> Statements, Func<object> NewProgram, bool Debug, DebugTables DebugTables);
