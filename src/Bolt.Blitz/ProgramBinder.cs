using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;

namespace Bolt.Blitz;

/// <summary>The bound program: the main scope, one scope per function (by lower-cased name), the runtime commands the
/// program calls, the code of the main program's statements, in order, and the code of each function.</summary>
internal sealed record BoundProgram(Context Program, IReadOnlyDictionary<string, Context> Functions, IReadOnlyCollection<string> CommandsUsed,
    IReadOnlyList<Expression> Main)
{
    /// <summary>Each function's symbol, its scope (whose lambda-level variables and parameters its lambda declares) and
    /// the code of its statements, in order.</summary>
    public IReadOnlyList<BoundFunction> FunctionCode { get; init; } = [];
}

/// <summary>A bound user function: its symbol, its scope and the code of its body's statements.</summary>
internal sealed record BoundFunction(FunctionSymbol Symbol, Context Scope, IReadOnlyList<Expression> Body);

/// <summary>Registers every declaration first, then creates the program's storage, then builds every statement, so names
/// can be used before they are declared.</summary>
[RequiresDynamicCode(CompilingHalf.Message)]
[RequiresUnreferencedCode(CompilingHalf.Message)]
internal static class ProgramBinder
{
    /// <summary>Binds the program; throws the first <see cref="BlitzCompileException"/>.</summary>
    public static BoundProgram Bind(ParsedProgram program, CommandTable commands) => Bind(program, commands, null);

    /// <param name="implementations">The commands with an implementation (see <see cref="Context"/>).</param>
    /// <param name="debug">Whether the program is compiled with Blitz3D's debug-mode checks.</param>
    internal static BoundProgram Bind(ParsedProgram program, CommandTable commands, CommandRegistry? implementations, bool debug = true)
    {
        var main = new Context(commands, implementations, debug);
        var functions = new Dictionary<string, (FunctionDeclaration Declaration, SourcePosition Position, Context Scope)>(StringComparer.OrdinalIgnoreCase);

        // 1. Register types first, so any type tag may name a type declared further down; then the constants, in source
        //    order (prognode.cpp consts->proto, before anything else, so a Blitz array size may use any of them); then the
        //    other declarations. Labels belong to the scope they are written in; everything else is shared by the program.
        foreach (var statement in program.Statements)
            if (statement.Declaration is TypeDeclaration type)
                main.DeclareType(new TypeSymbol(Lower(type.Name), type.Fields), statement.Position);
        foreach (var statement in program.Statements)
            if (statement.Declaration is ConstDeclaration constant)
            {
                var (tag, value) = ConstantValue(constant, main, statement.Position);
                main.DeclareConstant(constant.Name, tag, value, statement.Position);
            }
        var dataCount = 0;
        foreach (var statement in program.Statements)
            Register(statement, main, main, functions, ref dataCount);

        // 2. The storage for what was registered: code built from here on reaches globals, functions and arrays through it.
        main.UseStorage(new ProgramStorage(main.RegisteredGlobals, main.Functions, main.Arrays, main.Types));

        // 2b. The values written on fields, compiled and discarded as Blitz3D's StructDeclNode::semant does, before any
        //     statement (see Context.CheckFieldValues).
        foreach (var statement in program.Statements)
            if (statement.Declaration is TypeDeclaration type)
                main.CheckFieldValues(main.ResolveType(type.Name, statement.Position), field => Where(field.Position, statement.Position));

        // 3. Build the main program, in order (globals become visible at their Global line, and arrays at their first Dim,
        //    as Blitz3D semants it).
        var code = program.Statements.Select(main.Statement).ToList();

        // 4. Build each function after the main program (prognode.cpp: funcs->semant after stmts->semant, so every global
        //    and array is visible): parameters, then their defaults (in the program scope, as in Blitz3D), then the body.
        var bodies = new List<BoundFunction>();
        foreach (var (declaration, position, scope) in functions.Values)
        {
            foreach (var parameter in scope.Function!.Parameters)
                scope.DeclareLocal(parameter.Name, parameter.Tag, Where(parameter.Position, position), VarScope.Parameter);
            var constants = main.ForConstantExpression("Expression must be constant");
            foreach (var parameter in declaration.Parameters)
                parameter.Default?.Build(constants);
            var body = declaration.Body.Select(scope.Statement).ToList();
            bodies.Add(new BoundFunction(scope.Function!, scope, body));
        }

        return new BoundProgram(main, functions.ToDictionary(f => f.Key, f => f.Value.Scope, StringComparer.OrdinalIgnoreCase),
            main.CommandsUsed.ToList(), code) { FunctionCode = bodies };
    }

    /// <param name="dataCount">The number of Data values met so far in the source: the Restore position of a label.</param>
    static void Register(Deferred statement, Context main, Context scope,
        Dictionary<string, (FunctionDeclaration, SourcePosition, Context)> functions, ref int dataCount)
    {
        var position = statement.Position;
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw new BlitzCompileException("Statements nested too deeply", position);
        switch (statement.Declaration)
        {
            case TypeDeclaration type:
                main.DeclareFields(main.ResolveType(type.Name, position), field => Where(field.Position, position));
                break;
            case FunctionDeclaration function:
                main.CheckTag(function.Tag, position);
                // A Blitz array parameter's type is its element type and length.
                var parameters = function.Parameters.Select(p => p.VectorSize is { } size
                    ? p with { Tag = main.VectorType(p.Tag, size, Where(p.Position, position)) }
                    : p).ToList();
                foreach (var parameter in parameters)
                {
                    main.CheckTag(parameter.Tag, Where(parameter.Position, position));
                    if (parameter.Default is { } value && BlitzType.Normalize(parameter.Tag).Kind == BlitzKind.Object)
                        ObjectDefault(value, main, Where(parameter.Position, position));
                }
                var name = Lower(function.Name);
                var symbol = new FunctionSymbol(name, function.Tag, parameters);
                main.DeclareFunction(symbol, Where(function.Position, position));
                var functionScope = main.CreateFunctionScope(symbol);
                functions[name] = (function, position, functionScope);
                foreach (var inner in function.Body)
                    Register(inner, main, functionScope, functions, ref dataCount);
                break;
            case DimDeclaration dim:
                main.CheckTag(dim.Tag, position);
                // Only the main program's Dims declare arrays (a Dim in a function re-dimensions one, DimNode::semant).
                if (!scope.IsFunctionScope)
                    main.DeclareArray(new ArraySymbol(Lower(dim.Name), dim.Tag, dim.Rank), position);
                break;
            case GlobalDeclaration global:
                main.RegisterGlobal(global.Name, global.VectorSize is { } vectorSize ? main.VectorType(global.Tag, vectorSize, position) : global.Tag, position);
                break;
            case LabelDeclaration label:
                scope.DeclareLabel(label.Name, position, dataCount);
                break;
            case DataDeclaration data:
                dataCount += data.Values.Count;
                break;
        }
        foreach (var child in statement.Children)
            Register(child, main, scope, functions, ref dataCount);
    }

    /// <summary>The constant's type and folded value, using only the constants declared above it (Blitz3D declares
    /// constants in source order, prognode.cpp consts->proto). An untagged constant is an int whatever its value, as in
    /// Blitz3D (VarDeclNode::semant: no tag means int_type, and the value is cast to it), so Const ratio = 3.5 is 4
    /// (rounded to nearest; checked on Blitz3D 1.98).</summary>
    static (TypeTag Tag, object Value) ConstantValue(ConstDeclaration constant, Context main, SourcePosition position)
    {
        const string notConstant = "Expression must be constant";
        // prognode.cpp proto's the constants before the Types, so an object tag on a constant never finds its Type.
        if (constant.Tag.Kind == BlitzKind.Object)
            throw new BlitzCompileException($"Type \"{constant.Tag.TypeName}\" not found", position);
        var tag = constant.Tag.Kind != BlitzKind.Unspecified ? constant.Tag : TypeTag.Int;
        var value = Conversions.To(constant.Value.Build(main.ForConstantExpression(notConstant)), tag, position, main);
        return value.Expression is ConstantExpression { Value: { } folded }
            ? (tag, folded)
            : throw new BlitzCompileException(notConstant, constant.Value.Position);
    }

    /// <summary>VarDeclNode::proto for an object parameter with a default: the value is cast to the object type, then must
    /// be a constant, which no object value is (Null included), so it is always an error.</summary>
    static void ObjectDefault(Deferred value, Context main, SourcePosition position)
    {
        var built = value.Build(main.ForConstantExpression("Expression must be constant"));
        throw new BlitzCompileException(built.Type.Kind == BlitzKind.Object ? "Expression must be constant" : "Illegal type conversion", position);
    }

    static string Lower(string name) => name.ToLowerInvariant();

    /// <summary>The position recorded for a parameter or field, or the statement's when the record has none.</summary>
    static SourcePosition Where(SourcePosition recorded, SourcePosition statement) => recorded == default ? statement : recorded;
}
