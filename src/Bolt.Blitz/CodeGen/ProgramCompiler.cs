using System.Linq.Expressions;
using Ex = System.Linq.Expressions.Expression;

namespace Bolt.Blitz;

/// <summary>A compiled program: the main program as a delegate, and the position of each statement id it stores.</summary>
sealed record CompiledProgram(Action Main, IReadOnlyList<SourcePosition> Statements);

/// <summary>Turns a bound program into delegates. The main program is one lambda whose variables (Blitz locals and hidden
/// temporaries) are all declared at its top level (docs/reports/expression-tree-spike.md Finding 2). Functions, globals and
/// the other program-wide state come in later tasks, through <see cref="IStorage"/>.</summary>
static class ProgramCompiler
{
    public static CompiledProgram Compile(BoundProgram bound)
    {
        var main = bound.Program;
        if (main.FirstNotImplemented is { } missing)
            throw new BlitzCompileException("not implemented yet: " + missing.Construct, missing.Position);

        var body = new List<Expression>();
        // Every variable starts as 0, "" (a Blitz string is never null) or Null.
        foreach (var variable in main.LambdaVariables)
            body.Add(Ex.Assign(variable, Initial(variable.Type)));
        body.AddRange(bound.Main);
        body.Add(MainReturn(main));

        var lambda = Ex.Lambda<Action>(Ex.Block(typeof(void), main.LambdaVariables, body), "blitz_main", []);
        return new CompiledProgram(lambda.Compile(), main.StatementPositions);
    }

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
            Ex.Switch(Ex.Call(ProgramState.PopReturnMethod), Ex.Empty(), cases));
    }

    static Expression Initial(Type type) => type == typeof(string) ? Ex.Constant("") : Ex.Default(type);
}
