using System.Linq.Expressions;
using System.Reflection;
using System.Reflection.Emit;
using Ex = System.Linq.Expressions.Expression;

namespace Bolt.Blitz;

/// <summary>The program-wide state of one program (docs/reports/m1-storage.md, approach 2 with Finding 1): one class
/// emitted per program into its own collectible dynamic assembly, whose instance fields hold the globals and the function
/// delegates. Each run gets a new instance (globals zeroed, function table bound), which <see cref="ProgramState.Program"/>
/// points at while it runs; compiled code reads it with a plain static field read and a cast,
/// <c>((Blitz.Program)ProgramState.Program).field</c>. Static fields of a collectible type would cost a helper call in
/// every function that touches them, so the state is in instance fields.
///
/// Later storage goes into the same assembly: a Dim array is one more instance field (its CLR array type), and each Blitz
/// Type is one more emitted class (deriving from the runtime's object base) whose type list is an instance field here.
/// Type classes must all be created (CreateType) before the program class, and before any of their fields is inspected.</summary>
sealed class ProgramStorage : IStorage
{
    static int count;

    readonly Type program;
    readonly Dictionary<VarSymbol, FieldInfo> globals = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<FunctionSymbol, FieldInfo> functions = new(ReferenceEqualityComparer.Instance);
    readonly FieldInfo[] stringGlobals;

    /// <summary>Emits the program class for these globals and functions. Every program gets its own assembly, so two
    /// loaded programs never share a type.</summary>
    public ProgramStorage(IEnumerable<VarSymbol> globalSymbols, IEnumerable<FunctionSymbol> functionSymbols)
    {
        var name = "BlitzProgram" + Interlocked.Increment(ref count);
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName(name), AssemblyBuilderAccess.RunAndCollect);
        var module = assembly.DefineDynamicModule(name);
        var builder = module.DefineType("Blitz.Program",
            TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.Class | TypeAttributes.BeforeFieldInit);

        // Field names are the lower-cased Blitz names with a prefix per kind, so a debugger shows them and kinds never clash.
        var globalList = globalSymbols.ToList();
        var functionList = functionSymbols.ToList();
        foreach (var global in globalList)
            builder.DefineField("g_" + global.Name, Context.ClrType(global.Tag), FieldAttributes.Public);
        foreach (var function in functionList)
            builder.DefineField("f_" + function.Name, DelegateType(function), FieldAttributes.Public);
        builder.DefineDefaultConstructor(MethodAttributes.Public);
        program = builder.CreateType();

        foreach (var global in globalList) globals[global] = Field("g_" + global.Name);
        foreach (var function in functionList) functions[function] = Field("f_" + function.Name);
        stringGlobals = globals.Values.Where(f => f.FieldType == typeof(string)).ToArray();
    }

    FieldInfo Field(string name) => program.GetField(name) ?? throw new InvalidOperationException($"emitted field {name} not found");

    /// <summary>The delegate type of a function: its parameters, then its result, as CLR types.</summary>
    internal static Type DelegateType(FunctionSymbol function) =>
        Ex.GetDelegateType(function.Parameters.Select(p => Context.ClrType(Context.Normalize(p.Tag)))
            .Append(Context.ClrType(Context.Normalize(function.ReturnTag))).ToArray());

    /// <summary>The running program's instance: a plain static read and a cast (no helper call, no tree constant).</summary>
    Ex Instance => Ex.Convert(Ex.Field(null, ProgramState.ProgramField), program);

    public Ex Global(VarSymbol global) =>
        globals.TryGetValue(global, out var field)
            ? Ex.Field(Instance, field)
            : throw new InvalidOperationException($"global '{global.Name}' has no storage");

    public Ex Function(FunctionSymbol function) =>
        functions.TryGetValue(function, out var field)
            ? Ex.Field(Instance, field)
            : throw new InvalidOperationException($"function '{function.Name}' has no storage");

    /// <summary>A new program instance for a run: every global 0, 0.0, "" or Null, every function bound to its compiled
    /// delegate.</summary>
    public object NewInstance(IReadOnlyDictionary<FunctionSymbol, Delegate> code)
    {
        var instance = Activator.CreateInstance(program)!;
        foreach (var field in stringGlobals) field.SetValue(instance, "");
        foreach (var (function, field) in functions) field.SetValue(instance, code[function]);
        return instance;
    }
}
