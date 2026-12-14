using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Reflection;
using Ex = System.Linq.Expressions.Expression;

namespace Bolt.Blitz;

/// <summary>Resolves names and gives builders what code generation needs. The program scope owns globals, constants,
/// functions, arrays and types; function scopes are children of it. Each scope (the main program, each function) owns the
/// variables of its compiled lambda: its locals, parameters and hidden temporaries, all declared at lambda level.</summary>
[RequiresDynamicCode(CompilingHalf.Message)]
[RequiresUnreferencedCode(CompilingHalf.Message)]
internal sealed partial class Context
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
    IStorage? storage;
    readonly Dictionary<string, VarSymbol> registeredGlobals = new(Names);
    readonly Dictionary<string, object> constantValues = new(Names);
    readonly List<SourcePosition> statementPositions = [];
    readonly HashSet<string> commandsMissing = new(Names);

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

    internal Context(CommandTable commands) : this(commands, null) { }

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

    /// <summary>The CLR type that holds a value of the tag in this program (an object type: its emitted class; Null:
    /// the objects' base class; a Blitz array: an array of its element type).</summary>
    internal Type ClrType(TypeTag tag) => BlitzType.ClrType(tag, Storage.ObjectClass);

    /// <summary>The generic method of BlitzObjects called <paramref name="name"/> for the emitted class <paramref name="cls"/>
    /// (<see cref="RuntimeMembers.ObjectGeneric"/>). Instance methods, like the two below, so that the code builders the
    /// grammar calls reach run-time code generation only through a Context, which only the compiling half makes.</summary>
    internal MethodInfo ObjectMethod(string name, Type cls) => RuntimeMembers.ObjectGeneric(name, cls);

    /// <summary><see cref="RuntimeMembers.NewArray"/>: BlitzArrays.New for the element type.</summary>
    internal MethodInfo NewArrayMethod(Type element) => RuntimeMembers.NewArray(element);

    /// <summary><see cref="RuntimeMembers.EmptyArray"/>: Array.Empty for the element type.</summary>
    internal MethodInfo EmptyArrayMethod(Type element) => RuntimeMembers.EmptyArray(element);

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
        Ex.Call(RuntimeMembers.NewArray(ClrType(vector.Element)), Ex.Constant(vector.Length));

    /// <summary>The type of a Blitz array of <paramref name="element"/> declared with <paramref name="size"/> (declnode.cpp
    /// VectorDeclNode::proto): the size must be a constant, not negative; the array has size + 1 elements.</summary>
    internal TypeTag VectorType(TypeTag element, Deferred size, SourcePosition position)
    {
        CheckTag(element, position);
        const string notConstant = "Blitz array sizes must be constant";
        var value = Conversions.To(size.Build(ForConstantExpression(notConstant)), TypeTag.Int, position, this);
        if (value.Expression is not ConstantExpression { Value: int n }) throw new BlitzCompileException(notConstant, position);
        if (n < 0) throw new BlitzCompileException("Blitz array sizes must not be negative", position);
        return TypeTag.VectorOf(BlitzType.Normalize(element), n + 1);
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

    internal IStorage Storage =>
        program.storage ?? throw new InvalidOperationException("internal: the program's storage is not set (UseStorage)");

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

    static VarSymbol Create(string name, TypeTag tag, VarScope scope) => new(name.ToLowerInvariant(), BlitzType.Normalize(tag), scope);

    // ----- code generation -----

    /// <summary>The expression that reads (and, unless it is a constant, writes) the variable: a lambda-level variable of
    /// this scope for a local or parameter, the program's storage for a global, the folded value for a constant.</summary>
    internal Ex Access(VarSymbol variable) => variable.Scope switch
    {
        VarScope.Local or VarScope.Parameter => slots.TryGetValue(variable, out var slot)
            ? slot
            : throw new InvalidOperationException($"'{variable.Name}' is not a variable of this scope"),
        VarScope.Global => Storage.Global(variable),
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
            throw new BlitzCompileException("duplicate identifier", position); // Blitz3D 1.98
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
        program.arrays.Add(array.Name, array with { Tag = BlitzType.Normalize(array.Tag) });
    }

    /// <summary>DimNode::semant: Dim of an existing array re-dimensions it; same rank and element type required.</summary>
    static void CheckRedim(ArraySymbol existing, TypeTag tag, int rank, SourcePosition position)
    {
        if (existing.Rank != rank || (tag.Kind != BlitzKind.Unspecified && BlitzType.Normalize(tag) != existing.Tag))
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
        if (tag.Kind != BlitzKind.Unspecified && BlitzType.Normalize(tag) != array.Tag)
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
            var tag = field.VectorSize is { } size ? VectorType(field.Tag, size, position) : BlitzType.Normalize(field.Tag);
            if (!names.Add(field.Name))
                throw new BlitzCompileException(field.VectorSize is null ? "Duplicate variable name" : "Duplicate identifier", position);
            type.Members.Add(new FieldSymbol(field.Name.ToLowerInvariant(), tag));
        }
    }

    // Program scope only: set while the values written on fields are compiled, when no function is declared yet.
    bool functionsHidden;

    /// <summary>VarDeclNode::proto for each field of the Type written with a value (<c>Field a = 5</c>): StructDeclNode::semant
    /// compiles the value in the main program's scope, after the constants and before the functions are declared or any
    /// statement is checked (prognode.cpp), and casts it to the field's type; the code is never run. A name in it is
    /// therefore a constant or a new local of the main program, and a call can only be a command. Any error is reported at
    /// the field's name (checked on Blitz3D 1.98). Needs the program's storage and <see cref="DeclareFields"/> done.</summary>
    internal void CheckFieldValues(TypeSymbol type, Func<FieldDeclaration, SourcePosition> where)
    {
        program.functionsHidden = true;
        try
        {
            foreach (var (field, member) in type.Fields.Zip(type.Members))
            {
                if (field.Value is not { } value) continue;
                var position = where(field);
                try
                {
                    Conversions.To(value.Build(this), member.Tag, position, this);
                }
                catch (BlitzCompileException e)
                {
                    throw new BlitzCompileException(e.Text, position);
                }
            }
        }
        finally
        {
            program.functionsHidden = false;
        }
    }

    /// <summary>FieldVarNode::semant: the field of the Type, or "Type field not found".</summary>
    internal FieldSymbol ResolveField(TypeSymbol type, string name, SourcePosition position) =>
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

    public CallTarget ResolveCall(string name, int argumentCount, SourcePosition position)
    {
        if (constantError is not null) throw new BlitzCompileException(constantError, position);
        if (!program.functionsHidden && program.functions.TryGetValue(name, out var function))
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
