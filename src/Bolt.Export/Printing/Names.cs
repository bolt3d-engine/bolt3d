using System.Linq.Expressions;
using System.Reflection;
using Bolt.Blitz;

namespace Bolt.Export;

/// <summary>The C# name of everything printed code names: Blitz globals, functions, arrays, Types and their fields, the
/// variables and labels of each body, the CLR types the trees use, and the helpers the program class gets. Nothing else
/// makes a C# name.
///
/// Every Blitz name gets a prefix that ends in <c>_</c> (<c>g_</c> globals, <c>F_</c> functions, <c>a_</c> arrays,
/// <c>a&lt;k&gt;_</c> their scales, <c>l_</c> lists, <c>T_</c> Type classes, <c>f_</c> their fields), and every variable of a body is numbered
/// (<c>v&lt;n&gt;_name</c>, <c>t&lt;n&gt;</c> without a name), so no printed name is a C# keyword and no two clash: a
/// local called <c>g_score</c> prints as <c>v0_g_score</c>, never as the global <c>score</c>'s <c>P.g_score</c>. Only
/// the Blitz name follows the prefix, never a number after it: Blitz names may contain <c>_</c>, so a scale printed as
/// <c>a_grid_0</c> would be the elements of <c>Dim grid_0</c>.
/// Program-wide names live in the static class <c>P</c>.</summary>
internal sealed class Names
{
    readonly Dictionary<ParameterExpression, string> locals = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<LabelTarget, string> labels = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<MethodInfo, string> voidWrappers = [];

    /// <param name="storage">The program's storage, whose fields the trees read; null for nodes built by hand (tests).</param>
    public Names(ProgramStorage? storage = null) => Storage = storage;

    /// <summary>The storage layout of the program being printed, if any: what each field of its program class holds.</summary>
    public ProgramStorage? Storage { get; }

    // ----- Blitz names -----

    public string Global(VarSymbol global) => "P.g_" + global.Name;

    public string Function(FunctionSymbol function) => "P.F_" + function.Name;

    /// <summary>A Dim array's elements (<paramref name="scale"/> -1), <c>P.a_name</c>, or the scale of one of its
    /// dimensions, <c>P.a&lt;k&gt;_name</c>.</summary>
    public string Array(ArraySymbol array, int scale) => scale < 0 ? "P.a_" + array.Name : $"P.a{scale}_{array.Name}";

    /// <summary>The list of a Type's objects.</summary>
    public string List(TypeSymbol type) => "P.l_" + type.Name;

    /// <summary>The run's Data reader.</summary>
    public string Data => "P.data";

    public string TypeClass(TypeSymbol type) => "T_" + type.Name;

    public string Field(FieldSymbol field) => "f_" + field.Name;

    // ----- the variables and labels of one body -----

    /// <summary>Starts a new body: its variables and labels are numbered from 0 again.</summary>
    public void NewBody()
    {
        locals.Clear();
        labels.Clear();
    }

    /// <summary>A parameter or variable of the body: <c>v&lt;n&gt;_name</c>, or <c>t&lt;n&gt;</c> for one without a Blitz
    /// name (the binder's temporaries are called <c>$t…</c>), numbered in the order they are first named.</summary>
    public string Local(ParameterExpression variable)
    {
        if (locals.TryGetValue(variable, out var name)) return name;
        var n = locals.Count;
        name = IsBlitzName(variable.Name) ? $"v{n}_{variable.Name}" : "t" + n;
        locals[variable] = name;
        return name;
    }

    public string Label(LabelTarget label)
    {
        if (!labels.TryGetValue(label, out var name)) labels[label] = name = "L" + labels.Count;
        return name;
    }

    static bool IsBlitzName(string? name) =>
        !string.IsNullOrEmpty(name) && name.All(c => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '_');

    // ----- helpers of the program class -----

    /// <summary>The method of <c>P</c> that calls a command without a result and gives 0, for a command used as a value.</summary>
    public string VoidWrapper(MethodInfo command)
    {
        if (!voidWrappers.TryGetValue(command, out var name)) voidWrappers[command] = name = $"P.V{voidWrappers.Count}_{command.Name}";
        return name;
    }

    /// <summary>The void wrappers asked for so far, which the program class must define: <c>static int V…(…)</c>, calling the
    /// command with the same parameters, then giving 0.</summary>
    public IReadOnlyDictionary<MethodInfo, string> VoidWrappers => voidWrappers;

    /// <summary><c>P.Seq(first, value)</c>, which gives <c>value</c>: a sequence inside an expression (C# arguments run left to
    /// right). Naming it marks it used.</summary>
    public string Sequence
    {
        get
        {
            UsesSequence = true;
            return "P.Seq";
        }
    }

    /// <summary>Whether printed code calls <see cref="Sequence"/>, which the program class must then define as
    /// <c>static T Seq&lt;T0, T&gt;(T0 first, T value) =&gt; value;</c>.</summary>
    public bool UsesSequence { get; private set; }

    // ----- CLR types -----

    /// <summary>The C# name of a type the trees use: a keyword, a Type class, or a public type with <c>global::</c>. A type
    /// printed code cannot name (not public) throws <see cref="NotSupportedException"/>.</summary>
    public string Type(Type type)
    {
        if (Keyword(type) is { } keyword) return keyword;
        if (type.IsArray)
            return type.GetArrayRank() == 1 ? Type(type.GetElementType()!) + "[]" : $"{Type(type.GetElementType()!)}[{new string(',', type.GetArrayRank() - 1)}]";
        if (Storage is not null && Storage.TypeOf.TryGetValue(type, out var blitzType)) return TypeClass(blitzType);
        if (!type.IsVisible) throw new NotSupportedException($"type {type} is not public, so printed code cannot name it");
        var name = type.IsNested ? Type(type.DeclaringType!) + "." + type.Name : "global::" + (type.Namespace is { } ns ? ns + "." : "") + type.Name;
        if (!type.IsGenericType) return name;
        var tick = name.IndexOf('`');
        return (tick < 0 ? name : name[..tick]) + "<" + string.Join(", ", type.GetGenericArguments().Select(Type)) + ">";
    }

    static string? Keyword(Type type) => System.Type.GetTypeCode(type) switch
    {
        _ when type == typeof(void) => "void",
        _ when type == typeof(object) => "object",
        _ when type.IsEnum => null,
        TypeCode.Boolean => "bool",
        TypeCode.Byte => "byte",
        TypeCode.Char => "char",
        TypeCode.Int16 => "short",
        TypeCode.Int32 => "int",
        TypeCode.Int64 => "long",
        TypeCode.UInt32 => "uint",
        TypeCode.Single => "float",
        TypeCode.Double => "double",
        TypeCode.String => "string",
        _ => null,
    };
}
