using System.Runtime.CompilerServices;

namespace Bolt.Blitz;

/// <summary>The bound program: the main scope, one scope per function (by lower-cased name) and the runtime commands the program calls.</summary>
public sealed record BoundProgram(Context Program, IReadOnlyDictionary<string, Context> Functions, IReadOnlyCollection<string> CommandsUsed);

/// <summary>Registers every declaration first, then builds every statement, so names can be used before they are declared.</summary>
public static class ProgramBinder
{
    /// <summary>Binds the program; throws the first <see cref="BlitzCompileException"/>.</summary>
    public static BoundProgram Bind(ParsedProgram program, CommandTable commands)
    {
        var main = new Context(commands);
        var functions = new Dictionary<string, (FunctionDeclaration Declaration, SourcePosition Position, Context Scope)>(StringComparer.OrdinalIgnoreCase);

        // 1. Register types first, so any type tag may name a type declared further down; then the other declarations.
        //    Labels belong to the scope they are written in; everything else is shared by the program.
        foreach (var statement in program.Statements)
            if (statement.Declaration is TypeDeclaration type)
                main.DeclareType(new TypeSymbol(Lower(type.Name), type.Fields), statement.Position);
        foreach (var statement in program.Statements)
            Register(statement, main, main, functions);

        // 2. Build the main program, in order.
        foreach (var statement in program.Statements)
            statement.Build(main);

        // 3. Build each function: parameters, then their defaults (in the program scope, as in Blitz3D), then the body.
        foreach (var (declaration, position, scope) in functions.Values)
        {
            foreach (var parameter in declaration.Parameters)
                scope.DeclareLocal(parameter.Name, parameter.Tag, Where(parameter.Position, position), VarScope.Parameter);
            var constants = main.ForConstantExpression("Expression must be constant");
            foreach (var parameter in declaration.Parameters)
                parameter.Default?.Build(constants);
            foreach (var statement in declaration.Body)
                statement.Build(scope);
        }

        return new BoundProgram(main, functions.ToDictionary(f => f.Key, f => f.Value.Scope, StringComparer.OrdinalIgnoreCase),
            main.CommandsUsed.ToList());
    }

    static void Register(Deferred statement, Context main, Context scope,
        Dictionary<string, (FunctionDeclaration, SourcePosition, Context)> functions)
    {
        var position = statement.Position;
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw new BlitzCompileException("Statements nested too deeply", position);
        switch (statement.Declaration)
        {
            case TypeDeclaration type:
                foreach (var field in type.Fields)
                    main.CheckTag(field.Tag, Where(field.Position, position));
                break;
            case FunctionDeclaration function:
                main.CheckTag(function.Tag, position);
                foreach (var parameter in function.Parameters)
                    main.CheckTag(parameter.Tag, Where(parameter.Position, position));
                var name = Lower(function.Name);
                main.DeclareFunction(new FunctionSymbol(name, function.Tag, function.Parameters), position);
                var functionScope = main.CreateFunctionScope();
                functions[name] = (function, position, functionScope);
                foreach (var inner in function.Body)
                    Register(inner, main, functionScope, functions);
                break;
            case DimDeclaration dim:
                main.CheckTag(dim.Tag, position);
                main.DeclareArray(new ArraySymbol(Lower(dim.Name), dim.Tag, dim.Rank), position);
                break;
            case ConstDeclaration constant:
                main.DeclareConstant(constant.Name, ConstantTag(constant, main), position);
                break;
            case GlobalDeclaration global:
                main.DeclareGlobal(global.Name, global.Tag, position);
                break;
            case LabelDeclaration label:
                scope.DeclareLabel(label.Name, position);
                break;
        }
        foreach (var child in statement.Children)
            Register(child, main, scope, functions);
    }

    /// <summary>Checks that the value is constant, using only the constants declared above it (Blitz3D declares constants in
    /// source order, prognode.cpp consts->proto), and gives an untagged constant the type of a literal value (1.5 is a
    /// float, "x" a string). Any other untagged value is taken as an int until builders are typed.</summary>
    static TypeTag ConstantTag(ConstDeclaration constant, Context main)
    {
        var type = constant.Value.Build(main.ForConstantExpression("Expression must be constant")).Type;
        if (constant.Tag.Kind != BlitzKind.Unspecified) return constant.Tag;
        return type == typeof(float) ? TypeTag.Float : type == typeof(string) ? TypeTag.String : TypeTag.Int;
    }

    static string Lower(string name) => name.ToLowerInvariant();

    /// <summary>The position recorded for a parameter or field, or the statement's when the record has none.</summary>
    static SourcePosition Where(SourcePosition recorded, SourcePosition statement) => recorded == default ? statement : recorded;
}
