// Milestone 1, Task A1 spike: where does compiled Blitz code keep program state?
//   Approach 1: shared static tables (int[]/float[]/string[] slots, Delegate[] functions, generic objects with field arrays).
//   Approach 2: a per-program type emitted with Reflection.Emit (static fields, real classes per Blitz Type); code stays
//               in expression trees compiled with LambdaExpression.Compile().
// Throwaway code. Hand-builds expression trees; parses nothing.
// Run: dotnet run -c Release --project spikes/StorageSpike [-- options]
//   --cpu N   pin to logical CPU N (the report's numbers: --cpu 12, a performance core)
//   quick     smaller iteration counts
//   dense     case 1b only, interleaved rounds, plus a C# static int[] variant
//   disasm    compile/call each benchmark shape once; use with DOTNET_JitDisasm=<lambda name> and DOTNET_JitStdOutFile
using System.Diagnostics;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using static System.Linq.Expressions.Expression;

namespace StorageSpike;

// ======================================================================
// Runtime pieces shared by both approaches
// ======================================================================

/// <summary>Base of every Blitz object: per-type list links and the Deleted flag.</summary>
public class BlitzObject
{
    public BlitzObject? Prev, Next;
    public bool Deleted;
}

/// <summary>Approach 1's object: one generic class, fields in typed arrays (nulled on Delete).</summary>
public sealed class GenericObject : BlitzObject
{
    public int[]? I;
    public float[]? F;
    public string[]? S;
}

/// <summary>The per-type object list.</summary>
public sealed class BlitzType
{
    public BlitzObject? First, Last;
}

/// <summary>Stand-in for Bolt.Blitz's BlitzRuntime: Current is an AsyncLocal, as in the product.</summary>
public sealed class BlitzRuntime
{
    public int Seed = 0x5A;
    static readonly AsyncLocal<BlitzRuntime?> current = new();
    public static BlitzRuntime Current => current.Value ?? throw new InvalidOperationException("No Blitz program is running.");
    public static void SetCurrent(BlitzRuntime? rt) => current.Value = rt;
}

/// <summary>Built-in "commands": static C# methods taking the runtime first.</summary>
public static class Commands
{
    public static int Trivial(BlitzRuntime rt, int x) => x ^ rt.Seed;

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    public static int TrivialNoInline(BlitzRuntime rt, int x) => x ^ rt.Seed;
}

public static class Rt
{
    /// <summary>Plain C# static slot for the running runtime (question 1).</summary>
    public static BlitzRuntime Runtime = null!;

    /// <summary>Per-thread slot for the running runtime (question 1): parallel tests on different threads would not collide.</summary>
    [ThreadStatic] public static BlitzRuntime? RuntimeTls;

    /// <summary>The running program's emitted program object (approach 2, instance-field variant).</summary>
    public static object ProgramInstance = null!;

    // C# static delegate slots for the "command called inside a Blitz function" variants of question 1.
    public static Func<int, int> W1 = null!;
    public static Func<BlitzRuntime, int, int> W2 = null!;

    public static string Str(int i) => i.ToString(CultureInfo.InvariantCulture);
    public static int Len(string s) => s.Length;

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static T ObjectDoesNotExist<T>() => throw new InvalidOperationException("Object does not exist");

    public static T Link<T>(BlitzType t, T o) where T : BlitzObject
    {
        o.Prev = t.Last;
        if (t.Last is null) t.First = o; else t.Last.Next = o;
        t.Last = o;
        return o;
    }

    public static GenericObject NewGeneric(BlitzType t, int ints, int floats, int strs) =>
        Link(t, new GenericObject { I = new int[ints], F = new float[floats], S = Enumerable.Repeat("", strs).ToArray() });

    public static void Delete(BlitzObject o)
    {
        o.Deleted = true;
        if (o is GenericObject g) { g.I = null; g.F = null; g.S = null; }
    }
}

/// <summary>Approach 1's shared tables. One program per process: a Storage1 points these at its own arrays.</summary>
public static class Tables
{
    public static int[] Ints = [];
    public static float[] Floats = [];
    public static string[] Strs = [];
    public static Delegate[] Fns = [];
    public static BlitzType[] Types = [];
}

// ======================================================================
// Program shape and the two storages behind one interface
// ======================================================================

/// <summary>Resolves a type in the program's terms: given "object type name -> CLR type", returns the CLR type.</summary>
public delegate Type TypeSpec(Func<string, Type> objType);

public sealed class Shape
{
    public static TypeSpec Of<T>() => _ => typeof(T);
    public static TypeSpec Obj(string name) => r => r(name);

    public readonly List<(string Name, TypeSpec Type)> Globals = [];
    public readonly List<(string Name, List<(string Name, TypeSpec Type)> Fields)> Types = [];
    public readonly List<(string Name, TypeSpec Delegate)> Functions = [];
}

/// <summary>"Give me the expression for global X / field F of type T / function F" (the spec's IStorage).</summary>
public interface IStorage
{
    string Tag { get; }
    Type ObjType(string type);
    Expression Global(string name);
    /// <summary>Field of a Blitz object held in a lambda-level variable.</summary>
    Expression Field(ParameterExpression obj, string type, string field);
    Expression New(string type);
    Expression TypeList(string type);
    Expression Function(string name);
    void SetFunction(string name, Delegate d);
    Type DelegateType(string name);
    /// <summary>Point any shared slots at this storage (only one program runs at a time).</summary>
    void Activate();
}

public sealed class Storage1 : IStorage
{
    static readonly FieldInfo IntsF = typeof(Tables).GetField(nameof(Tables.Ints))!;
    static readonly FieldInfo FloatsF = typeof(Tables).GetField(nameof(Tables.Floats))!;
    static readonly FieldInfo StrsF = typeof(Tables).GetField(nameof(Tables.Strs))!;
    static readonly FieldInfo FnsF = typeof(Tables).GetField(nameof(Tables.Fns))!;
    static readonly FieldInfo TypesF = typeof(Tables).GetField(nameof(Tables.Types))!;
    static readonly MethodInfo NewGenericM = typeof(Rt).GetMethod(nameof(Rt.NewGeneric))!;

    readonly Dictionary<string, (Type T, int Slot)> globals = [];
    readonly Dictionary<string, (int Index, int Ints, int Floats, int Strs, Dictionary<string, (char Kind, int K)> Fields)> types = [];
    readonly Dictionary<string, (int Slot, Type D)> fns = [];
    readonly int[] ints; readonly float[] floats; readonly string[] strs; readonly Delegate[] delegates; readonly BlitzType[] lists;

    public string Tag => "A1 tables";

    public Storage1(Shape shape)
    {
        int ni = 0, nf = 0, ns = 0;
        foreach (var (name, spec) in shape.Globals)
        {
            var t = spec(ObjType);
            int slot = t == typeof(int) ? ni++ : t == typeof(float) ? nf++ : t == typeof(string) ? ns++ : throw new NotSupportedException(t.Name);
            globals[name] = (t, slot);
        }
        foreach (var (name, fields) in shape.Types)
        {
            int ti = 0, tf = 0, ts = 0;
            var map = new Dictionary<string, (char, int)>();
            foreach (var (fname, spec) in fields)
            {
                var t = spec(ObjType);
                map[fname] = t == typeof(int) ? ('I', ti++) : t == typeof(float) ? ('F', tf++) : t == typeof(string) ? ('S', ts++) : throw new NotSupportedException(t.Name);
            }
            types[name] = (types.Count, ti, tf, ts, map);
        }
        foreach (var (name, spec) in shape.Functions) fns[name] = (fns.Count, spec(ObjType));
        ints = new int[ni]; floats = new float[nf]; strs = Enumerable.Repeat("", ns).ToArray();
        delegates = new Delegate[fns.Count];
        lists = types.Select(_ => new BlitzType()).ToArray();
        Activate();
    }

    public void Activate()
    {
        Tables.Ints = ints; Tables.Floats = floats; Tables.Strs = strs; Tables.Fns = delegates; Tables.Types = lists;
    }

    public Type ObjType(string type) => typeof(GenericObject);

    public Expression Global(string name)
    {
        var (t, slot) = globals[name];
        var table = t == typeof(int) ? IntsF : t == typeof(float) ? FloatsF : StrsF;
        return ArrayAccess(Expression.Field(null, table), Constant(slot));
    }

    public Expression Field(ParameterExpression obj, string type, string field)
    {
        var (kind, k) = types[type].Fields[field];
        return ArrayAccess(Expression.Field(obj, kind.ToString()), Constant(k));
    }

    public Expression New(string type)
    {
        var t = types[type];
        return Call(NewGenericM, TypeList(type), Constant(t.Ints), Constant(t.Floats), Constant(t.Strs));
    }

    public Expression TypeList(string type) => ArrayIndex(Expression.Field(null, TypesF), Constant(types[type].Index));
    public Expression Function(string name) => Convert(ArrayIndex(Expression.Field(null, FnsF), Constant(fns[name].Slot)), fns[name].D);
    public void SetFunction(string name, Delegate d) => delegates[fns[name].Slot] = d;
    public Type DelegateType(string name) => fns[name].D;
}

/// <summary>Approach 2: one emitted static class per program, one emitted class per Blitz Type. No method bodies
/// are emitted except the default constructors DefineDefaultConstructor generates.</summary>
public sealed class Storage2 : IStorage
{
    static readonly FieldInfo DeletedF = typeof(BlitzObject).GetField(nameof(BlitzObject.Deleted))!;
    static readonly MethodInfo LinkM = typeof(Rt).GetMethod(nameof(Rt.Link))!;
    static readonly MethodInfo ThrowM = typeof(Rt).GetMethod(nameof(Rt.ObjectDoesNotExist))!;
    static int count;

    public readonly AssemblyBuilder Assembly;
    public readonly Type Program;
    readonly Dictionary<string, Type> objTypes = [];
    readonly Dictionary<string, List<FieldInfo>> stringFields = [];
    readonly bool checkDeleted;
    readonly bool uncheckedCast;
    readonly object? instance; // instance mode: the one program object, reached through Rt.ProgramInstance

    static readonly FieldInfo ProgramInstanceF = typeof(Rt).GetField(nameof(Rt.ProgramInstance))!;
    static readonly MethodInfo UnsafeAsM = typeof(Unsafe).GetMethods().Single(m => m.Name == nameof(Unsafe.As) && m.GetGenericArguments().Length == 1);

    public string Tag { get; }

    /// <param name="instanceFields">false: globals are static fields of the emitted program class. true: they are instance
    /// fields of one emitted program object, held in the C# static Rt.ProgramInstance (typed object, read through Unsafe.As).</param>
    /// <param name="uncheckedCast">instance mode only: read the program object with Unsafe.As (no type check) instead of a cast.</param>
    public Storage2(Shape shape, bool collectible, bool checkDeleted, string? tag = null, bool instanceFields = false, bool uncheckedCast = false)
    {
        this.checkDeleted = checkDeleted;
        this.uncheckedCast = uncheckedCast;
        Tag = tag ?? $"A2 {(collectible ? "RunAndCollect" : "Run")}{(instanceFields ? (uncheckedCast ? " object (Unsafe.As)" : " object (cast)") : "")}{(checkDeleted ? " +Deleted check" : "")}";
        var name = $"BlitzProgram{Interlocked.Increment(ref count)}";
        Assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName(name),
            collectible ? AssemblyBuilderAccess.RunAndCollect : AssemblyBuilderAccess.Run);
        var module = Assembly.DefineDynamicModule(name);

        // Blitz Types first: classes deriving from BlitzObject with real public fields. Fields may refer to any Blitz Type,
        // including the type itself or one not created yet (mutual references).
        var builders = shape.Types.ToDictionary(t => t.Name, t => module.DefineType("Blitz.T_" + t.Name,
            TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.Class | TypeAttributes.BeforeFieldInit, typeof(BlitzObject)));
        foreach (var (tname, fields) in shape.Types)
        {
            var tb = builders[tname];
            foreach (var (fname, spec) in fields)
                tb.DefineField(fname, spec(n => builders[n]), FieldAttributes.Public);
            tb.DefineDefaultConstructor(MethodAttributes.Public);
        }
        // Create every type before inspecting any field: a field typed by a not-yet-created type cannot be loaded
        // (TypeLoadException from FieldInfo.FieldType) until that type is created too.
        foreach (var (tname, _) in shape.Types) objTypes[tname] = builders[tname].CreateType();
        foreach (var (tname, _) in shape.Types)
            stringFields[tname] = objTypes[tname].GetFields().Where(f => f.FieldType == typeof(string)).ToList();

        // The program class: a static field per global, per function delegate, per type list, plus the runtime slot.
        var pb = module.DefineType("Blitz.Program", instanceFields
            ? TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.Class | TypeAttributes.BeforeFieldInit
            : TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed | TypeAttributes.Class | TypeAttributes.BeforeFieldInit);
        var fa = FieldAttributes.Public | (instanceFields ? 0 : FieldAttributes.Static);
        foreach (var (gname, spec) in shape.Globals) pb.DefineField(gname, spec(ObjType), fa);
        foreach (var (fname, spec) in shape.Functions) pb.DefineField(fname, spec(ObjType), fa);
        foreach (var (tname, _) in shape.Types) pb.DefineField("__type_" + tname, typeof(BlitzType), fa);
        pb.DefineField("__runtime", typeof(BlitzRuntime), fa);
        if (instanceFields) pb.DefineDefaultConstructor(MethodAttributes.Public);
        Program = pb.CreateType();
        RuntimeHelpers.RunClassConstructor(Program.TypeHandle);
        if (instanceFields) instance = Activator.CreateInstance(Program);

        // Initial values (Blitz strings start as "", type lists exist), set by reflection once.
        foreach (var (gname, spec) in shape.Globals)
            if (spec(ObjType) == typeof(string)) StaticField(gname).SetValue(instance, "");
        foreach (var (tname, _) in shape.Types) StaticField("__type_" + tname).SetValue(instance, new BlitzType());
        Activate();
    }

    public void Activate()
    {
        if (instance is not null) Rt.ProgramInstance = instance;
    }

    Expression? Target => instance is null ? null
        : uncheckedCast ? Call(UnsafeAsM.MakeGenericMethod(Program), Expression.Field(null, ProgramInstanceF))
        : Convert(Expression.Field(null, ProgramInstanceF), Program);

    public Type ObjType(string type) => objTypes[type];
    public FieldInfo StaticField(string name) => Program.GetField(name) ?? throw new KeyNotFoundException(name);
    public Expression Global(string name) => Expression.Field(Target, StaticField(name));

    public Expression Field(ParameterExpression obj, string type, string field)
    {
        var t = objTypes[type];
        Expression target = checkDeleted
            ? Condition(Expression.Field(obj, DeletedF), Call(ThrowM.MakeGenericMethod(t)), obj, t)
            : obj;
        return Expression.Field(target, t.GetField(field)!);
    }

    public Expression New(string type)
    {
        var t = objTypes[type];
        var tmp = Variable(t, "__new"); // setup-only helper; inner-block temp is fine here (no Goto across it)
        var body = new List<Expression> { Assign(tmp, Call(LinkM.MakeGenericMethod(t), TypeList(type), Expression.New(t))) };
        foreach (var f in stringFields[type]) body.Add(Assign(Expression.Field(tmp, f), Constant("")));
        body.Add(tmp);
        return Block(t, [tmp], body);
    }

    public Expression TypeList(string type) => Expression.Field(Target, StaticField("__type_" + type));
    public Expression Function(string name) => Expression.Field(Target, StaticField(name));
    public void SetFunction(string name, Delegate d) => StaticField(name).SetValue(instance, d);
    public Type DelegateType(string name) => StaticField(name).FieldType;
    public void SetRuntime(BlitzRuntime rt) => StaticField("__runtime").SetValue(instance, rt);
}

// ======================================================================
// Benchmarks: each tree is built once against IStorage, so only storage differs
// ======================================================================

public sealed class CsSolo : BlitzObject { public int x, y; public float f; }
public sealed class CsEnemy : BlitzObject { public int x; public float f; public string name = ""; }

// C# baselines are [AggressiveOptimization]: compiled lambdas are DynamicMethods, which the JIT compiles fully optimised
// at once (no tiering, no PGO). Without the attribute, short baselines spend most of their runs in tier-0/OSR code.
public static class Bench
{
    public static int Sink;
    public const int GIters = 20_000_000;   // x 5 ops = 100M
    public const int Calls = 20_000_000;
    public const int EachObjects = 1000, EachPasses = 20_000; // 20M object visits
    public const int StrInner = 100, StrOuter = 20_000;       // 2M concatenations

    public static Shape MakeShape()
    {
        var s = new Shape();
        s.Globals.AddRange([("a", Shape.Of<int>()), ("c", Shape.Of<int>()), ("f", Shape.Of<float>()),
            ("d0", Shape.Of<int>()), ("d1", Shape.Of<int>()), ("d2", Shape.Of<int>()), ("d3", Shape.Of<int>()), ("d4", Shape.Of<int>()),
            ("s", Shape.Of<string>()), ("total", Shape.Of<int>()), ("counter", Shape.Of<int>())]);
        s.Types.Add(("Solo", [("x", Shape.Of<int>()), ("y", Shape.Of<int>()), ("f", Shape.Of<float>())]));
        s.Types.Add(("Enemy", [("x", Shape.Of<int>()), ("f", Shape.Of<float>()), ("name", Shape.Of<string>())]));
        s.Functions.Add(("Mix", Shape.Of<Func<int, float, string, float>>()));
        s.Functions.Add(("Tick", Shape.Of<Func<int>>()));
        s.Functions.Add(("Bump", Shape.Of<Func<int>>()));
        return s;
    }

    static readonly MethodInfo StrM = typeof(Rt).GetMethod(nameof(Rt.Str))!;
    static readonly MethodInfo LenM = typeof(Rt).GetMethod(nameof(Rt.Len))!;
    static readonly MethodInfo ConcatM = typeof(string).GetMethod(nameof(string.Concat), [typeof(string), typeof(string)])!;
    static readonly FieldInfo NextF = typeof(BlitzObject).GetField(nameof(BlitzObject.Next))!;

    public static double Median(double[] xs) => xs.OrderBy(v => v).ElementAt(xs.Length / 2);

    /// <summary>First call, one more warm-up call, then 5 timed runs.</summary>
    public static (double First, double Median, double[] Runs) Time(Func<int> run, int warmups = 2, int runs = 5)
    {
        var sw = Stopwatch.StartNew();
        int sink = run();
        double first = sw.Elapsed.TotalMilliseconds;
        for (int w = 1; w < warmups; w++) sink ^= run();
        var list = new double[runs];
        for (int r = 0; r < runs; r++)
        {
            sw.Restart();
            sink ^= run();
            list[r] = sw.Elapsed.TotalMilliseconds;
        }
        Sink ^= sink;
        return (first, Median(list), list);
    }

    /// <summary>For v = from To to, limit evaluated once; limit variable declared by the caller at lambda level.</summary>
    public static Expression ForTo(ParameterExpression v, ParameterExpression limit, Expression from, Expression to, params Expression[] body)
    {
        var brk = Label("for_end");
        return Block(
            Assign(v, from), Assign(limit, to),
            Loop(Block(
                IfThen(GreaterThan(v, limit), Break(brk)),
                Block(body),
                Assign(v, Add(v, Constant(1)))), brk));
    }

    static string Tag(IStorage st) => st.Tag.Replace(' ', '_').Replace("+", "").Replace("RunAndCollect", "Collect");

    // ---------------- Case 1: globals, a = a + i : c = c + (a And 255) : f = f * 0.999 + 1.0 ----------------
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    public static int CsGlobalsLocals(int n)
    {
        int a = 0, c = 0; float f = 0;
        for (int i = 1; i <= n; i++) { a = a + i; c = c + (a & 255); f = f * 0.999f + 1.0f; }
        return a + c + (int)f;
    }

    static int sa, sc; static float sf;
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    public static int CsGlobalsStatics(int n)
    {
        sa = 0; sc = 0; sf = 0;
        for (int i = 1; i <= n; i++) { sa = sa + i; sc = sc + (sa & 255); sf = sf * 0.999f + 1.0f; }
        return sa + sc + (int)sf;
    }

    public static Func<int, int> Globals(IStorage st)
    {
        var n = Parameter(typeof(int), "n");
        var i = Variable(typeof(int), "i");
        var lim = Variable(typeof(int), "lim");
        var (a, c, f) = (st.Global("a"), st.Global("c"), st.Global("f"));
        return Lambda<Func<int, int>>(Block(typeof(int), [i, lim],
            Assign(a, Constant(0)), Assign(c, Constant(0)), Assign(f, Constant(0f)),
            ForTo(i, lim, Constant(1), n,
                Assign(a, Add(a, i)),
                Assign(c, Add(c, And(a, Constant(255)))),
                Assign(f, Add(Multiply(f, Constant(0.999f)), Constant(1.0f)))),
            Add(Add(a, c), Convert(f, typeof(int)))), "Globals_" + Tag(st), [n]).Compile();
    }

    // ---------------- Case 1b: dense integer globals, d0 = d0 + i : d1 = d1 Xor d0 : d2 = d2 + d1 : d3 = d3 - i : d4 = d4 Xor d2 ----------------
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    public static int CsDenseLocals(int n)
    {
        int a = 0, b = 0, c = 0, d = 0, e = 0;
        for (int i = 1; i <= n; i++) { a += i; b ^= a; c += b; d -= i; e ^= c; }
        return a + b + c + d + e;
    }

    static int s0, s1, s2, s3, s4;
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    public static int CsDenseStatics(int n)
    {
        s0 = s1 = s2 = s3 = s4 = 0;
        for (int i = 1; i <= n; i++) { s0 += i; s1 ^= s0; s2 += s1; s3 -= i; s4 ^= s2; }
        return s0 + s1 + s2 + s3 + s4;
    }

    static int[] slots = new int[16];
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    public static int CsDenseArray(int n)
    {
        var t = slots;
        t[2] = t[3] = t[4] = t[5] = t[6] = 0;
        for (int i = 1; i <= n; i++) { slots[2] += i; slots[3] ^= slots[2]; slots[4] += slots[3]; slots[5] -= i; slots[6] ^= slots[4]; }
        return t[2] + t[3] + t[4] + t[5] + t[6];
    }

    public static Func<int, int> Dense(IStorage st)
    {
        var n = Parameter(typeof(int), "n");
        var i = Variable(typeof(int), "i");
        var lim = Variable(typeof(int), "lim");
        var d = Enumerable.Range(0, 5).Select(k => st.Global("d" + k)).ToArray();
        return Lambda<Func<int, int>>(Block(typeof(int), [i, lim],
            Block(d.Select(x => (Expression)Assign(x, Constant(0)))),
            ForTo(i, lim, Constant(1), n,
                Assign(d[0], Add(d[0], i)),
                Assign(d[1], ExclusiveOr(d[1], d[0])),
                Assign(d[2], Add(d[2], d[1])),
                Assign(d[3], Subtract(d[3], i)),
                Assign(d[4], ExclusiveOr(d[4], d[2]))),
            Add(Add(Add(Add(d[0], d[1]), d[2]), d[3]), d[4])), "Dense_" + Tag(st), [n]).Compile();
    }

    // ---------------- Case 2a: one object in a local, e\x = e\x + i : e\y = e\y + (e\x And 255) : e\f = e\f * 0.999 + 1 ----------------
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    public static int CsSoloObj(int n)
    {
        var e = new CsSolo();
        for (int i = 1; i <= n; i++) { e.x = e.x + i; e.y = e.y + (e.x & 255); e.f = e.f * 0.999f + 1.0f; }
        return e.x + e.y + (int)e.f;
    }

    public static Func<int, int> Solo(IStorage st)
    {
        var n = Parameter(typeof(int), "n");
        var i = Variable(typeof(int), "i");
        var lim = Variable(typeof(int), "lim");
        var e = Variable(st.ObjType("Solo"), "e");
        Expression F(string f) => st.Field(e, "Solo", f);
        return Lambda<Func<int, int>>(Block(typeof(int), [i, lim, e],
            Assign(e, st.New("Solo")),
            ForTo(i, lim, Constant(1), n,
                Assign(F("x"), Add(F("x"), i)),
                Assign(F("y"), Add(F("y"), And(F("x"), Constant(255)))),
                Assign(F("f"), Add(Multiply(F("f"), Constant(0.999f)), Constant(1.0f)))),
            Add(Add(F("x"), F("y")), Convert(F("f"), typeof(int)))), "Solo_" + Tag(st), [n]).Compile();
    }

    // ---------------- Case 2b: For e = Each Enemy : e\x = e\x + 1 : t = t + e\x + Len(e\name) : e\f = e\f + 1.0 : Next ----------------
    static readonly BlitzType csEnemies = new();

    public static void CsMakeEnemies()
    {
        for (int k = 0; k < EachObjects; k++) Rt.Link(csEnemies, new CsEnemy { name = Rt.Str(k) });
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    public static int CsEach(int passes)
    {
        int t = 0;
        float last = 0;
        for (int p = 1; p <= passes; p++)
            for (var e = (CsEnemy?)csEnemies.First; e is not null; e = (CsEnemy?)e.Next)
            {
                e.x = e.x + 1;
                t = t + e.x + Rt.Len(e.name);
                e.f = e.f + 1.0f;
                last = e.f;
            }
        return t + (int)last;
    }

    public static Action MakeEnemies(IStorage st)
    {
        var k = Variable(typeof(int), "k");
        var lim = Variable(typeof(int), "lim");
        var e = Variable(st.ObjType("Enemy"), "e");
        return Lambda<Action>(Block([k, lim, e],
            ForTo(k, lim, Constant(0), Constant(EachObjects - 1),
                Assign(e, st.New("Enemy")),
                Assign(st.Field(e, "Enemy", "name"), Call(StrM, k))))).Compile();
    }

    public static Func<int, int> Each(IStorage st)
    {
        var t = st.ObjType("Enemy");
        var passes = Parameter(typeof(int), "passes");
        var p = Variable(typeof(int), "p");
        var lim = Variable(typeof(int), "lim");
        var tot = Variable(typeof(int), "t");
        var last = Variable(typeof(float), "last");
        var e = Variable(t, "e");
        var brk = Label("each_end");
        Expression F(string f) => st.Field(e, "Enemy", f);
        return Lambda<Func<int, int>>(Block(typeof(int), [p, lim, tot, last, e],
            ForTo(p, lim, Constant(1), passes,
                Assign(e, Convert(Field(st.TypeList("Enemy"), nameof(BlitzType.First)), t)),
                Loop(Block(
                    IfThen(Equal(e, Constant(null, t)), Break(brk)),
                    Assign(F("x"), Add(F("x"), Constant(1))),
                    Assign(tot, Add(Add(tot, F("x")), Call(LenM, F("name")))),
                    Assign(F("f"), Add(F("f"), Constant(1.0f))),
                    Assign(last, F("f")),
                    Assign(e, Convert(Field(e, NextF), t))), brk)),
            Add(tot, Convert(last, typeof(int)))), "Each_" + Tag(st), [passes]).Compile();
    }

    // ---------------- Case 3: calls. Mix#(a%, b#, s$) = b + a + Len(s) ; Tick%() = 3 ----------------
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)] public static float CsMix(int a, float b, string s) => b + a + Rt.Len(s);
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)] public static int CsTick() => 3;
    public static Func<int, float, string, float> CsMixD = CsMix;
    public static Func<int> CsTickD = CsTick;

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    public static int CsMixLoop(int n) { float f = 0; for (int i = 1; i <= n; i++) f = f + CsMix(i, 0.5f, "abc"); return (int)f; }
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    public static int CsMixLoopDelegate(int n) { float f = 0; for (int i = 1; i <= n; i++) f = f + CsMixD(i, 0.5f, "abc"); return (int)f; }
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    public static int CsTickLoop(int n) { int t = 0; for (int i = 1; i <= n; i++) t = t + CsTick(); return t; }
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    public static int CsTickLoopDelegate(int n) { int t = 0; for (int i = 1; i <= n; i++) t = t + CsTickD(); return t; }

    public static void DefineFunctions(IStorage st)
    {
        var a = Parameter(typeof(int), "a");
        var b = Parameter(typeof(float), "b");
        var s = Parameter(typeof(string), "s");
        st.SetFunction("Mix", Lambda<Func<int, float, string, float>>(
            Add(Add(b, Convert(a, typeof(float))), Convert(Call(LenM, s), typeof(float))), "Mix_" + Tag(st), [a, b, s]).Compile());
        st.SetFunction("Tick", Lambda<Func<int>>(Constant(3), "Tick_" + Tag(st), []).Compile());
        var counter = st.Global("counter");
        st.SetFunction("Bump", Lambda<Func<int>>(Block(Assign(counter, Add(counter, Constant(1))), counter), "Bump_" + Tag(st), []).Compile());
    }

    // ---------------- Case 3c (extra): Bump%() : counter = counter + 1 : Return counter  (a global touched inside a small function) ----------------
    static int csCounter;
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)] public static int CsBump() { csCounter = csCounter + 1; return csCounter; }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    public static int CsBumpLoop(int n) { csCounter = 0; int t = 0; for (int i = 1; i <= n; i++) t = t ^ CsBump(); return t; }

    public static Func<int, int> BumpLoop(IStorage st)
    {
        var n = Parameter(typeof(int), "n");
        var i = Variable(typeof(int), "i");
        var lim = Variable(typeof(int), "lim");
        var t = Variable(typeof(int), "t");
        return Lambda<Func<int, int>>(Block(typeof(int), [i, lim, t],
            Assign(st.Global("counter"), Constant(0)),
            ForTo(i, lim, Constant(1), n, Assign(t, ExclusiveOr(t, Invoke(st.Function("Bump"))))),
            t), "BumpLoop_" + Tag(st), [n]).Compile();
    }

    public static Func<int, int> MixLoop(IStorage st)
    {
        var n = Parameter(typeof(int), "n");
        var i = Variable(typeof(int), "i");
        var lim = Variable(typeof(int), "lim");
        var f = Variable(typeof(float), "f");
        return Lambda<Func<int, int>>(Block(typeof(int), [i, lim, f],
            ForTo(i, lim, Constant(1), n,
                Assign(f, Add(f, Invoke(st.Function("Mix"), i, Constant(0.5f), Constant("abc"))))),
            Convert(f, typeof(int))), "MixLoop_" + Tag(st), [n]).Compile();
    }

    public static Func<int, int> TickLoop(IStorage st)
    {
        var n = Parameter(typeof(int), "n");
        var i = Variable(typeof(int), "i");
        var lim = Variable(typeof(int), "lim");
        var t = Variable(typeof(int), "t");
        return Lambda<Func<int, int>>(Block(typeof(int), [i, lim, t],
            ForTo(i, lim, Constant(1), n, Assign(t, Add(t, Invoke(st.Function("Tick"))))),
            t), "TickLoop_" + Tag(st), [n]).Compile();
    }

    // ---------------- Case 4: strings. For o : s = "" : For i = 1 To 100 : s = s + Str(i) : Next : total = total + Len(s) : Next ----------------
    static string cs = "";
    static int ctotal;
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    public static int CsStrings(int outer)
    {
        ctotal = 0;
        for (int o = 1; o <= outer; o++)
        {
            cs = "";
            for (int i = 1; i <= StrInner; i++) cs = cs + Rt.Str(i);
            ctotal = ctotal + Rt.Len(cs);
        }
        return ctotal;
    }

    public static Func<int, int> Strings(IStorage st)
    {
        var outer = Parameter(typeof(int), "outer");
        var o = Variable(typeof(int), "o");
        var lo = Variable(typeof(int), "lo");
        var i = Variable(typeof(int), "i");
        var li = Variable(typeof(int), "li");
        var (s, total) = (st.Global("s"), st.Global("total"));
        return Lambda<Func<int, int>>(Block(typeof(int), [o, lo, i, li],
            Assign(total, Constant(0)),
            ForTo(o, lo, Constant(1), outer,
                Assign(s, Constant("")),
                ForTo(i, li, Constant(1), Constant(StrInner), Assign(s, Call(ConcatM, s, Call(StrM, i)))),
                Assign(total, Add(total, Call(LenM, s)))),
            total), "Strings_" + Tag(st), [outer]).Compile();
    }

    // ---------------- Question 1: passing the runtime to a command, 20M calls ----------------
    public static readonly MethodInfo TrivialM = typeof(Commands).GetMethod(nameof(Commands.Trivial))!;
    public static readonly MethodInfo TrivialNoInlineM = typeof(Commands).GetMethod(nameof(Commands.TrivialNoInline))!;
    public static readonly FieldInfo RtRuntimeF = typeof(Rt).GetField(nameof(Rt.Runtime))!;
    public static readonly PropertyInfo CurrentP = typeof(BlitzRuntime).GetProperty(nameof(BlitzRuntime.Current))!;

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    public static int CsCmdLocal(BlitzRuntime rt, int n, bool ni)
    {
        int s = 0;
        if (ni) for (int i = 1; i <= n; i++) s += Commands.TrivialNoInline(rt, i);
        else for (int i = 1; i <= n; i++) s += Commands.Trivial(rt, i);
        return s;
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    public static int CsCmdStatic(int n, bool ni)
    {
        int s = 0;
        if (ni) for (int i = 1; i <= n; i++) s += Commands.TrivialNoInline(Rt.Runtime, i);
        else for (int i = 1; i <= n; i++) s += Commands.Trivial(Rt.Runtime, i);
        return s;
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    public static int CsCmdTls(int n, bool ni)
    {
        int s = 0;
        if (ni) for (int i = 1; i <= n; i++) s += Commands.TrivialNoInline(Rt.RuntimeTls!, i);
        else for (int i = 1; i <= n; i++) s += Commands.Trivial(Rt.RuntimeTls!, i);
        return s;
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    public static int CsCmdAsyncLocal(int n, bool ni)
    {
        int s = 0;
        if (ni) for (int i = 1; i <= n; i++) s += Commands.TrivialNoInline(BlitzRuntime.Current, i);
        else for (int i = 1; i <= n; i++) s += Commands.Trivial(BlitzRuntime.Current, i);
        return s;
    }

    /// <summary>Main loop calling the command directly; rt comes from <paramref name="rtExpr"/> (or the lambda parameter when null).</summary>
    public static Func<BlitzRuntime, int, int> CmdLoop(string name, Expression? rtExpr, bool ni)
    {
        var rtp = Parameter(typeof(BlitzRuntime), "rt");
        var n = Parameter(typeof(int), "n");
        var i = Variable(typeof(int), "i");
        var lim = Variable(typeof(int), "lim");
        var s = Variable(typeof(int), "s");
        return Lambda<Func<BlitzRuntime, int, int>>(Block(typeof(int), [i, lim, s],
            ForTo(i, lim, Constant(1), n, Assign(s, Add(s, Call(ni ? TrivialNoInlineM : TrivialM, rtExpr ?? rtp, i)))),
            s), "Cmd_" + name, [rtp, n]).Compile();
    }

    /// <summary>Main loop calling a Blitz function W(x) that calls the command. Threaded: W takes rt as a parameter.</summary>
    public static Func<BlitzRuntime, int, int> CmdInFunction(string name, Expression? rtExpr, bool ni)
    {
        var cmd = ni ? TrivialNoInlineM : TrivialM;
        var x = Parameter(typeof(int), "x");
        var wrt = Parameter(typeof(BlitzRuntime), "rt");
        Expression call;
        var rtp = Parameter(typeof(BlitzRuntime), "rt");
        var n = Parameter(typeof(int), "n");
        var i = Variable(typeof(int), "i");
        if (rtExpr is null)
        {
            Rt.W2 = Lambda<Func<BlitzRuntime, int, int>>(Call(cmd, wrt, x), "W_" + name, [wrt, x]).Compile();
            call = Invoke(Field(null, typeof(Rt).GetField(nameof(Rt.W2))!), rtp, i);
        }
        else
        {
            Rt.W1 = Lambda<Func<int, int>>(Call(cmd, rtExpr, x), "W_" + name, [x]).Compile();
            call = Invoke(Field(null, typeof(Rt).GetField(nameof(Rt.W1))!), i);
        }
        var lim = Variable(typeof(int), "lim");
        var s = Variable(typeof(int), "s");
        return Lambda<Func<BlitzRuntime, int, int>>(Block(typeof(int), [i, lim, s],
            ForTo(i, lim, Constant(1), n, Assign(s, Add(s, call))),
            s), "CmdFn_" + name, [rtp, n]).Compile();
    }
}

// ======================================================================
// Driver
// ======================================================================

public static class Program
{
    static void Header(string s)
    {
        Console.WriteLine();
        Console.WriteLine("=== " + s + " ===");
    }

    static string Runs(double[] r) => "[" + string.Join(", ", r.Select(v => v.ToString("F1"))) + "]";

    static double Row(string name, Func<int> run, double baseline)
    {
        var t = Bench.Time(run);
        int result = run();
        string ratio = baseline > 0 ? $"{t.Median / baseline:F2}x" : "1.00x";
        Console.WriteLine($"{name,-44} first {t.First,7:F1} ms  median {t.Median,7:F1} ms  {ratio,6}  {Runs(t.Runs)}  result {result}");
        return t.Median;
    }

    public static int Main(string[] args)
    {
        bool quick = args.Contains("quick");
        int cpuArg = Array.IndexOf(args, "--cpu");
        if (cpuArg >= 0 && OperatingSystem.IsWindows())
        {
            int cpu = int.Parse(args[cpuArg + 1]);
            Process.GetCurrentProcess().ProcessorAffinity = (IntPtr)(1L << cpu);
            Console.WriteLine($"Pinned to logical CPU {cpu}");
        }
        try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.High; }
        catch { /* best effort only */ }
        Console.WriteLine($"Runtime: {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}, " +
                          $"{System.Runtime.InteropServices.RuntimeInformation.OSDescription}, {Environment.ProcessorCount} logical CPUs");
        Console.WriteLine($"Release build: {!IsDebug()}  TieredCompilation env: {Environment.GetEnvironmentVariable("DOTNET_TieredCompilation") ?? "(default)"}");

        int failures = Checks.Run();

        var shape = Bench.MakeShape();
        var s1 = new Storage1(shape);
        var stores = new IStorage[]
        {
            s1,
            new Storage2(shape, collectible: false, checkDeleted: false),
            new Storage2(shape, collectible: true, checkDeleted: false),
            new Storage2(shape, collectible: true, checkDeleted: true),
            new Storage2(shape, collectible: true, checkDeleted: true, instanceFields: true),
            new Storage2(shape, collectible: true, checkDeleted: true, instanceFields: true, uncheckedCast: true),
        };
        foreach (var st in stores) Bench.DefineFunctions(st);

        if (args.Contains("disasm"))
        {
            foreach (var st in stores)
            {
                Bench.Sink ^= Bench.Globals(st)(10) ^ Bench.Dense(st)(10) ^ Bench.Solo(st)(10) ^ Bench.MixLoop(st)(10) ^ Bench.TickLoop(st)(10) ^ Bench.BumpLoop(st)(10) ^ Bench.Strings(st)(2);
                Bench.MakeEnemies(st)();
                Bench.Sink ^= Bench.Each(st)(1);
            }
            var c2 = (Storage2)stores[2];
            c2.SetRuntime(new BlitzRuntime());
            Rt.Runtime = new BlitzRuntime();
            Bench.Sink ^= Bench.CmdLoop("CsStatic", Field(null, Bench.RtRuntimeF), true)(null!, 10);
            Bench.Sink ^= Bench.CmdLoop("EmittedCollect", c2.Global("__runtime"), true)(null!, 10);
            return failures;
        }

        if (args.Contains("dense"))
        {
            // Case 1b only, interleaved rounds: is the gap between approaches stable, and does C# show it too?
            var fs = new List<(string, Func<int>)>
            {
                ("C# locals", () => Bench.CsDenseLocals(Bench.GIters)),
                ("C# static fields", () => Bench.CsDenseStatics(Bench.GIters)),
                ("C# static int[] slots", () => Bench.CsDenseArray(Bench.GIters)),
            };
            foreach (var st in stores.Take(3)) { var f = Bench.Dense(st); fs.Add((st.Tag, () => f(Bench.GIters))); }
            for (int round = 0; round < 3; round++)
            {
                Header($"dense round {round}");
                foreach (var (name, run) in fs) Row(name, run, 0);
            }
            return failures;
        }

        int gi = quick ? Bench.GIters / 10 : Bench.GIters;
        int calls = quick ? Bench.Calls / 10 : Bench.Calls;
        int passes = quick ? Bench.EachPasses / 10 : Bench.EachPasses;
        int outer = quick ? Bench.StrOuter / 10 : Bench.StrOuter;
        var a1 = new Dictionary<string, double>();
        var summary = new List<(string Case, string Store, double Ms)>();

        void Case(string title, (string Name, Func<int> Run)[] baselines, Func<IStorage, Func<int>> make)
        {
            Header(title);
            double b = 0;
            foreach (var (name, run) in baselines)
            {
                double m = Row(name, run, b);
                if (b == 0) b = m;
            }
            foreach (var st in stores)
            {
                st.Activate();
                var run = make(st);
                double m = Row(st.Tag, run, b);
                summary.Add((title.Split(':')[0], st.Tag, m));
            }
        }

        Case($"Case 1 globals: {gi:N0} x (a = a + i : c = c + (a And 255) : f = f * 0.999 + 1), {gi * 5L:N0} ops",
            [("C# locals", () => Bench.CsGlobalsLocals(gi)), ("C# static fields", () => Bench.CsGlobalsStatics(gi))],
            st => { var f = Bench.Globals(st); return () => f(gi); });
        Case($"Case 1b dense int globals: {gi:N0} x 5 one-op statements",
            [("C# locals", () => Bench.CsDenseLocals(gi)), ("C# static fields", () => Bench.CsDenseStatics(gi))],
            st => { var f = Bench.Dense(st); return () => f(gi); });
        Case($"Case 2a object fields, one object in a local: {gi:N0} x 3 statements (5 ops, 8 field accesses)",
            [("C# class with fields", () => Bench.CsSoloObj(gi))],
            st => { var f = Bench.Solo(st); return () => f(gi); });
        Bench.CsMakeEnemies();
        Case($"Case 2b object fields, For Each over {Bench.EachObjects} objects x {passes:N0} passes",
            [("C# class with fields", () => Bench.CsEach(passes))],
            st => { Bench.MakeEnemies(st)(); var f = Bench.Each(st); return () => f(passes); });
        Case($"Case 3a calls: {calls:N0} x Mix#(a%, b#, s$)",
            [("C# static method, NoInlining", () => Bench.CsMixLoop(calls)), ("C# static delegate field", () => Bench.CsMixLoopDelegate(calls))],
            st => { var f = Bench.MixLoop(st); return () => f(calls); });
        Case($"Case 3b calls: {calls:N0} x Tick%()",
            [("C# static method, NoInlining", () => Bench.CsTickLoop(calls)), ("C# static delegate field", () => Bench.CsTickLoopDelegate(calls))],
            st => { var f = Bench.TickLoop(st); return () => f(calls); });
        Case($"Case 3c calls (extra): {calls:N0} x Bump%() touching a global",
            [("C# static method + static field, NoInlining", () => Bench.CsBumpLoop(calls))],
            st => { var f = Bench.BumpLoop(st); return () => f(calls); });
        Case($"Case 4 strings: {outer:N0} x (s = \"\" : 100 x s = s + Str(i) : total = total + Len(s)), s and total global",
            [("C# static fields", () => Bench.CsStrings(outer))],
            st => { var f = Bench.Strings(st); return () => f(outer); });

        Header("Decision table: approach 2 / approach 1 (median ms)");
        foreach (var g in summary.GroupBy(r => r.Case))
        {
            double one = g.First(r => r.Store == stores[0].Tag).Ms;
            Console.WriteLine($"{g.Key,-28} " + string.Join("  ", g.Select(r => $"{r.Store}: {r.Ms:F1} ({r.Ms / one:F2})")));
        }

        RuntimePassing(calls, (Storage2)stores[1], (Storage2)stores[2], (Storage2)stores[4]);

        Console.WriteLine();
        Console.WriteLine($"(sink {Bench.Sink}) failures {failures}");
        return failures;
    }

    static void RuntimePassing(int n, Storage2 run, Storage2 collect, Storage2 inst)
    {
        var rt = new BlitzRuntime();
        Rt.Runtime = rt;
        run.SetRuntime(rt);
        collect.SetRuntime(rt);
        Rt.RuntimeTls = rt;
        inst.SetRuntime(rt);
        inst.Activate();
        BlitzRuntime.SetCurrent(rt);
        foreach (var ni in new[] { true, false })
        {
            string cmd = ni ? "NoInlining command" : "inlinable command";
            Header($"Question 1: {n:N0} calls of a trivial {cmd} taking the runtime");
            double b = Row("C# rt in a local", () => Bench.CsCmdLocal(rt, n, ni), 0);
            Row("C# rt from a static field each call", () => Bench.CsCmdStatic(n, ni), b);
            Row("C# rt from [ThreadStatic] each call", () => Bench.CsCmdTls(n, ni), b);
            Row("C# rt from AsyncLocal each call", () => Bench.CsCmdAsyncLocal(n, ni), b);
            (string Name, Expression? Rt)[] sources =
            [
                ("plain C# static field", Field(null, Bench.RtRuntimeF)),
                ("emitted static field (Run)", run.Global("__runtime")),
                ("emitted static field (RunAndCollect)", collect.Global("__runtime")),
                ("lambda parameter", null),
                ("emitted program object (RunAndCollect)", inst.Global("__runtime")),
                ("[ThreadStatic] C# field", Field(null, typeof(Rt).GetField(nameof(Rt.RuntimeTls))!)),
                ("AsyncLocal property", Property(null, Bench.CurrentP)),
                ("tree constant (closure)", Constant(rt)),
            ];
            foreach (var (name, src) in sources)
            {
                var f = Bench.CmdLoop(name.Replace(' ', '_') + (ni ? "_ni" : ""), src, ni);
                Row("tree, main: " + name, () => f(rt, n), b);
            }
            foreach (var (name, src) in sources.Take(6))
            {
                var f = Bench.CmdInFunction(name.Replace(' ', '_') + (ni ? "_ni" : ""), src, ni);
                Row("tree, in function W(x): " + name, () => f(rt, n), b);
            }
        }
        BlitzRuntime.SetCurrent(null);
    }

    static bool IsDebug()
    {
#if DEBUG
        return true;
#else
        return false;
#endif
    }
}

// ======================================================================
// Question 2: does approach 2 work on .NET 10?
// ======================================================================

public static class Checks
{
    static int failures;

    static void Check(string what, Func<object?> actual, object? expected)
    {
        string got;
        bool ok;
        try
        {
            var v = actual();
            got = v?.ToString() ?? "null";
            ok = Equals(v, expected);
        }
        catch (Exception ex)
        {
            got = $"{ex.GetType().Name}: {ex.Message}";
            ok = false;
        }
        if (!ok) failures++;
        Console.WriteLine($"  {(ok ? "OK  " : "FAIL")} {what}: {got}{(ok ? "" : $" (expected {expected ?? "null"})")}");
    }

    static Shape CheckShape()
    {
        var s = new Shape();
        s.Globals.AddRange([("g", Shape.Of<int>()), ("h", Shape.Of<float>()), ("s", Shape.Of<string>()),
            ("arr", Shape.Of<int[]>()), ("thing", Shape.Obj("Thing"))]);
        // Thing has a field of its own type and one of a type defined after it; Other points back.
        s.Types.Add(("Thing", [("x", Shape.Of<int>()), ("y", Shape.Of<float>()), ("name", Shape.Of<string>()),
            ("other", Shape.Obj("Thing")), ("partner", Shape.Obj("Other"))]));
        s.Types.Add(("Other", [("back", Shape.Obj("Thing")), ("v", Shape.Of<int>())]));
        s.Functions.Add(("fn", Shape.Of<Func<int, int>>()));
        s.Functions.Add(("objFn", r => typeof(Func<,>).MakeGenericType(r("Thing"), typeof(int))));
        return s;
    }

    public static int Run()
    {
        Console.WriteLine();
        Console.WriteLine("=== Question 2: approach 2 on .NET 10 (RunAndCollect) ===");
        var shape = CheckShape();
        var p1 = new Storage2(shape, collectible: true, checkDeleted: true, tag: "check1");
        var p2 = new Storage2(shape, collectible: true, checkDeleted: true, tag: "check2");
        Console.WriteLine($"  program types: {p1.Program.AssemblyQualifiedName} / {p2.Program.AssemblyQualifiedName}; collectible {p1.Program.Assembly.IsCollectible}");

        // Static field write and read from compiled lambdas.
        Lambda<Action>(Block(
            Assign(p1.Global("g"), Constant(41)),
            Assign(p1.Global("h"), Constant(1.5f)),
            Assign(p1.Global("s"), Call(typeof(string).GetMethod(nameof(string.Concat), [typeof(string), typeof(string)])!, p1.Global("s"), Constant("hi"))),
            Assign(p1.Global("arr"), NewArrayBounds(typeof(int), Constant(3))),
            Assign(ArrayAccess(p1.Global("arr"), Constant(2)), Constant(7)))).Compile()();
        var readG = Lambda<Func<int>>(Add(p1.Global("g"), Constant(1))).Compile();
        Check("lambda writes static int, another reads it +1", () => readG(), 42);
        Check("static float written by lambda (reflection read)", () => p1.StaticField("h").GetValue(null), 1.5f);
        Check("static string initialised to \"\" then appended by lambda", () => p1.StaticField("s").GetValue(null), "hi");
        Check("static int[] allocated and indexed by lambda", () => Lambda<Func<int>>(ArrayIndex(p1.Global("arr"), Constant(2))).Compile()(), 7);
        Check("Compile() delegate is a DynamicMethod", () => readG.Method.GetType().Name.Contains("DynamicMethod") || readG.Method.GetType().Name.Contains("RTDynamicMethod"), true);

        // Expression.New of an emitted class, instance fields, self- and mutually-typed fields.
        var thing = p1.ObjType("Thing");
        var other = p1.ObjType("Other");
        var t = Variable(thing, "t");
        var u = Variable(thing, "u");
        var o = Variable(other, "o");
        var build = Lambda<Func<int>>(Block(typeof(int), [t, u, o],
            Assign(t, p1.New("Thing")),
            Assign(u, Expression.New(thing)),
            Assign(o, Expression.New(other)),
            Assign(p1.Field(t, "Thing", "x"), Constant(5)),
            Assign(p1.Field(t, "Thing", "y"), Constant(2.5f)),
            Assign(p1.Field(u, "Thing", "x"), Constant(100)),
            Assign(p1.Field(t, "Thing", "other"), u),
            Assign(p1.Field(o, "Other", "back"), t),
            Assign(p1.Field(t, "Thing", "partner"), o),
            Assign(p1.Global("thing"), t),
            // t\x + t\other\x + t\partner\back\x  = 5 + 100 + 5
            Add(Add(p1.Field(t, "Thing", "x"), Field(Field(t, thing.GetField("other")!), thing.GetField("x")!)),
                Field(Field(Field(t, thing.GetField("partner")!), other.GetField("back")!), thing.GetField("x")!)))).Compile();
        Check("Expression.New of emitted classes, field writes/reads, self and mutual field types", () => build(), 110);
        var stored = p1.StaticField("thing").GetValue(null);
        Check("object global holds an emitted Thing deriving from BlitzObject", () => stored is BlitzObject && stored.GetType() == thing, true);
        Check("New linked it into the type list (First is that object)",
            () => ReferenceEquals(((BlitzType)p1.StaticField("__type_Thing").GetValue(null)!).First, stored), true);
        Check("string field initialised to \"\" by New", () => thing.GetField("name")!.GetValue(stored), "");
        Check("debugger can read the field by reflection (t\\y)", () => thing.GetField("y")!.GetValue(stored), 2.5f);

        // Deleted check: a deleted object's field read reports "Object does not exist".
        var dt = Variable(thing, "dt");
        var readDeleted = Lambda<Func<int>>(Block(typeof(int), [dt],
            Assign(dt, Convert(p1.Global("thing"), thing)),
            Call(typeof(Rt).GetMethod(nameof(Rt.Delete))!, dt),
            p1.Field(dt, "Thing", "x"))).Compile();
        Check("field read after Delete (Deleted check on)",
            () => { try { return $"no error, read {readDeleted()}"; } catch (InvalidOperationException ex) { return ex.Message; } }, "Object does not exist");

        // Delegate-typed static fields invoked with Expression.Invoke.
        var x = Parameter(typeof(int), "x");
        p1.SetFunction("fn", Lambda<Func<int, int>>(Multiply(x, Add(p1.Global("g"), Constant(0))), [x]).Compile());
        Check("Func<int,int> static field, Expression.Invoke (x * g)", () => Lambda<Func<int>>(Invoke(p1.Function("fn"), Constant(2))).Compile()(), 82);
        var tp = Parameter(thing, "t");
        p1.SetFunction("objFn", Lambda(p1.DelegateType("objFn"), Add(p1.Field(tp, "Thing", "x"), Constant(1)), tp).Compile());
        var tv = Variable(thing, "tv");
        Check("Func<Thing,int> static field (delegate type over an emitted class), Invoke",
            () => Lambda<Func<int>>(Block(typeof(int), [tv], Assign(tv, Expression.New(thing)), Assign(Field(tv, thing.GetField("x")!), Constant(9)),
                Invoke(p1.Function("objFn"), tv))).Compile()(), 10);

        // Two programs with identical type names coexist with separate state.
        Lambda<Action>(Assign(p2.Global("g"), Constant(-7))).Compile()();
        Check("two programs, same names: program 1 g", () => readG(), 42);
        Check("two programs, same names: program 2 g", () => Lambda<Func<int>>(p2.Global("g")).Compile()(), -7);
        Check("two programs' Thing types are distinct", () => p1.ObjType("Thing") != p2.ObjType("Thing") && p1.ObjType("Thing").FullName == p2.ObjType("Thing").FullName, true);
        Check("assigning program 1's Thing to program 2's global is rejected at tree build",
            () => { try { Assign(p2.Global("thing"), Expression.New(p1.ObjType("Thing"))); return "accepted"; } catch (ArgumentException) { return "rejected"; } }, "rejected");

        // Collectibility: once nothing refers to a program, its assembly unloads.
        var weak = MakeAndDropProgram(shape);
        for (int k = 0; k < 10 && weak.IsAlive; k++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
        Check("dropped program's collectible assembly is unloaded after GC", () => !weak.IsAlive, true);

        GC.KeepAlive(p1); GC.KeepAlive(p2);
        Console.WriteLine($"  checks failed: {failures}");
        return failures;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference MakeAndDropProgram(Shape shape)
    {
        var p = new Storage2(shape, collectible: true, checkDeleted: true, tag: "dropped");
        var t = Variable(p.ObjType("Thing"), "t");
        var f = Lambda<Func<int>>(Block(typeof(int), [t], Assign(t, p.New("Thing")), Assign(p.Global("g"), Constant(3)),
            Add(p.Global("g"), p.Field(t, "Thing", "x")))).Compile();
        Bench.Sink ^= f();
        return new WeakReference(p.Program);
    }
}
