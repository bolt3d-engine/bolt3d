using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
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

    // ----- stack checks -----
    //
    // A check is RuntimeHelpers.TryEnsureSufficientExecutionStack, which is true while at least the runtime's minimum
    // execution stack is left: 128 KB on 64-bit (MIN_EXECUTION_STACK_SIZE). Verified on this machine (.NET 10.0.6, x64,
    // Windows): a recursion calling it on threads of 256 KB, 1 MB and 4 MB stack first got false with 129-130 KB left.
    // Only the stack used between two checks has to fit: from a check (or the start of the main program) to the next
    // check, the frames of the functions called in between, including the next checked function's own frame (its
    // prologue runs before its check). That sum is kept under StackBudget (64 KB), leaving the other half of the reserve
    // to commands, the host and the debugger called from the deepest frame.
    //
    // Assumption about frame size: a compiled lambda's frame is at most FrameBase + PerVariable x (its locals, parameters
    // and hidden temporaries) + PerNode x (the expression nodes of its code). Measured on .NET 10.0.6 x64, Windows, by
    // recursing 100 deep into a Blitz function whose locals stay live and reading the stack address at each level
    // (bytes per frame, optimised / compiled without optimisation with DOTNET_JITMinOpts=1, as the JIT does for very
    // large methods): no locals 64 / 64; 10 string locals 160 / 288; 100 string locals 880 / 2,448; 100 int or float
    // locals 496-592 / 2,048; 600 int or float locals 3,904 / 12,048 (6.5 / 20 bytes per local); 100 statements of the
    // form t = G(H(n), H(n), H(n) + G(1, 2, n)) 1,648 / 7,648 (about 4 / 3 bytes per expression node). FrameBase 1 KB,
    // PerVariable 32 and PerNode 8 exceed every one of these by a factor of 4 or more.
    // The main program's own frame is not bounded: Run is assumed to start with its frame and the reserve free.
    const int StackBudget = 64 * 1024;
    const int FrameBase = 1024;
    const int PerVariable = 32;
    const int PerNode = 8;

    // Per scope: the expression nodes of its statements' code (an input of FrameBound).
    int codeNodes;

    /// <summary>The assumed upper bound of this scope's lambda frame, in bytes.
    /// Besides the statements' own nodes it counts, per statement, its id store and pause check, and the scope's pause
    /// block (a switch case per pause check and the boxed locals).</summary>
    internal int FrameBound() => FrameBase + PerVariable * (lambdaVariables.Count + parameters.Count)
        + PerNode * (codeNodes + StatementOverhead * statementsBuilt + 4 * resumeSites.Count + 3 * lambdaVariables.Count);

    // Per statement: the nodes of its id store, its pause check and its call sites' restores, which are added after the
    // count or reduced later (an upper bound).
    const int StatementOverhead = 12;
    int statementsBuilt;

    // Program scope only, made once all code is built: the stack each checked function checks for, and the main program's.
    Dictionary<FunctionSymbol, int>? stackNeeds;
    int mainStackNeed;

    /// <summary>The functions that check the stack on entry. First the targets of the back edges of a depth-first walk of
    /// the call graph from the main program (then from any function not reached): every cycle of calls has a back edge,
    /// so unbounded recursion, direct or mutual, always passes a check and ends in "Stack overflow!" at a Blitz line. Then,
    /// walking the rest of the graph (acyclic once checked functions end each path) from the leaves up, every function
    /// whose unchecked call paths would need more than <see cref="StackBudget"/> bytes (frames by
    /// <see cref="FrameBound"/>) checks too. Small leaf-like functions stay free of checks.</summary>
    internal IReadOnlySet<FunctionSymbol> RecursionEntries() => StackChecks().Checked;

    (HashSet<FunctionSymbol> Checked, Dictionary<FunctionSymbol, int> Needs) StackChecks()
    {
        var targets = new HashSet<FunctionSymbol>(ReferenceEqualityComparer.Instance);
        var onStack = new HashSet<FunctionSymbol>(ReferenceEqualityComparer.Instance);
        var done = new HashSet<FunctionSymbol>(ReferenceEqualityComparer.Instance);
        IReadOnlyList<FunctionSymbol> Callees(FunctionSymbol f) => program.callees.TryGetValue(f, out var list) ? list : [];
        var roots = program.mainCallees.Concat(program.functions.Values).ToList();
        foreach (var root in roots)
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

        // Frame bounds, then the stack each unchecked function's paths need (its frame and the deepest path below it, to
        // and including the next checked function's frame), computed after its callees (post-order); a function whose
        // need exceeds the budget becomes checked. Checked functions end every path, so this part of the graph is acyclic.
        var bound = new Dictionary<FunctionSymbol, int>(ReferenceEqualityComparer.Instance);
        foreach (var scope in program.scopes)
            if (scope.Function is { } f) bound[f] = scope.FrameBound();
        int Bound(FunctionSymbol f) => bound.TryGetValue(f, out var b) ? b : FrameBase;
        var below = new Dictionary<FunctionSymbol, int>(ReferenceEqualityComparer.Instance);
        int Contribution(FunctionSymbol c) => targets.Contains(c) ? Bound(c) : below[c];
        int Deepest(FunctionSymbol f) => Callees(f).Select(Contribution).DefaultIfEmpty(0).Max();
        var visited = new HashSet<FunctionSymbol>(ReferenceEqualityComparer.Instance);
        foreach (var root in roots)
        {
            if (targets.Contains(root) || !visited.Add(root)) continue;
            var stack = new Stack<(FunctionSymbol Function, int Next)>();
            stack.Push((root, 0));
            while (stack.Count > 0)
            {
                var (function, next) = stack.Pop();
                var list = Callees(function);
                if (next < list.Count)
                {
                    stack.Push((function, next + 1));
                    var callee = list[next];
                    if (!targets.Contains(callee) && visited.Add(callee)) stack.Push((callee, 0));
                    continue;
                }
                var need = Bound(function) + Deepest(function);
                if (need > StackBudget) targets.Add(function);
                else below[function] = need;
            }
        }
        var needs = new Dictionary<FunctionSymbol, int>(ReferenceEqualityComparer.Instance);
        foreach (var f in targets) needs[f] = Deepest(f);
        program.mainStackNeed = program.mainCallees.Select(Contribution).DefaultIfEmpty(0).Max();
        program.stackNeeds = needs;
        return (targets, needs);
    }

    /// <summary>The check of <paramref name="need"/> bytes of stack (beyond the half of the reserve kept for commands and
    /// the host), throwing Blitz's "Stack overflow!" when it is not there.</summary>
    static Ex StackCheck(int need)
    {
        Ex has = need <= StackBudget
            ? Ex.Call(ProgramState.HasStackMethod)
            : Ex.Call(HasStackForMethod, Ex.Constant(need));
        return Ex.IfThen(Ex.Not(has), Ex.Throw(Ex.Call(ProgramState.StackOverflowMethod)));
    }

    static readonly MethodInfo HasStackForMethod =
        typeof(Context).GetMethod(nameof(HasStackFor), BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("Context.HasStackFor not found");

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

    /// <summary>The main program's own check, at the start of its first statement: decided once every scope is built
    /// (reduced when the main program is compiled).</summary>
    sealed class MainStackCheck(Context program) : Ex
    {
        Ex? reduced;
        public override ExpressionType NodeType => ExpressionType.Extension;
        public override Type Type => typeof(void);
        public override bool CanReduce => true;

        public override Ex Reduce()
        {
            if (reduced is not null) return reduced;
            if (program.stackNeeds is null) program.StackChecks();
            return reduced = StackCheck(program.mainStackNeed);
        }
    }

    // Program scope only: whether the main program's first statement (which holds its stack check) was built.
    bool mainCheckPlaced;

    /// <summary>The code around a function's body. On entry: the stack check, when <paramref name="stackCheck"/> (only the
    /// functions of <see cref="RecursionEntries"/>), for what its paths to the next checks need. At the end (where Return
    /// jumps): the result.
    /// The caller's statement id is not kept here: the caller stores it again after the call where it still matters
    /// (StatementIds.cs). In debug mode the function also enters and leaves the debugger's call stack
    /// (<see cref="DebugState.Enter"/>); after an error it is not left, so the stack still shows where the error was.</summary>
    internal (Ex Enter, Ex Leave) FunctionFrame(bool stackCheck)
    {
        if (ResultVariable is not { } resultSlot || returnLabel is null || Function is null)
            throw new InvalidOperationException("internal: not a compiled function scope");
        var enter = new List<Ex>();
        if (stackCheck)
        {
            if (program.stackNeeds is null) program.StackChecks();
            enter.Add(StackCheck(program.stackNeeds!.GetValueOrDefault(Function)));
        }
        var leave = new List<Ex> { Ex.Label(returnLabel) };
        if (program.debug)
        {
            enter.Add(Ex.Call(DebugState.EnterMethod, Ex.Constant(scopeIndex)));
            leave.Add(Ex.Call(DebugState.LeaveMethod));
        }
        leave.Add(resultSlot);
        return (enter.Count == 0 ? Ex.Empty() : Ex.Block(typeof(void), enter), Ex.Block(resultSlot.Type, leave));
    }

    /// <summary>Counts the expression nodes of a statement's own code (nested statements count themselves), as an upper
    /// bound: a call site counts its call and arguments (its restore is in StatementOverhead), a back-edge id store and the
    /// main program's check count what they can reduce to, and any other extension node counts what it reduces to. Call
    /// sites and id stores are not reduced here: what they reduce to is decided after the statement is built.</summary>
    sealed class NodeCounter(HashSet<Ex> nested, int locals) : ExpressionVisitor
    {
        public int Count { get; private set; }

        public override Ex? Visit(Ex? node)
        {
            if (node is null || nested.Contains(node)) return node;
            Count++;
            switch (node)
            {
                case CallSite site:
                    Visit(site.Invocation);
                    return node;
                case IdStore:
                    Count += StatementOverhead; // its store, the variable's store and the pause check
                    return node;
                case MainStackCheck:
                    Count += 8;
                    return node;
                case LocalsSnapshot:
                    Count += 3 * locals; // a boxing conversion and an element per local
                    return node;
                case { NodeType: ExpressionType.Extension, CanReduce: true }:
                    Visit(node.Reduce());
                    return node;
                default:
                    return base.Visit(node);
            }
        }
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
        var holdsMainCheck = !IsFunctionScope && program == this && !mainCheckPlaced;
        mainCheckPlaced = true;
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
        if (holdsMainCheck) body = Ex.Block(typeof(void), new MainStackCheck(this), body);
        if ((body is DefaultExpression && body.Type == typeof(void)) || body is LabelExpression or ConstantExpression) return body;
        var counter = new NodeCounter(builtStatements, lambdaVariables.Count + parameters.Count);
        counter.Visit(body);
        codeNodes += counter.Count + 4 * frame.Calls.Count; // a call's restore of the statement id adds a few nodes
        statementsBuilt++;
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
