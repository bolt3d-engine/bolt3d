using System.Linq.Expressions;

namespace Bolt.Blitz;

/// <summary>The finished trees of one program, before they are compiled: the main program, each function, the storage
/// layout the trees read and write (<see cref="ProgramStorage"/>), the position of each statement id, the debugger's
/// tables and the Data values. <see cref="ProgramCompiler.Compile"/> compiles them; the printer reads them.</summary>
internal sealed record ProgramTrees(
    Expression<Action> Main,
    IReadOnlyList<FunctionTree> Functions,
    ProgramStorage Storage,
    IReadOnlyList<SourcePosition> Statements,
    DebugTables DebugTables,
    object[] DataValues,
    bool Debug);

/// <summary>One function's lambda (typed as its storage delegate) and whether it checks the stack on entry.</summary>
internal sealed record FunctionTree(FunctionSymbol Symbol, LambdaExpression Code, bool ChecksStack);
