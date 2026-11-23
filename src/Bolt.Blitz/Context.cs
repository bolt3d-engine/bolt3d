using System.Linq.Expressions;

namespace Bolt.Blitz;

/// <summary>Resolves names. The program scope owns globals, constants, functions, arrays and types; function scopes are children of it.</summary>
public sealed class Context
{
    static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    readonly Context program;
    readonly CommandTable commands;

    // Per scope. In the program scope this also holds globals and constants, in declaration order.
    readonly Dictionary<string, VarSymbol> scopeVariables = new(Names);
    readonly List<VarSymbol> declared = [];
    readonly Dictionary<string, LabelSymbol> labels = new(Names);

    // Program scope only (function scopes use program's).
    readonly Dictionary<string, VarSymbol> globals = new(Names);
    readonly Dictionary<string, VarSymbol> constants = new(Names);
    readonly Dictionary<string, FunctionSymbol> functions = new(Names);
    readonly Dictionary<string, ArraySymbol> arrays = new(Names);
    readonly Dictionary<string, TypeSymbol> types = new(Names);
    readonly HashSet<string> commandsUsed = new(Names);

    public Context(CommandTable commands)
    {
        this.commands = commands;
        program = this;
    }

    Context(Context program)
    {
        this.program = program;
        commands = program.commands;
        IsFunctionScope = true;
    }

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

    int loops;

    /// <summary>True while a loop body (While, Repeat, For, For Each) of this scope is being built: Exit is allowed there.</summary>
    public bool InLoop => loops > 0;

    public void EnterLoop() => loops++;

    public void LeaveLoop() => loops--;

    public Context CreateFunctionScope() => new(program);

    public IReadOnlyCollection<VarSymbol> Variables => declared;

    public IReadOnlyCollection<string> CommandsUsed => program.commandsUsed;

    static TypeTag Normalize(TypeTag tag) => tag.Kind == BlitzKind.Unspecified ? TypeTag.Int : tag;

    static Type ClrType(TypeTag tag) => tag.Kind switch
    {
        BlitzKind.Float => typeof(float),
        BlitzKind.String => typeof(string),
        BlitzKind.Object => typeof(object),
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
        || (!IsFunctionScope && (globals.ContainsKey(name) || constants.ContainsKey(name)));

    public VarSymbol Variable(string name, TypeTag tag, SourcePosition position)
    {
        var existing = constantError is null ? Find(name)
            : program.constants.GetValueOrDefault(name) ?? throw new BlitzCompileException(constantError, position);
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
        return symbol;
    }

    public VarSymbol DeclareGlobal(string name, TypeTag tag, SourcePosition position) =>
        DeclareShared(name, tag, VarScope.Global, program.globals, position);

    public VarSymbol DeclareConstant(string name, TypeTag tag, SourcePosition position) =>
        DeclareShared(name, tag, VarScope.Constant, program.constants, position);

    VarSymbol DeclareShared(string name, TypeTag tag, VarScope scope, Dictionary<string, VarSymbol> table, SourcePosition position)
    {
        CheckTag(tag, position);
        if (program.InScope(name))
            throw new BlitzCompileException("Duplicate variable name", position);
        var symbol = Create(name, tag, scope);
        table[symbol.Name] = symbol;
        program.declared.Add(symbol);
        return symbol;
    }

    static VarSymbol Create(string name, TypeTag tag, VarScope scope)
    {
        var lower = name.ToLowerInvariant();
        tag = Normalize(tag);
        return new VarSymbol(lower, tag, scope, Expression.Variable(ClrType(tag), lower));
    }

    public void DeclareFunction(FunctionSymbol function, SourcePosition position)
    {
        if (!program.functions.TryAdd(function.Name, function))
            throw new BlitzCompileException("Duplicate function name", position);
    }

    public void DeclareArray(ArraySymbol array, SourcePosition position)
    {
        if (program.arrays.TryGetValue(array.Name, out var existing))
        {
            // Blitz3D (DimNode::semant): Dim of an existing array re-dimensions it; same rank and element type required.
            var sameType = array.Tag.Kind == BlitzKind.Unspecified || Normalize(array.Tag) == Normalize(existing.Tag);
            if (existing.Rank != array.Rank || !sameType)
                throw new BlitzCompileException("Duplicate identifier", position);
            return;
        }
        program.arrays.Add(array.Name, array);
    }

    public void DeclareType(TypeSymbol type, SourcePosition position)
    {
        if (!program.types.TryAdd(type.Name, type))
            throw new BlitzCompileException("Duplicate type name", position);
    }

    public void DeclareLabel(string name, SourcePosition position)
    {
        if (!labels.TryAdd(name, new LabelSymbol(name.ToLowerInvariant())))
            throw new BlitzCompileException("Duplicate label", position);
    }

    public CallTarget ResolveCall(string name, int argumentCount, SourcePosition position)
    {
        if (constantError is not null) throw new BlitzCompileException(constantError, position);
        if (program.arrays.TryGetValue(name, out var array))
        {
            if (argumentCount != array.Rank)
                throw new BlitzCompileException("Incorrect number of dimensions", position);
            return new CallTarget(CallKind.Array, Array: array);
        }
        if (program.functions.TryGetValue(name, out var function))
        {
            var required = function.Parameters.Count(p => p.Default is null);
            if (argumentCount < required || argumentCount > function.Parameters.Count)
                throw new BlitzCompileException("Incorrect number of parameters", position);
            return new CallTarget(CallKind.Function, Function: function);
        }
        if (commands.TryGet(name, out var command))
        {
            program.commandsUsed.Add(name.ToLowerInvariant());
            return new CallTarget(CallKind.Command, Command: command);
        }
        throw new BlitzCompileException($"Function '{name.ToLowerInvariant()}' not found", position);
    }

    /// <summary>An object tag (".name") must name a declared type (Blitz3D Node::tagType); other tags need no check.</summary>
    public void CheckTag(TypeTag tag, SourcePosition position)
    {
        if (tag.Kind == BlitzKind.Object) ResolveType(tag.TypeName!, position);
    }

    public TypeSymbol ResolveType(string name, SourcePosition position) =>
        program.types.TryGetValue(name, out var type)
            ? type
            : throw new BlitzCompileException($"Type '{name.ToLowerInvariant()}' not found", position);

    public LabelSymbol ResolveLabel(string name, SourcePosition position) =>
        labels.TryGetValue(name, out var label)
            ? label
            : throw new BlitzCompileException($"Label '{name.ToLowerInvariant()}' not found", position);

    /// <summary>A Restore label: always a main-program label, from any scope (Blitz3D RestoreNode::semant).</summary>
    public LabelSymbol ResolveDataLabel(string name, SourcePosition position) => program.ResolveLabel(name, position);
}
