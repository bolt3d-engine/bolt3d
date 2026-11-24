using System.Linq.Expressions;
using Ex = System.Linq.Expressions.Expression;

namespace Bolt.Blitz;

/// <summary>Resolves names and gives builders what code generation needs. The program scope owns globals, constants,
/// functions, arrays and types; function scopes are children of it. Each scope (the main program, each function) owns the
/// variables of its compiled lambda: its locals, parameters and hidden temporaries, all declared at lambda level.</summary>
public sealed class Context
{
    static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    readonly Context program;
    readonly CommandTable commands;

    // Per scope: the lambda-level variables, and which of them holds each local or parameter.
    readonly Dictionary<VarSymbol, ParameterExpression> slots = new(ReferenceEqualityComparer.Instance);
    readonly List<ParameterExpression> lambdaVariables = [];
    readonly List<ParameterExpression> parameters = [];

    // Program scope only.
    readonly CommandRegistry? implementations;
    readonly bool debug = true;
    readonly List<object> dataValues = [];
    IStorage storage = new PendingStorage();
    readonly Dictionary<string, VarSymbol> registeredGlobals = new(Names);
    readonly Dictionary<string, object> constantValues = new(Names);
    readonly List<SourcePosition> statementPositions = [];
    readonly HashSet<string> commandsMissing = new(Names);
    (string Construct, SourcePosition Position)? notImplemented;

    // Per scope. In the program scope this also holds globals and constants, in declaration order.
    readonly Dictionary<string, VarSymbol> scopeVariables = new(Names);
    readonly List<VarSymbol> declared = [];
    readonly Dictionary<string, LabelSymbol> labels = new(Names);

    // Program scope only (function scopes use program's).
    readonly Dictionary<string, VarSymbol> globals = new(Names);
    readonly Dictionary<string, VarSymbol> constants = new(Names);
    readonly Dictionary<string, FunctionSymbol> functions = new(Names);
    readonly Dictionary<string, ArraySymbol> arrays = new(Names);         // registered: every array Dim'd in the main program
    readonly Dictionary<string, ArraySymbol> declaredArrays = new(Names); // visible: from its first Dim built in the main program on
    readonly Dictionary<string, TypeSymbol> types = new(Names);
    readonly HashSet<string> commandsUsed = new(Names);

    public Context(CommandTable commands) : this(commands, null) { }

    /// <param name="implementations">The commands that have an implementation; a command only in
    /// <paramref name="commands"/> compiles to a call that fails at run time.</param>
    /// <param name="debug">Whether the program is compiled with Blitz3D's debug-mode checks (each array subscript checked).</param>
    internal Context(CommandTable commands, CommandRegistry? implementations, bool debug = true)
    {
        this.commands = commands;
        this.implementations = implementations;
        this.debug = debug;
        program = this;
        scopes.Add(this);
    }

    // Program scope only: every compiled scope (the main program first), by its index in the debugger's tables.
    readonly List<Context> scopes = [];

    // This scope's index in the program's scopes (0: the main program).
    readonly int scopeIndex;

    /// <summary>Whether the program is compiled with Blitz3D's debug-mode checks, which also change the order of
    /// evaluation around array elements (<see cref="EvaluationOrder.Subscripts"/>).</summary>
    internal bool Debug => program.debug;

    Context(Context program, FunctionSymbol? function)
    {
        this.program = program;
        commands = program.commands;
        IsFunctionScope = true;
        Function = function;
        scopeIndex = program.scopes.Count;
        program.scopes.Add(this);
        if (function is null) return;
        returnLabel = Ex.Label("leave");
        callerStatement = Temporary(typeof(int));
    }

    // Function scope only: where Return jumps (the function's _leave), the variable that holds the result until then
    // (it starts as 0, 0.0, "" or Null like every lambda variable, which is the result of falling off the end), and the
    // caller's statement id, restored on the way out. The result variable is made on first use: its CLR type (an
    // object type's class) is known only once the program's storage exists, after the scope was made.
    readonly LabelTarget? returnLabel;
    ParameterExpression? resultVariable;
    readonly ParameterExpression? callerStatement;

    ParameterExpression? ResultVariable =>
        Function is null ? null : resultVariable ??= Zeroed(Temporary(ClrType(Normalize(Function.ReturnTag))));

    ParameterExpression Zeroed(ParameterExpression variable)
    {
        zeroed.Add(variable);
        return variable;
    }

    /// <summary>The function this scope compiles (null for the main program, or for a scope made without one).</summary>
    internal FunctionSymbol? Function { get; }

    Context(Context program, string constantError)
    {
        this.program = program;
        commands = program.commands;
        this.constantError = constantError;
    }

    // Set in a context that builds a constant expression: names must be declared constants, and calls are not allowed.
    readonly string? constantError;

    /// <summary>A context for an expression that must be constant (a Const value, parameter default or Data value): a name that
    /// is not an already declared constant, or a call, is the compile error <paramref name="error"/> at that name; no variable
    /// is ever created.</summary>
    public Context ForConstantExpression(string error) => new(program, error);

    public bool IsFunctionScope { get; }

    // The break labels of the loops whose bodies are being built, innermost on top.
    readonly Stack<LabelTarget> breaks = new();

    /// <summary>True while a loop body (While, Repeat, For, For Each) of this scope is being built: Exit is allowed there.</summary>
    public bool InLoop => breaks.Count > 0;

    /// <summary>Starts building a loop body; returns the loop's break label, which the loop places after its end and
    /// Exit jumps to (stmtnode.cpp sem_brk).</summary>
    public LabelTarget EnterLoop()
    {
        var label = Ex.Label("break");
        breaks.Push(label);
        return label;
    }

    public void LeaveLoop() => breaks.Pop();

    /// <summary>The break label of the innermost loop being built (only while <see cref="InLoop"/>).</summary>
    internal LabelTarget Break => breaks.Peek();

    public Context CreateFunctionScope() => new(program, (FunctionSymbol?)null);

    /// <summary>The scope of a function whose code is compiled: its Return gets a result variable and a leave label.</summary>
    internal Context CreateFunctionScope(FunctionSymbol function) => new(program, function);

    public IReadOnlyCollection<VarSymbol> Variables => declared;

    public IReadOnlyCollection<string> CommandsUsed => program.commandsUsed;

    /// <summary>An untagged declaration is an int.</summary>
    internal static TypeTag Normalize(TypeTag tag) => tag.Kind == BlitzKind.Unspecified ? TypeTag.Int : tag;

    /// <summary>The CLR type that holds a value of the tag in this program (an object type: its emitted class; Null:
    /// the objects' base class; a Blitz array: an array of its element type).</summary>
    internal Type ClrType(TypeTag tag) => ClrType(tag, program.storage);

    /// <summary>The CLR type that holds a value of the tag, with the classes of <paramref name="storage"/>.</summary>
    internal static Type ClrType(TypeTag tag, IStorage storage) => tag.Kind switch
    {
        BlitzKind.Float => typeof(float),
        BlitzKind.String => typeof(string),
        BlitzKind.Object => tag.TypeName is { } name ? storage.ObjectClass(name) : typeof(BlitzObject),
        BlitzKind.Vector => ClrType(tag.Vector!.Element, storage).MakeArrayType(),
        _ => typeof(int),
    };

    VarSymbol? Find(string name)
    {
        if (scopeVariables.TryGetValue(name, out var v)) return v;
        if (program.globals.TryGetValue(name, out v)) return v;
        if (program.constants.TryGetValue(name, out v)) return v;
        return null;
    }

    bool InScope(string name) =>
        scopeVariables.ContainsKey(name)
        || (!IsFunctionScope && (globals.ContainsKey(name) || constants.ContainsKey(name) || declaredArrays.ContainsKey(name)));

    public VarSymbol Variable(string name, TypeTag tag, SourcePosition position)
    {
        var existing = constantError is null ? Find(name)
            : program.constants.GetValueOrDefault(name) ?? throw new BlitzCompileException(constantError, position);
        // IdentVarNode::semant: an array is found like a global, and is no variable.
        if (existing is null && program.declaredArrays.ContainsKey(name))
            throw new BlitzCompileException($"Identifier '{name.ToLowerInvariant()}' may not be used like this", position);
        if (existing is null)
            return DeclareLocal(name, tag, position);
        if (tag.Kind != BlitzKind.Unspecified && tag != existing.Tag)
            throw new BlitzCompileException("Variable type mismatch", position);
        return existing;
    }

    public VarSymbol DeclareLocal(string name, TypeTag tag, SourcePosition position, VarScope scope = VarScope.Local)
    {
        CheckTag(tag, position);
        if (InScope(name))
            throw new BlitzCompileException("Duplicate variable name", position);
        var symbol = Create(name, tag, scope);
        scopeVariables[symbol.Name] = symbol;
        declared.Add(symbol);
        // A parameter is a parameter of the function's lambda; any other local is a variable at its top level.
        if (scope == VarScope.Parameter)
        {
            var parameter = Ex.Parameter(ClrType(symbol.Tag), symbol.Name);
            slots[symbol] = parameter;
            parameters.Add(parameter);
            return symbol;
        }
        var slot = Ex.Variable(ClrType(symbol.Tag), symbol.Name);
        slots[symbol] = slot;
        lambdaVariables.Add(slot);
        zeroed.Add(slot);
        if (symbol.Tag.Vector is { } vector) vectorLocals[slot] = vector;
        return symbol;
    }

    // Per scope: the local Blitz arrays, which are made when the scope's lambda starts.
    readonly Dictionary<ParameterExpression, BlitzVector> vectorLocals = new(ReferenceEqualityComparer.Instance);

    /// <summary>What a variable of this scope's lambda holds when the lambda starts: 0, "" or Null, or for a local Blitz
    /// array new elements (Blitz3D allocates them on entry to the function, so a Local in a loop is not cleared again).</summary>
    internal Ex InitialValue(ParameterExpression variable) =>
        vectorLocals.TryGetValue(variable, out var vector) ? NewVector(vector) : Initial(variable.Type);

    /// <summary>The elements of a new Blitz array (basic.cpp _bbVecAlloc): all 0, 0.0, "" or Null.</summary>
    Ex NewVector(BlitzVector vector) =>
        Ex.Call(BlitzArrays.NewMethod(ClrType(vector.Element)), Ex.Constant(vector.Length));

    /// <summary>The type of a Blitz array of <paramref name="element"/> declared with <paramref name="size"/> (declnode.cpp
    /// VectorDeclNode::proto): the size must be a constant, not negative; the array has size + 1 elements.</summary>
    internal TypeTag VectorType(TypeTag element, Deferred size, SourcePosition position)
    {
        CheckTag(element, position);
        const string notConstant = "Blitz array sizes must be constant";
        var value = Conversions.To(size.Build(ForConstantExpression(notConstant)), TypeTag.Int, position, this);
        if (value.Expression is not ConstantExpression { Value: int n }) throw new BlitzCompileException(notConstant, position);
        if (n < 0) throw new BlitzCompileException("Blitz array sizes must not be negative", position);
        return TypeTag.VectorOf(Normalize(element), n + 1);
    }

    /// <summary>Declares a global, visible from here on in the main program (Blitz3D semants the main program in order: a
    /// name used before its Global line is a local, and the Global line is then a duplicate) and in every function
    /// (functions are semanted after the main program). A global registered beforehand (<see cref="RegisterGlobal"/>) keeps
    /// its symbol, so code reaches the storage made for it.</summary>
    public VarSymbol DeclareGlobal(string name, TypeTag tag, SourcePosition position) =>
        DeclareShared(name, tag, VarScope.Global, program.globals, position);

    /// <summary>Registers a Global declaration before anything is built, so that the program's storage can hold it. The
    /// first registration of a name wins (a second Global of that name is reported when it is built). Name lookup does not
    /// see it until <see cref="DeclareGlobal"/>.</summary>
    internal void RegisterGlobal(string name, TypeTag tag, SourcePosition position)
    {
        CheckTag(tag, position);
        var symbol = Create(name, tag, VarScope.Global);
        program.registeredGlobals.TryAdd(symbol.Name, symbol);
    }

    /// <summary>The globals registered for storage.</summary>
    internal IReadOnlyCollection<VarSymbol> RegisteredGlobals => program.registeredGlobals.Values;

    /// <summary>The functions declared in the program.</summary>
    internal IReadOnlyCollection<FunctionSymbol> Functions => program.functions.Values;

    /// <summary>Sets the program's storage: after declarations are registered, before anything is built.</summary>
    internal void UseStorage(IStorage programStorage) => program.storage = programStorage;

    internal IStorage Storage => program.storage;

    public VarSymbol DeclareConstant(string name, TypeTag tag, SourcePosition position) =>
        DeclareShared(name, tag, VarScope.Constant, program.constants, position);

    /// <summary>Declares a constant with its folded value (an int, float or string of the constant's type).</summary>
    internal VarSymbol DeclareConstant(string name, TypeTag tag, object value, SourcePosition position)
    {
        var symbol = DeclareConstant(name, tag, position);
        program.constantValues[symbol.Name] = value;
        return symbol;
    }

    VarSymbol DeclareShared(string name, TypeTag tag, VarScope scope, Dictionary<string, VarSymbol> table, SourcePosition position)
    {
        CheckTag(tag, position);
        if (program.InScope(name))
            throw new BlitzCompileException("Duplicate variable name", position);
        var symbol = Create(name, tag, scope);
        if (scope == VarScope.Global && program.registeredGlobals.TryGetValue(symbol.Name, out var registered) && registered == symbol)
            symbol = registered;
        table[symbol.Name] = symbol;
        program.declared.Add(symbol);
        return symbol;
    }

    static VarSymbol Create(string name, TypeTag tag, VarScope scope) => new(name.ToLowerInvariant(), Normalize(tag), scope);

    // ----- code generation -----

    /// <summary>The expression that reads (and, unless it is a constant, writes) the variable: a lambda-level variable of
    /// this scope for a local or parameter, the program's storage for a global, the folded value for a constant.</summary>
    internal Ex Access(VarSymbol variable) => variable.Scope switch
    {
        VarScope.Local or VarScope.Parameter => slots.TryGetValue(variable, out var slot)
            ? slot
            : throw new InvalidOperationException($"'{variable.Name}' is not a variable of this scope"),
        VarScope.Global => program.storage.Global(variable),
        _ => program.constantValues.TryGetValue(variable.Name, out var value)
            ? Ex.Constant(value, BlitzType.ClrType(variable.Tag))
            : throw new InvalidOperationException($"constant '{variable.Name}' has no value"),
    };

    /// <summary>The variable as a typed expression.</summary>
    internal Typed Read(VarSymbol variable) => new(Access(variable), variable.Tag);

    /// <summary>A hidden temporary: a new variable at the level of this scope's lambda (never in an inner block; see
    /// docs/reports/expression-tree-spike.md Finding 2).</summary>
    internal ParameterExpression Temporary(Type type)
    {
        var temporary = Ex.Variable(type, "$t" + lambdaVariables.Count);
        lambdaVariables.Add(temporary);
        return temporary;
    }

    /// <summary>Every variable of this scope's lambda except its parameters: locals and temporaries, in the order made.</summary>
    internal IReadOnlyList<ParameterExpression> LambdaVariables => lambdaVariables;

    // Per scope: the variables whose value is read before the code writes it, so the lambda sets them on entry: the Blitz
    // locals and a function's result. A hidden temporary is always written before it is read.
    readonly List<ParameterExpression> zeroed = [];

    /// <summary>The variables the lambda sets to their <see cref="InitialValue"/> on entry: its Blitz locals (not its
    /// parameters) and a function's result variable.</summary>
    internal IReadOnlyList<ParameterExpression> ZeroedVariables => zeroed;

    /// <summary>The parameters of this scope's lambda, in order.</summary>
    internal IReadOnlyList<ParameterExpression> Parameters => parameters;

    /// <summary>ReturnNode in a function (stmtnode.cpp): the value, or 0, 0.0, "" or Null when there is none, converted to
    /// the function's type, then a jump to the function's end.</summary>
    internal Typed FunctionReturn(Typed? value, SourcePosition position)
    {
        if (Function is null || ResultVariable is not { } resultSlot || returnLabel is null)
            throw new InvalidOperationException("internal: Return outside a compiled function scope");
        var result = value is { } v ? Conversions.To(v, Normalize(Function.ReturnTag), position, this).Expression : Initial(resultSlot.Type);
        return Typed.Statement(Ex.Block(typeof(void), Ex.Assign(resultSlot, result), Ex.Goto(returnLabel)));
    }

    /// <summary>The code around a function's body. On entry: the stack check, and the save of the caller's statement id.
    /// At the end (where Return jumps): the caller's statement id is restored, so that an error later in the caller's
    /// statement is reported there, and the result is the value. After an error nothing is restored, and the innermost
    /// statement is the one reported. In debug mode the function also enters and leaves the debugger's call stack
    /// (<see cref="DebugState.Enter"/>); after an error it is not left, so the stack still shows where the error was.</summary>
    internal (Ex Enter, Ex Leave) FunctionFrame()
    {
        if (ResultVariable is not { } resultSlot || returnLabel is null || callerStatement is null)
            throw new InvalidOperationException("internal: not a compiled function scope");
        var statement = Ex.Field(null, ProgramState.StatementField);
        var enter = new List<Ex>
        {
            Ex.IfThen(Ex.Not(Ex.Call(ProgramState.HasStackMethod)), Ex.Throw(Ex.Call(ProgramState.StackOverflowMethod))),
            Ex.Assign(callerStatement, statement),
        };
        var leave = new List<Ex> { Ex.Label(returnLabel) };
        if (program.debug)
        {
            enter.Add(Ex.Call(DebugState.EnterMethod, Ex.Constant(scopeIndex)));
            leave.Add(Ex.Call(DebugState.LeaveMethod));
        }
        leave.Add(Ex.Assign(statement, callerStatement));
        leave.Add(resultSlot);
        return (Ex.Block(typeof(void), enter), Ex.Block(resultSlot.Type, leave));
    }

    /// <summary>The value every variable starts with: 0, "" (a Blitz string is never null) or Null.</summary>
    internal static Ex Initial(Type type) => type == typeof(string) ? Ex.Constant("") : Ex.Default(type);

    /// <summary>Builds a statement, preceded by the store of its id into <see cref="ProgramState.Statement"/>, so that a
    /// runtime error inside it is reported at its position, and in debug mode by the pause check
    /// (<see cref="PauseCheck"/>; a Stop statement pauses by itself and has none). A statement without code (a label among
    /// them, or a constant: release mode's Stop) stores nothing.</summary>
    internal Ex Statement(Deferred statement)
    {
        var id = program.statementPositions.Count;
        program.statementPositions.Add(statement.Position);
        var outerStop = stopBuilt;
        stopBuilt = false;
        var body = statement.Build(this).Expression;
        var isStop = stopBuilt;
        stopBuilt = outerStop;
        if ((body is DefaultExpression && body.Type == typeof(void)) || body is LabelExpression or ConstantExpression) return body;
        return Ex.Block(typeof(void), StoreStatement(id, check: !isStop), body);
    }

    // Set while a statement is built when it contains a Stop.
    bool stopBuilt;

    Ex StoreStatement(int id, bool check = true)
    {
        var store = Ex.Assign(Ex.Field(null, ProgramState.StatementField), Ex.Constant(id));
        return program.debug && check ? Ex.Block(typeof(void), store, PauseCheck()) : store;
    }

    /// <summary>Debug mode's check after each statement id store: a volatile read through a helper; only when a pause is
    /// requested and this statement is one to stop at are the scope's locals boxed into an array and the handler called
    /// (see <see cref="DebugState"/>).</summary>
    Ex PauseCheck() =>
        Ex.IfThen(Ex.AndAlso(Ex.Call(DebugState.PauseRequestedMethod), Ex.Call(DebugState.PausingMethod)), PauseCall());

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
        var id = program.statementPositions.Count;
        program.statementPositions.Add(position);
        return StoreStatement(id);
    }

    /// <summary>The position of each statement, by id.</summary>
    internal IReadOnlyList<SourcePosition> StatementPositions => program.statementPositions;

    /// <summary>Records a construct that binds but has no code generation yet; the first one recorded becomes the compile
    /// error "not implemented yet: construct" when the program is compiled.</summary>
    internal void NotImplemented(string construct, SourcePosition position) => program.notImplemented ??= (construct, position);

    internal (string Construct, SourcePosition Position)? FirstNotImplemented => program.notImplemented;

    /// <summary>The implementation of a command, or null (the command is then recorded as missing).</summary>
    internal BoundCommand? Implementation(string name)
    {
        if (program.implementations is { } registry && registry.TryGet(name, out var command)) return command;
        program.commandsMissing.Add(name.ToLowerInvariant());
        return null;
    }

    /// <summary>Whether the command has an implementation (nothing is recorded).</summary>
    internal bool HasImplementation(string name) => program.implementations?.TryGet(name, out _) == true;

    /// <summary>The commands the program calls that have no implementation.</summary>
    internal IReadOnlyCollection<string> CommandsMissing => program.commandsMissing;

    public void DeclareFunction(FunctionSymbol function, SourcePosition position)
    {
        if (!program.functions.TryAdd(function.Name, function))
            throw new BlitzCompileException("Duplicate function name", position);
    }

    /// <summary>Registers a Dim of the main program before anything is built, so that the program's storage can hold the
    /// array (the first Dim of a name decides its element type; untagged is int). Name lookup does not see it until
    /// <see cref="DimArray"/>.</summary>
    public void DeclareArray(ArraySymbol array, SourcePosition position)
    {
        if (program.arrays.TryGetValue(array.Name, out var existing))
        {
            CheckRedim(existing, array.Tag, array.Rank, position);
            return;
        }
        program.arrays.Add(array.Name, array with { Tag = Normalize(array.Tag) });
    }

    /// <summary>DimNode::semant: Dim of an existing array re-dimensions it; same rank and element type required.</summary>
    static void CheckRedim(ArraySymbol existing, TypeTag tag, int rank, SourcePosition position)
    {
        if (existing.Rank != rank || (tag.Kind != BlitzKind.Unspecified && Normalize(tag) != existing.Tag))
            throw new BlitzCompileException("Duplicate identifier", position);
    }

    /// <summary>The Dim arrays registered for storage.</summary>
    internal IReadOnlyCollection<ArraySymbol> Arrays => program.arrays.Values;

    /// <summary>A Dim statement being built (DimNode::semant): in the main program it declares the array from here on (a
    /// variable, global or constant of that name is a "Duplicate identifier"); in a function it must re-dimension an
    /// array Dim'd in the main program.</summary>
    internal ArraySymbol DimArray(string name, TypeTag tag, int rank, SourcePosition position)
    {
        if (scopeVariables.ContainsKey(name) || (!IsFunctionScope && (globals.ContainsKey(name) || constants.ContainsKey(name))))
            throw new BlitzCompileException("Duplicate identifier", position);
        if (IsFunctionScope)
        {
            if (!program.declaredArrays.TryGetValue(name, out var existing))
                throw new BlitzCompileException("Array not found in main program", position);
            CheckRedim(existing, tag, rank, position);
            return existing;
        }
        if (!arrays.ContainsKey(name)) DeclareArray(new ArraySymbol(name.ToLowerInvariant(), tag, rank), position); // a Context used on its own
        var array = arrays[name];
        CheckRedim(array, tag, rank, position);
        declaredArrays[name] = array;
        return array;
    }

    /// <summary>ArrayVarNode::semant: the array an element of <paramref name="name"/> belongs to. A local of a function
    /// hides an array of that name.</summary>
    internal ArraySymbol ResolveArray(string name, TypeTag tag, int subscripts, SourcePosition position)
    {
        if (constantError is not null) throw new BlitzCompileException(constantError, position);
        if (scopeVariables.ContainsKey(name) || !program.declaredArrays.TryGetValue(name, out var array))
            throw new BlitzCompileException("Array not found", position);
        if (tag.Kind != BlitzKind.Unspecified && Normalize(tag) != array.Tag)
            throw new BlitzCompileException("array type mismtach", position); // sic, varnode.cpp
        if (subscripts != array.Rank)
            throw new BlitzCompileException("incorrect number of dimensions", position);
        return array;
    }

    /// <summary>StructDeclNode::proto: a second Type of that name is a "Duplicate identifier".</summary>
    public void DeclareType(TypeSymbol type, SourcePosition position)
    {
        if (!program.types.TryAdd(type.Name, type))
            throw new BlitzCompileException("Duplicate identifier", position);
    }

    /// <summary>The Types declared in the program.</summary>
    internal IReadOnlyCollection<TypeSymbol> Types => program.types.Values;

    /// <summary>StructDeclNode::semant: each field's type (an object tag must name a Type; a Blitz array field's size is a
    /// constant), in order. A field name used twice is "Duplicate variable name" (a Blitz array field: "Duplicate
    /// identifier", VectorDeclNode::proto). <paramref name="where"/> gives each field's position.</summary>
    internal void DeclareFields(TypeSymbol type, Func<FieldDeclaration, SourcePosition> where)
    {
        var names = new HashSet<string>(Names);
        foreach (var field in type.Fields)
        {
            var position = where(field);
            CheckTag(field.Tag, position);
            var tag = field.VectorSize is { } size ? VectorType(field.Tag, size, position) : Normalize(field.Tag);
            if (!names.Add(field.Name))
                throw new BlitzCompileException(field.VectorSize is null ? "Duplicate variable name" : "Duplicate identifier", position);
            type.Members.Add(new FieldSymbol(field.Name.ToLowerInvariant(), tag));
        }
    }

    /// <summary>FieldVarNode::semant: the field of the Type, or "Type field not found".</summary>
    internal static FieldSymbol ResolveField(TypeSymbol type, string name, SourcePosition position) =>
        type.Members.FirstOrDefault(f => Names.Equals(f.Name, name))
        ?? throw new BlitzCompileException("Type field not found", position);

    /// <summary>LabelNode::semant (stmtnode.cpp): a second label of that name in the same scope is "duplicate label".</summary>
    /// <param name="dataPosition">How many Data values the source has before the label (where Restore to it reads).</param>
    public void DeclareLabel(string name, SourcePosition position, int dataPosition = 0)
    {
        if (!labels.TryAdd(name, new LabelSymbol(name.ToLowerInvariant(), dataPosition)))
            throw new BlitzCompileException("duplicate label", position);
    }

    /// <summary>Appends a Data value (an int, float or string), in source order.</summary>
    internal void AddData(object value) => program.dataValues.Add(value);

    /// <summary>The program's Data values, in source order.</summary>
    internal object[] DataValues => [.. program.dataValues];

    // Per scope: the place in the compiled lambda of each label.
    readonly Dictionary<LabelSymbol, LabelTarget> jumpTargets = new(ReferenceEqualityComparer.Instance);

    /// <summary>The target in this scope's lambda that the label marks and Goto (and Gosub) jump to.</summary>
    internal LabelTarget JumpTarget(LabelSymbol label)
    {
        if (!jumpTargets.TryGetValue(label, out var target))
            jumpTargets[label] = target = Ex.Label(label.Name);
        return target;
    }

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

    public CallTarget ResolveCall(string name, int argumentCount, SourcePosition position)
    {
        if (constantError is not null) throw new BlitzCompileException(constantError, position);
        if (program.functions.TryGetValue(name, out var function))
        {
            // ExprSeqNode::castTo (exprnode.cpp), confirmed on Blitz3D 1.98.
            if (argumentCount > function.Parameters.Count)
                throw new BlitzCompileException("Too many parameters", position);
            if (argumentCount < function.Parameters.Count(p => p.Default is null))
                throw new BlitzCompileException("Not enough parameters", position);
            return new CallTarget(CallKind.Function, Function: function);
        }
        if (commands.TryGet(name, out var command))
        {
            program.commandsUsed.Add(name.ToLowerInvariant());
            return new CallTarget(CallKind.Command, Command: command);
        }
        throw new BlitzCompileException($"Function '{name.ToLowerInvariant()}' not found", position);
    }

    /// <summary>An object tag (".name") must name a declared type (Blitz3D Node::tagType), also as a Blitz array's
    /// element type; other tags need no check.</summary>
    public void CheckTag(TypeTag tag, SourcePosition position)
    {
        if (tag.Kind == BlitzKind.Object) ResolveType(tag.TypeName!, position);
        if (tag.Vector is { } vector) CheckTag(vector.Element, position);
    }

    /// <summary>The Type of that name; a missing one is <paramref name="missing"/>, by default the error of a type tag
    /// (node.cpp Node::tagType). New, First, Last, Object, For Each and Delete Each each have their own text.</summary>
    public TypeSymbol ResolveType(string name, SourcePosition position, string? missing = null) =>
        program.types.TryGetValue(name, out var type)
            ? type
            : throw new BlitzCompileException(missing ?? $"Type \"{name.ToLowerInvariant()}\" not found", position);

    /// <summary>A label of this scope; a missing one is prognode.cpp's "Undefined label", at the reference.</summary>
    public LabelSymbol ResolveLabel(string name, SourcePosition position) =>
        labels.TryGetValue(name, out var label)
            ? label
            : throw new BlitzCompileException($"Undefined label '{name.ToLowerInvariant()}'", position);

    /// <summary>A Restore label: always a main-program label, from any scope (Blitz3D RestoreNode::semant).</summary>
    public LabelSymbol ResolveDataLabel(string name, SourcePosition position) => program.ResolveLabel(name, position);
}
