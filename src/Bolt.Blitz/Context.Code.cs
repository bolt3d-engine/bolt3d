using System.Linq.Expressions;
using Ex = System.Linq.Expressions.Expression;

namespace Bolt.Blitz;

/// <summary>The code-generation side of a scope: statement ids and the debugger's pause and Stop code, the function frame
/// (Return, the result, entry and exit) and the main program's Gosub return sites. Names, scopes and declarations are in
/// Context.cs.</summary>
internal sealed partial class Context
{
    // Function scope only: where Return jumps (the function's _leave) and the variable that holds the result until then
    // (it starts as 0, 0.0, "" or Null, which is the result of falling off the end). The result variable is made on first
    // use: its CLR type (an object type's class) is known only once the program's storage exists, after the scope was made.
    readonly LabelTarget? returnLabel;
    ParameterExpression? resultVariable;

    /// <summary>Where Return jumps: the function's end (function scopes only).</summary>
    internal LabelTarget ReturnLabel => returnLabel ?? throw new InvalidOperationException("internal: not a compiled function scope");

    ParameterExpression? ResultVariable =>
        Function is null ? null : resultVariable ??= Zeroed(Temporary(ClrType(Normalize(Function.ReturnTag))));

    ParameterExpression Zeroed(ParameterExpression variable)
    {
        zeroed.Add(variable);
        return variable;
    }

    /// <summary>ReturnNode in a function (stmtnode.cpp): the value, or 0, 0.0, "" or Null when there is none, converted to
    /// the function's type, then a jump to the function's end.</summary>
    internal Typed FunctionReturn(Typed? value, SourcePosition position)
    {
        if (Function is null || ResultVariable is not { } resultSlot || returnLabel is null)
            throw new InvalidOperationException("internal: Return outside a compiled function scope");
        var result = value is { } v ? Conversions.To(v, Normalize(Function.ReturnTag), position, this).Expression : Initial(resultSlot.Type);
        return Typed.Statement(Ex.Block(typeof(void), Ex.Assign(resultSlot, result), Ex.Goto(returnLabel)));
    }

    // Program scope only: the functions each function's code calls, and those the main program's code calls, in the order
    // first met.
    readonly Dictionary<FunctionSymbol, List<FunctionSymbol>> callees = new(ReferenceEqualityComparer.Instance);
    readonly List<FunctionSymbol> mainCallees = [];

    /// <summary>Records that this scope's code calls <paramref name="callee"/> (the call graph of
    /// <see cref="RecursionEntries"/>).</summary>
    internal void RecordCall(FunctionSymbol callee)
    {
        var list = Function is { } caller
            ? program.callees.TryGetValue(caller, out var known) ? known : program.callees[caller] = []
            : program.mainCallees;
        if (!list.Contains(callee)) list.Add(callee);
    }

    /// <summary>The functions that check the stack on entry: the targets of the back edges of a depth-first walk of the
    /// call graph from the main program (then from any function not reached). Every cycle of calls has at least one back
    /// edge, so unbounded recursion, direct or mutual, always passes a check, and ends in "Stack overflow!" at a Blitz
    /// line; a call chain without a cycle is bounded by the number of functions.</summary>
    internal IReadOnlySet<FunctionSymbol> RecursionEntries()
    {
        var targets = new HashSet<FunctionSymbol>(ReferenceEqualityComparer.Instance);
        var onStack = new HashSet<FunctionSymbol>(ReferenceEqualityComparer.Instance);
        var done = new HashSet<FunctionSymbol>(ReferenceEqualityComparer.Instance);
        IReadOnlyList<FunctionSymbol> Callees(FunctionSymbol f) => program.callees.TryGetValue(f, out var list) ? list : [];
        foreach (var root in program.mainCallees.Concat(program.functions.Values))
        {
            if (done.Contains(root)) continue;
            var stack = new Stack<(FunctionSymbol Function, int Next)>();
            stack.Push((root, 0));
            onStack.Add(root);
            while (stack.Count > 0)
            {
                var (function, next) = stack.Pop();
                var list = Callees(function);
                if (next == list.Count)
                {
                    onStack.Remove(function);
                    done.Add(function);
                    continue;
                }
                stack.Push((function, next + 1));
                var callee = list[next];
                if (onStack.Contains(callee)) targets.Add(callee);
                else if (!done.Contains(callee))
                {
                    onStack.Add(callee);
                    stack.Push((callee, 0));
                }
            }
        }
        return targets;
    }

    /// <summary>The code around a function's body. On entry: the stack check, when <paramref name="stackCheck"/> (only the
    /// functions of <see cref="RecursionEntries"/>). At the end (where Return jumps): the result.
    /// The caller's statement id is not kept here: the caller stores it again after the call where it still matters
    /// (StatementIds.cs). In debug mode the function also enters and leaves the debugger's call stack
    /// (<see cref="DebugState.Enter"/>); after an error it is not left, so the stack still shows where the error was.</summary>
    internal (Ex Enter, Ex Leave) FunctionFrame(bool stackCheck)
    {
        if (ResultVariable is not { } resultSlot || returnLabel is null)
            throw new InvalidOperationException("internal: not a compiled function scope");
        var enter = new List<Ex>();
        if (stackCheck)
            enter.Add(Ex.IfThen(Ex.Not(Ex.Call(ProgramState.HasStackMethod)), Ex.Throw(Ex.Call(ProgramState.StackOverflowMethod))));
        var leave = new List<Ex> { Ex.Label(returnLabel) };
        if (program.debug)
        {
            enter.Add(Ex.Call(DebugState.EnterMethod, Ex.Constant(scopeIndex)));
            leave.Add(Ex.Call(DebugState.LeaveMethod));
        }
        leave.Add(resultSlot);
        return (enter.Count == 0 ? Ex.Empty() : Ex.Block(typeof(void), enter), Ex.Block(resultSlot.Type, leave));
    }

    /// <summary>The value every variable starts with: 0, "" (a Blitz string is never null) or Null.</summary>
    internal static Ex Initial(Type type) => type == typeof(string) ? Ex.Constant("") : Ex.Default(type);

    /// <summary>Builds a statement, preceded by the store of its id into <see cref="ProgramState.Statement"/>, so that a
    /// runtime error inside it is reported at its position, and in debug mode by the pause check
    /// (<see cref="PauseCheck"/>; a Stop statement pauses by itself and has none). A statement without code (a label among
    /// them, or a constant: release mode's Stop) stores nothing. Which calls of the statement store its id again after
    /// they return is decided here, once its code is built (see StatementIds.cs).</summary>
    internal Ex Statement(Deferred statement)
    {
        var id = NewStatementId(statement.Position);
        var frame = new StatementFrame(id);
        var (outerStop, outerFrame) = (stopBuilt, building);
        stopBuilt = false;
        building = frame;
        Ex body;
        bool isStop;
        try
        {
            body = statement.Build(this).Expression;
            isStop = stopBuilt;
        }
        finally
        {
            stopBuilt = outerStop;
            building = outerFrame;
        }
        if ((body is DefaultExpression && body.Type == typeof(void)) || body is LabelExpression or ConstantExpression) return body;
        var fails = Resolve(frame, body);
        var code = new List<Ex>();
        if (program.debug || fails) code.Add(StoreStatement(id, check: !isStop)); // release mode: only where an error can happen
        if (frame.SetsVariable) code.Add(Ex.Assign(statementVariable!, Ex.Constant(id)));
        code.Add(body);
        var built = Ex.Block(typeof(void), code);
        builtStatements.Add(built);
        return built;
    }

    // Set while a statement is built when it contains a Stop.
    bool stopBuilt;

    Ex StoreStatement(int id, bool check = true)
    {
        var store = Ex.Assign(Ex.Field(null, ProgramState.StatementField), Ex.Constant(id));
        return program.debug && check ? Ex.Block(typeof(void), store, PauseCheck()) : store;
    }

    // Per scope, debug mode: where each pause check resumes, by number, the variable holding the number of the check that
    // jumped to the pause block, and the pause block's label.
    readonly List<LabelTarget> resumeSites = [];
    ParameterExpression? resumeVariable;
    readonly LabelTarget pauseLabel = Ex.Label("pause");

    /// <summary>Debug mode's check after each statement id store: a volatile read through a helper
    /// (<see cref="DebugState.PauseRequested"/>); only when a pause is requested does it jump to the scope's one pause
    /// block (<see cref="PauseBlock"/>), noting where to resume. The check itself is small and has no locals array, so code
    /// size grows with the statements only, not with statements times locals.</summary>
    Ex PauseCheck()
    {
        var number = resumeSites.Count;
        var site = Ex.Label("resume" + number);
        resumeSites.Add(site);
        resumeVariable ??= Temporary(typeof(int));
        return Ex.Block(typeof(void),
            Ex.IfThen(Ex.Call(DebugState.PauseRequestedMethod), Ex.Block(typeof(void), Ex.Assign(resumeVariable, Ex.Constant(number)), Ex.Goto(pauseLabel))),
            Ex.Label(site));
    }

    /// <summary>The scope's pause block, placed where control never falls into it, or null when the scope has no pause
    /// check (release mode). It asks <see cref="DebugState.Pausing"/> whether to stop here; if so it boxes the scope's
    /// locals once and calls the debugger; then it jumps back to the check it came from (as the main program's Return
    /// jumps to a Gosub's return site).</summary>
    internal Ex? PauseBlock()
    {
        if (resumeVariable is null) return null;
        var cases = resumeSites.Select((site, number) => Ex.SwitchCase(Ex.Goto(site), Ex.Constant(number))).ToArray();
        return Ex.Block(typeof(void),
            Ex.Label(pauseLabel),
            Ex.IfThen(Ex.Call(DebugState.PausingMethod), PauseCall()),
            Ex.Switch(resumeVariable, Ex.Empty(), cases));
    }

    Ex PauseCall() => Ex.Call(DebugState.PauseMethod, new LocalsSnapshot(this), Ex.Constant(scopeIndex));

    /// <summary>The Stop command (bbStop: the debugger stops at the Stop statement itself). In debug mode it pauses when a
    /// debugger is set; in release mode it is nothing. Its value, as a command's without result, is 0.</summary>
    internal Typed Stop()
    {
        stopBuilt = true;
        Ex code = program.debug
            ? Ex.Block(typeof(int), Ex.IfThen(Ex.Call(DebugState.StoppingMethod), PauseCall()), Ex.Constant(0))
            : Ex.Constant(0);
        return new Typed(code, TypeTag.Int) { Need = 1, Effects = program.debug };
    }

    /// <summary>The parameters and locals of this scope, in declaration order (hidden temporaries are not among them),
    /// with the variable that holds each: what the debugger shows, and the order of its locals array. Complete only once
    /// every statement of the scope is built.</summary>
    internal IReadOnlyList<(DebugLocal Local, ParameterExpression Slot)> DebugLocals =>
        declared.Where(v => v.Scope is VarScope.Local or VarScope.Parameter && slots.ContainsKey(v))
            .Select(v => (new DebugLocal(v.Name, v.Tag), slots[v])).ToList();

    /// <summary>Every compiled scope by its index (the main program first); a scope's name is its function's ("" for the
    /// main program).</summary>
    internal IReadOnlyList<Context> Scopes => program.scopes;

    /// <summary>The array of this scope's parameter and local values, boxed, in the order of <see cref="DebugLocals"/>.
    /// Its variables are known only when the whole scope is built, so the node is reduced when the lambda is compiled.</summary>
    sealed class LocalsSnapshot(Context scope) : Ex
    {
        public override ExpressionType NodeType => ExpressionType.Extension;
        public override Type Type => typeof(object[]);
        public override bool CanReduce => true;

        public override Ex Reduce() =>
            NewArrayInit(typeof(object), scope.DebugLocals.Select(l => (Ex)Convert(l.Slot, typeof(object))));
    }

    /// <summary>The store of a new statement id for <paramref name="position"/>: a loop puts it where its own code runs
    /// again after its body (before Wend's condition, Until's condition, Next's step and limit, and at Forever), so that a
    /// runtime error there reports that line, as Blitz3D's debug() calls at wendPos, untilPos and nextPos do
    /// (stmtnode.cpp). In debug mode the pause check follows, so stepping stops there too and a request reaches even
    /// a loop with an empty body.</summary>
    internal Ex StatementAt(SourcePosition position)
    {
        var store = new IdStore(NewStatementId(position), program.debug ? PauseCheck() : null);
        building?.BackEdges.Add(store);
        return store;
    }

    /// <summary>The position of each statement, by id.</summary>
    internal IReadOnlyList<SourcePosition> StatementPositions => program.statementPositions;

    // Program scope only: the return site after each Gosub, by number, and the main program's Return.
    readonly List<LabelTarget> returnSites = [];
    readonly LabelTarget mainReturn = Ex.Label("return");

    /// <summary>A Gosub to <paramref name="target"/> (main program only): it pushes the number of a new return site, jumps,
    /// and marks the return site right after the jump.</summary>
    internal Ex Gosub(LabelTarget target)
    {
        var number = program.returnSites.Count;
        var site = Ex.Label("gosub" + number);
        program.returnSites.Add(site);
        return Ex.Block(typeof(void), Ex.Call(ProgramState.PushReturnMethod, Ex.Constant(number)), Ex.Goto(target), Ex.Label(site));
    }

    /// <summary>The main program's Return: the label of the code that pops the innermost Gosub and jumps to its return
    /// site, or leaves the main program when none is pending. The end of the main program is the same Return.</summary>
    internal LabelTarget MainReturn => program.mainReturn;

    /// <summary>The return sites of the main program's Gosubs, by number.</summary>
    internal IReadOnlyList<LabelTarget> ReturnSites => program.returnSites;
}
