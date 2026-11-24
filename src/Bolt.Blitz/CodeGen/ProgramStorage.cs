using System.Linq.Expressions;
using System.Reflection;
using System.Reflection.Emit;
using Ex = System.Linq.Expressions.Expression;

namespace Bolt.Blitz;

/// <summary>The program-wide state of one program (docs/reports/m1-storage.md, approach 2 with Finding 1): one class
/// emitted per program into its own collectible dynamic assembly, whose instance fields hold the globals, the function
/// delegates, the Dim arrays and the run's Data reader. Each run gets a new instance (globals zeroed, Blitz array globals
/// and Dim arrays empty, function table bound, Data read from the start), which <see cref="ProgramState.Program"/> points
/// at while it runs; compiled code reads it with a plain static field read and a cast,
/// <c>((Blitz.Program)ProgramState.Program).field</c>. Static fields of a collectible type would cost a helper call in
/// every function that touches them, so the state is in instance fields.
///
/// A Dim array is a field holding its elements as one CLR array of the element type (flattened, the first subscript
/// varying fastest) and, for each dimension but the last, an int field with the number of elements the subscripts up to
/// it span (Blitz3D's BBArray scales). Each Blitz Type will be one more emitted class (deriving from the runtime's object
/// base) whose type list is an instance field here. Type classes must all be created (CreateType) before the program
/// class, and before any of their fields is inspected.</summary>
sealed class ProgramStorage : IStorage
{
    static int count;

    readonly Type program;
    readonly Dictionary<VarSymbol, FieldInfo> globals = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<FunctionSymbol, FieldInfo> functions = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<string, (FieldInfo Elements, FieldInfo[] Scales)> arrays = [];
    readonly FieldInfo data;
    readonly FieldInfo[] stringGlobals;
    readonly (FieldInfo Field, BlitzVector Vector)[] vectorGlobals;

    /// <summary>Emits the program class for these globals, functions and Dim arrays. Every program gets its own assembly,
    /// so two loaded programs never share a type.</summary>
    public ProgramStorage(IEnumerable<VarSymbol> globalSymbols, IEnumerable<FunctionSymbol> functionSymbols, IEnumerable<ArraySymbol> arraySymbols)
    {
        var name = "BlitzProgram" + Interlocked.Increment(ref count);
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName(name), AssemblyBuilderAccess.RunAndCollect);
        var module = assembly.DefineDynamicModule(name);
        var builder = module.DefineType("Blitz.Program",
            TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.Class | TypeAttributes.BeforeFieldInit);

        // Field names are the lower-cased Blitz names with a prefix per kind, so a debugger shows them and kinds never clash.
        var globalList = globalSymbols.ToList();
        var functionList = functionSymbols.ToList();
        var arrayList = arraySymbols.ToList();
        foreach (var global in globalList)
            builder.DefineField("g_" + global.Name, Context.ClrType(global.Tag), FieldAttributes.Public);
        foreach (var function in functionList)
            builder.DefineField("f_" + function.Name, DelegateType(function), FieldAttributes.Public);
        foreach (var array in arrayList)
        {
            builder.DefineField("a_" + array.Name, ElementType(array).MakeArrayType(), FieldAttributes.Public);
            for (var k = 0; k < array.Rank - 1; k++)
                builder.DefineField($"a_{array.Name}_{k}", typeof(int), FieldAttributes.Public);
        }
        builder.DefineField("data", typeof(BlitzData), FieldAttributes.Public);
        builder.DefineDefaultConstructor(MethodAttributes.Public);
        program = builder.CreateType();

        foreach (var global in globalList) globals[global] = Field("g_" + global.Name);
        foreach (var function in functionList) functions[function] = Field("f_" + function.Name);
        foreach (var array in arrayList)
            arrays[array.Name] = (Field("a_" + array.Name), Enumerable.Range(0, array.Rank - 1).Select(k => Field($"a_{array.Name}_{k}")).ToArray());
        data = Field("data");
        stringGlobals = globals.Values.Where(f => f.FieldType == typeof(string)).ToArray();
        vectorGlobals = globals.Where(g => g.Key.Tag.Vector is not null).Select(g => (g.Value, g.Key.Tag.Vector!)).ToArray();
    }

    FieldInfo Field(string name) => program.GetField(name) ?? throw new InvalidOperationException($"emitted field {name} not found");

    static Type ElementType(ArraySymbol array) => Context.ClrType(array.Tag);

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

    (FieldInfo Elements, FieldInfo[] Scales) Fields(ArraySymbol array) =>
        arrays.TryGetValue(array.Name, out var fields) ? fields : throw new InvalidOperationException($"array '{array.Name}' has no storage");

    public Ex Array(ArraySymbol array) => Ex.Field(Instance, Fields(array).Elements);

    public Ex ArrayScale(ArraySymbol array, int dimension) => Ex.Field(Instance, Fields(array).Scales[dimension]);

    public Ex Data => Ex.Field(Instance, data);

    /// <summary>A new program instance for a run: every global 0, 0.0, "" or Null and every Blitz array global new, every
    /// Dim array empty, every function bound to its compiled delegate, and a Data reader over
    /// <paramref name="dataValues"/> at its first value.</summary>
    public object NewInstance(IReadOnlyDictionary<FunctionSymbol, Delegate> code, object[] dataValues)
    {
        var instance = Activator.CreateInstance(program)!;
        foreach (var field in stringGlobals) field.SetValue(instance, "");
        foreach (var (field, vector) in vectorGlobals) field.SetValue(instance, NewVector(vector));
        foreach (var (function, field) in functions) field.SetValue(instance, code[function]);
        foreach (var (elements, _) in arrays.Values) elements.SetValue(instance, System.Array.CreateInstance(elements.FieldType.GetElementType()!, 0));
        data.SetValue(instance, new BlitzData(dataValues));
        return instance;
    }

    /// <summary>The elements of a new Blitz array (basic.cpp _bbVecAlloc): all 0, 0.0, "" or Null.</summary>
    static object NewVector(BlitzVector vector) =>
        BlitzArrays.NewMethod(Context.ClrType(vector.Element)).Invoke(null, [vector.Length])!;
}
