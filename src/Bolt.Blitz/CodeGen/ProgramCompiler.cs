using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using Ex = System.Linq.Expressions.Expression;

namespace Bolt.Blitz;

/// <summary>Turns a bound program into delegates, once per load. The main program and every function are each one lambda
/// whose variables (Blitz locals and hidden temporaries) are all declared at its top level
/// (docs/reports/expression-tree-spike.md Finding 2) and start as 0, "" or Null on every entry. Functions reach each other
/// through the delegates in the program's storage (<see cref="ProgramStorage"/>), so the order of definition does not
/// matter.</summary>
[RequiresDynamicCode(CompilingHalf.Message)]
[RequiresUnreferencedCode(CompilingHalf.Message)]
static class ProgramCompiler
{
    /// <summary>The finished trees of a bound program, with its storage layout: what <see cref="Compile"/> compiles and
    /// what the printer reads.</summary>
    public static ProgramTrees Trees(BoundProgram bound)
    {
        var main = bound.Program;
        var storage = main.Storage as ProgramStorage
            ?? throw new InvalidOperationException("internal: the program was bound without its storage");

        var body = new List<Expression>(Initialise(main));
        body.AddRange(bound.Main);
        body.Add(MainReturn(main));
        if (main.PauseBlock() is { } pause)
        {
            var end = Ex.Label("end");
            body.AddRange([Ex.Goto(end), pause, Ex.Label(end)]);
        }
        var lambda = Ex.Lambda<Action>(Ex.Block(typeof(void), main.LambdaVariables, body), "blitz_main", []);

        var checkStack = main.RecursionEntries();
        var functions = bound.FunctionCode
            .Select(f =>
            {
                var checks = checkStack.Contains(f.Symbol);
                return new FunctionTree(f.Symbol, FunctionLambda(f, storage, checks), checks);
            })
            .ToList();
        return new ProgramTrees(lambda, functions, storage, main.StatementPositions, DebugTablesOf(main, storage), main.DataValues, main.Debug);
    }

    /// <summary>Compiles the trees of <see cref="Trees"/> to delegates.</summary>
    public static CompiledProgram Compile(BoundProgram bound)
    {
        var trees = Trees(bound);
        var storage = trees.Storage;
        var compiled = trees.Main.Compile();
        var code = new Dictionary<FunctionSymbol, Delegate>(ReferenceEqualityComparer.Instance);
        foreach (var function in trees.Functions)
            code[function.Symbol] = function.Code.Compile();
        var data = trees.DataValues;
        return new CompiledProgram(compiled, trees.Statements, () => storage.NewInstance(code, data), trees.Debug, trees.DebugTables);
    }

    /// <summary>The debugger's tables, read once every scope is built (the same lists each scope's locals array was made
    /// from).</summary>
    static DebugTables DebugTablesOf(Context main, ProgramStorage storage) => new(
        main.Scopes.Select(s => s.Function?.Name ?? "").ToArray(),
        main.Scopes.Select(s => (IReadOnlyList<DebugLocal>)s.DebugLocals.Select(l => l.Local).ToArray()).ToArray(),
        storage.DebugGlobals,
        main.StatementPositions);

    /// <summary>FuncDeclNode::translate: locals start at zero, then the stack check (<see cref="Context.FunctionFrame"/>),
    /// then the statements; Return (and the end of the body) leave through the function's end, which gives the result.
    /// In debug mode the scope's pause block sits between the body and the end.</summary>
    static LambdaExpression FunctionLambda(BoundFunction function, ProgramStorage storage, bool stackCheck)
    {
        var scope = function.Scope;
        var (enter, leave) = scope.FunctionFrame(stackCheck);
        var body = new List<Expression>(Initialise(scope)) { enter };
        body.AddRange(function.Body);
        if (scope.PauseBlock() is { } pause) body.AddRange([Ex.Goto(scope.ReturnLabel), pause]);
        body.Add(leave);
        var delegateType = storage.Function(function.Symbol).Type;
        return Ex.Lambda(delegateType, Ex.Block(leave.Type, scope.LambdaVariables, body), "blitz_" + function.Symbol.Name,
            scope.Parameters);
    }

    /// <summary>Every Blitz local (and a function's result) starts as 0, "" (a Blitz string is never null) or Null; a local
    /// Blitz array as new elements. Hidden temporaries are written before they are read, so they are not set here.</summary>
    static IEnumerable<Expression> Initialise(Context scope) =>
        scope.ZeroedVariables.Select(variable => (Expression)Ex.Assign(variable, scope.InitialValue(variable)));

    /// <summary>The main program's Return, which is also its end (prognode.cpp: Blitz3D calls the main program as a
    /// subroutine and ends its statements with ret, so reaching the end inside a Gosub returns from that Gosub): pop the
    /// innermost Gosub's return site and jump to it; with none pending, leave the lambda.</summary>
    static Expression MainReturn(Context main)
    {
        var sites = main.ReturnSites;
        if (sites.Count == 0) return Ex.Label(main.MainReturn);
        var cases = sites.Select((site, number) => Ex.SwitchCase(Ex.Goto(site), Ex.Constant(number))).ToArray();
        return Ex.Block(typeof(void),
            Ex.Label(main.MainReturn),
            Ex.Switch(Ex.Call(RuntimeMembers.PopReturn), Ex.Empty(), cases));
    }
}
