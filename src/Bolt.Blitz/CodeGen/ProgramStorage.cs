using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Ex = System.Linq.Expressions.Expression;

namespace Bolt.Blitz;

/// <summary>The program-wide state of one program (docs/reports/m1-storage.md, approach 2 with Finding 1): one class
/// emitted per program into its own collectible dynamic assembly, whose instance fields hold the globals, the function
/// delegates, the Dim arrays, the run's Data reader and the list of each Blitz Type's objects. Each run gets a new instance
/// (globals zeroed, Blitz array globals and Dim arrays empty, function table bound, Data read from the start, every type's
/// list empty, no object handles), which <see cref="ProgramState.Program"/> points at while it runs; compiled code reads it
/// with a plain static field read and a cast, <c>((Blitz.$Program)ProgramState.Program).field</c>. Static fields of a
/// collectible type would cost a helper call in every function that touches them, so the state is in instance fields.
///
/// A Dim array is a field holding its elements as one CLR array of the element type (flattened, the first subscript
/// varying fastest) and, for each dimension but the last, an int field with the number of elements the subscripts up to
/// it span (Blitz3D's BBArray scales).
///
/// Each Blitz Type is one more emitted class, deriving from <see cref="BlitzObject"/>, with one public field per Blitz
/// field (object fields typed as the field's emitted class, Blitz array fields as typed arrays). All of them are created
/// (CreateType) before the program class, and before any of their fields is inspected.
///
/// Member names: each kind has a prefix ending in '$', which no Blitz identifier contains, so no two members (and no
/// member and a Blitz name) can clash: g$name globals, f$name functions, a$name Dim arrays, a$name$k their scales,
/// t$name type lists, $data. The program class is Blitz.$Program, a Type's class Blitz.T$name; a Type's own fields keep
/// their Blitz names (unique within the type; the base class's members are not Blitz-cased).</summary>
[RequiresDynamicCode(CompilingHalf.Message)]
[RequiresUnreferencedCode(CompilingHalf.Message)]
sealed class ProgramStorage : IStorage
{
    static int count;

    /// <summary>Installs how the runtime clears and lists the fields of classes emitted here (they override neither
    /// <see cref="BlitzObject.ClearFields"/> nor <see cref="BlitzObject.FieldValues"/>), so the runtime itself holds no
    /// reflection or expression trees.</summary>
    static ProgramStorage()
    {
        BlitzObjects.ClearByShape = obj =>
        {
            Shape(obj.GetType()).Clear?.Invoke(obj);
            return true;
        };
        BlitzObjects.ValuesByShape = obj =>
        {
            var fields = Shape(obj.GetType()).Fields;
            var values = new object?[fields.Length];
            for (var k = 0; k < fields.Length; k++)
            {
                var value = fields[k].GetValue(obj);
                // A null that is not an object field (a Blitz array) prints "???", not "[NULL]".
                values[k] = value ?? (typeof(BlitzObject).IsAssignableFrom(fields[k].FieldType) ? null : new object());
            }
            return values;
        };
    }

    /// <summary>A Type's Blitz fields in order, and the code that clears its reference fields. Kept per emitted class,
    /// without keeping the class (and its collectible assembly) alive.</summary>
    sealed record ClassShape(FieldInfo[] Fields, Action<BlitzObject>? Clear);

    static readonly ConditionalWeakTable<Type, ClassShape> shapes = new();

    static ClassShape Shape(Type type) => shapes.GetValue(type, MakeShape);

    static ClassShape MakeShape(Type type)
    {
        FieldInfo[] fields = [.. type.GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).OrderBy(f => f.MetadataToken)];
        var references = fields.Where(f => !f.FieldType.IsValueType).ToList();
        if (references.Count == 0) return new ClassShape(fields, null);
        var parameter = Ex.Parameter(typeof(BlitzObject), "obj");
        var typed = Ex.Variable(type, "typed");
        var body = new List<Ex> { Ex.Assign(typed, Ex.Convert(parameter, type)) };
        body.AddRange(references.Select(f => Ex.Assign(Ex.Field(typed, f), Ex.Constant(null, f.FieldType))));
        var clear = Ex.Lambda<Action<BlitzObject>>(Ex.Block([typed], body), parameter).Compile();
        return new ClassShape(fields, clear);
    }

    readonly Type program;
    readonly Dictionary<VarSymbol, FieldInfo> globals = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<FunctionSymbol, FieldInfo> functions = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<string, (FieldInfo Elements, FieldInfo[] Scales)> arrays = [];
    readonly Dictionary<string, Type> classes = [];
    readonly Dictionary<string, FieldInfo> lists = [];
    readonly Dictionary<string, TypeSymbol> types = [];
    readonly FieldInfo data;
    readonly Dictionary<FieldInfo, VarSymbol> globalOf = [];
    readonly Dictionary<FieldInfo, FunctionSymbol> functionOf = [];
    readonly Dictionary<FieldInfo, (ArraySymbol Array, int Scale)> arrayOf = [];
    readonly Dictionary<FieldInfo, TypeSymbol> listOf = [];
    readonly Dictionary<Type, TypeSymbol> typeOf = [];
    readonly FieldInfo[] stringGlobals;
    readonly (FieldInfo Field, BlitzVector Vector)[] vectorGlobals;

    /// <summary>Emits the classes of these Types, then the program class for these globals, functions, Dim arrays and
    /// Types. Every program gets its own assembly, so two loaded programs never share a type.</summary>
    public ProgramStorage(IEnumerable<VarSymbol> globalSymbols, IEnumerable<FunctionSymbol> functionSymbols, IEnumerable<ArraySymbol> arraySymbols,
        IEnumerable<TypeSymbol> typeSymbols)
    {
        var name = "BlitzProgram" + Interlocked.Increment(ref count);
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName(name), AssemblyBuilderAccess.RunAndCollect);
        var module = assembly.DefineDynamicModule(name);

        var typeList = typeSymbols.ToList();
        foreach (var type in typeList) types[type.Name] = type;
        DefineClasses(module, typeList);

        var builder = module.DefineType("Blitz.$Program",
            TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.Class | TypeAttributes.BeforeFieldInit);
        var globalList = globalSymbols.ToList();
        var functionList = functionSymbols.ToList();
        var arrayList = arraySymbols.ToList();
        foreach (var global in globalList)
            builder.DefineField("g$" + global.Name, ClrType(global.Tag), FieldAttributes.Public);
        var delegates = new Dictionary<string, Type>();
        foreach (var function in functionList)
            builder.DefineField("f$" + function.Name, DelegateType(module, function, delegates), FieldAttributes.Public);
        foreach (var array in arrayList)
        {
            builder.DefineField("a$" + array.Name, ClrType(array.Tag).MakeArrayType(), FieldAttributes.Public);
            for (var k = 0; k < array.Rank - 1; k++)
                builder.DefineField($"a${array.Name}${k}", typeof(int), FieldAttributes.Public);
        }
        foreach (var type in typeList)
            builder.DefineField("t$" + type.Name, typeof(BlitzObjectList), FieldAttributes.Public);
        builder.DefineField("$data", typeof(BlitzData), FieldAttributes.Public);
        builder.DefineDefaultConstructor(MethodAttributes.Public);
        program = builder.CreateType();

        foreach (var global in globalList) globalOf[globals[global] = Field("g$" + global.Name)] = global;
        foreach (var function in functionList) functionOf[functions[function] = Field("f$" + function.Name)] = function;
        foreach (var array in arrayList)
        {
            arrays[array.Name] = (Field("a$" + array.Name), Enumerable.Range(0, array.Rank - 1).Select(k => Field($"a${array.Name}${k}")).ToArray());
            var (elements, scales) = arrays[array.Name];
            arrayOf[elements] = (array, -1);
            for (var k = 0; k < scales.Length; k++) arrayOf[scales[k]] = (array, k);
        }
        foreach (var type in typeList)
        {
            listOf[lists[type.Name] = Field("t$" + type.Name)] = type;
            typeOf[classes[type.Name]] = type;
        }
        data = Field("$data");
        DebugGlobals = globalList.Select(g => Global(g.Name, g.Tag, globals[g]))
            .Concat(arrayList.Select(a => Global(a.Name, a.Tag, arrays[a.Name].Elements))).ToArray();
        stringGlobals = globals.Values.Where(f => f.FieldType == typeof(string)).ToArray();
        vectorGlobals = globals.Where(g => g.Key.Tag.Vector is not null).Select(g => (g.Value, g.Key.Tag.Vector!)).ToArray();
    }

    /// <summary>A global as the debugger reads it: the value of its field in the running program's storage.</summary>
    static DebugGlobal Global(string name, TypeTag tag, FieldInfo field) =>
        new(name, tag, () => field.GetValue(ProgramState.Program));

    /// <summary>One class per Type, its fields typed by the other classes (still builders), then all created.</summary>
    void DefineClasses(ModuleBuilder module, IReadOnlyList<TypeSymbol> typeList)
    {
        var builders = typeList.ToDictionary(t => t.Name, t => module.DefineType("Blitz.T$" + t.Name,
            TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.Class | TypeAttributes.BeforeFieldInit, typeof(BlitzObject)));
        Type FieldType(TypeTag tag) => BlitzType.ClrType(tag, name => builders[name]);
        foreach (var type in typeList)
        {
            foreach (var member in type.Members)
                builders[type.Name].DefineField(member.Name, FieldType(member.Tag), FieldAttributes.Public);
            builders[type.Name].DefineDefaultConstructor(MethodAttributes.Public);
        }
        foreach (var type in typeList) classes[type.Name] = builders[type.Name].CreateType();
    }

    /// <summary>The emitted program class (Blitz.$Program), for the printer.</summary>
    internal Type ProgramClass => program;

    /// <summary>For each field of the program class, what it holds: a global, a function's delegate, a Dim array's elements
    /// (scale -1) or one of its scales (the dimension), a Type's object list. Built where the fields are defined, so
    /// nothing is read back from their names.</summary>
    internal IReadOnlyDictionary<FieldInfo, VarSymbol> GlobalOf => globalOf;
    internal IReadOnlyDictionary<FieldInfo, FunctionSymbol> FunctionOf => functionOf;
    internal IReadOnlyDictionary<FieldInfo, (ArraySymbol Array, int Scale)> ArrayOf => arrayOf;
    internal IReadOnlyDictionary<FieldInfo, TypeSymbol> ListOf => listOf;

    /// <summary>The field holding the run's Data reader.</summary>
    internal FieldInfo DataField => data;

    /// <summary>The Type each emitted class (Blitz.T$name) stands for.</summary>
    internal IReadOnlyDictionary<Type, TypeSymbol> TypeOf => typeOf;

    /// <summary>The globals, in declaration order, then the Dim arrays (a Dim array's type is its element type), each with
    /// the field of the program class that holds it: what the debugger shows.</summary>
    internal IReadOnlyList<DebugGlobal> DebugGlobals { get; }

    FieldInfo Field(string name) => program.GetField(name) ?? throw new InvalidOperationException($"emitted field {name} not found");

    Type ClrType(TypeTag tag) => BlitzType.ClrType(tag, ObjectClass);

    /// <summary>The delegate type of a function: its parameters, then its result, as CLR types. Up to 16 parameters this is
    /// a Func; beyond, a delegate type is emitted into this program's module (one per signature), because the one
    /// Expression.GetDelegateType would make lives in a shared assembly that cannot refer to the program's Type classes
    /// (they are collectible).</summary>
    Type DelegateType(ModuleBuilder module, FunctionSymbol function, Dictionary<string, Type> made)
    {
        var parameters = function.Parameters.Select(p => ClrType(BlitzType.Normalize(p.Tag))).ToArray();
        var result = ClrType(BlitzType.Normalize(function.ReturnTag));
        if (Ex.TryGetFuncType([.. parameters, result], out var func))
            return func;
        var key = string.Join(",", parameters.Append(result).Select(t => t.FullName));
        if (made.TryGetValue(key, out var type))
            return type;
        var builder = module.DefineType("Blitz.D$" + made.Count,
            TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.AutoClass, typeof(MulticastDelegate));
        builder.DefineConstructor(MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName | MethodAttributes.RTSpecialName,
            CallingConventions.Standard, [typeof(object), typeof(IntPtr)]).SetImplementationFlags(MethodImplAttributes.Runtime);
        builder.DefineMethod("Invoke", MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.NewSlot | MethodAttributes.Virtual,
            result, parameters).SetImplementationFlags(MethodImplAttributes.Runtime);
        return made[key] = builder.CreateType();
    }

    /// <summary>The running program's instance: a plain static read and a cast (no helper call, no tree constant).</summary>
    Ex Instance => Ex.Convert(Ex.Field(null, RuntimeMembers.Program), program);

    public Type ObjectClass(string typeName) =>
        classes.TryGetValue(typeName, out var type) ? type : throw new InvalidOperationException($"type '{typeName}' has no class");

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

    public Ex TypeList(TypeSymbol type) =>
        lists.TryGetValue(type.Name, out var field) ? Ex.Field(Instance, field) : throw new InvalidOperationException($"type '{type.Name}' has no list");

    public Ex ObjectField(Ex obj, TypeSymbol type, FieldSymbol field) =>
        Ex.Field(obj, ObjectClass(type.Name).GetField(field.Name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            ?? throw new InvalidOperationException($"field '{field.Name}' of '{type.Name}' not emitted"));

    /// <summary>A new object of the Type's class (_bbObjNew): ints 0, floats 0.0, strings "", objects Null, each Blitz
    /// array field new elements.</summary>
    public Ex NewObject(TypeSymbol type)
    {
        var cls = ObjectClass(type.Name);
        var bindings = new List<MemberBinding>();
        foreach (var member in type.Members)
        {
            var field = cls.GetField(member.Name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)!;
            if (field.FieldType == typeof(string)) bindings.Add(Ex.Bind(field, Ex.Constant("")));
            else if (member.Tag.Vector is { } vector)
                bindings.Add(Ex.Bind(field, Ex.Call(RuntimeMembers.NewArray(ClrType(vector.Element)), Ex.Constant(vector.Length))));
        }
        return bindings.Count == 0 ? Ex.New(cls) : Ex.MemberInit(Ex.New(cls), bindings);
    }

    /// <summary>A new program instance for a run: every global 0, 0.0, "" or Null and every Blitz array global new, every
    /// Dim array empty, every function bound to its compiled delegate, a Data reader over <paramref name="dataValues"/> at
    /// its first value, and every Type's list empty, all sharing the run's new object handles.</summary>
    public object NewInstance(IReadOnlyDictionary<FunctionSymbol, Delegate> code, object[] dataValues)
    {
        var instance = Activator.CreateInstance(program)!;
        foreach (var field in stringGlobals) field.SetValue(instance, "");
        foreach (var (field, vector) in vectorGlobals) field.SetValue(instance, NewVector(vector));
        foreach (var (function, field) in functions) field.SetValue(instance, code[function]);
        foreach (var (elements, _) in arrays.Values) elements.SetValue(instance, System.Array.CreateInstance(elements.FieldType.GetElementType()!, 0));
        data.SetValue(instance, new BlitzData(dataValues));
        var handles = new BlitzObjectHandles();
        foreach (var list in lists.Values) list.SetValue(instance, new BlitzObjectList(handles));
        return instance;
    }

    /// <summary>The elements of a new Blitz array (basic.cpp _bbVecAlloc): all 0, 0.0, "" or Null.</summary>
    object NewVector(BlitzVector vector) =>
        RuntimeMembers.NewArray(ClrType(vector.Element)).Invoke(null, [vector.Length])!;
}
