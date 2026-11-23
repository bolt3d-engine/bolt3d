// Task 11 spike: can System.Linq.Expressions carry the awkward parts of Blitz3D BASIC?
// Throwaway code. Hand-builds expression trees; parses nothing.
// Run: dotnet run -c Release --project spikes/ExprTreeSpike [-- options]
//   --cpu N    pin to logical CPU N (the report's numbers: --cpu 12, a performance core)
//   quick      smaller iteration counts
//   cores      time a loop on each logical CPU (find performance vs efficiency cores)
//   disasm     compile/call each benchmark shape once; use with DOTNET_JitDisasmSummary=1 or DOTNET_JitDisasm=<name>
//   threshold  main-lambda sizes around the JIT's MinOpts cliff; use with DOTNET_JitDisasmSummary=1
using System.Diagnostics;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using static System.Linq.Expressions.Expression;

namespace ExprTreeSpike;

// ======================================================================
// Minimal runtime library the generated trees call into
// ======================================================================

/// <summary>One per Blitz Type: field layout plus the global per-type object list.</summary>
public sealed class BlitzType(string name, int ints, int floats, int strs)
{
    public readonly string Name = name;
    public readonly int Ints = ints, Floats = floats, Strs = strs;
    public BlitzObject? First, Last;
}

/// <summary>Generic instance: typed field arrays plus list links.</summary>
public sealed class BlitzObject
{
    public BlitzType Type = null!;
    public BlitzObject? Prev, Next;
    public bool Deleted;
    public int[]? I;
    public float[]? F;
    public string[]? S;
}

public sealed class BlitzRuntimeError(int stmt, Exception inner) : Exception(Rt.Describe(stmt, inner), inner)
{
    public int Stmt { get; } = stmt;
}

public static class Rt
{
    // error-location state
    public static int Stmt;
    public static bool ErrorCaptured;
    // debugger step hook
    public static bool StepFlag;
    public static int StepCount;
    // static delegate table variant
    public static Func<int, int>[] IntFns = [];

    public static readonly List<(string File, int Line)> Stmts = [("?", 0)];
    public static readonly StringBuilder Out = new();

    public static int Register(string file, int line)
    {
        Stmts.Add((file, line));
        return Stmts.Count - 1;
    }

    public static string Where(int id) =>
        id > 0 && id < Stmts.Count ? $"{Stmts[id].File}({Stmts[id].Line})" : "(unknown location)";

    public static string Kind(Exception ex) => ex switch
    {
        NullReferenceException => "Object does not exist",
        IndexOutOfRangeException => "Array index out of bounds",
        _ => ex.Message,
    };

    public static string Describe(int id, Exception ex) => $"{Where(id)}: {Kind(ex)}";
    public static Exception Wrap(Exception ex, int id) => new BlitzRuntimeError(id, ex);

    public static BlitzObject New(BlitzType t)
    {
        var o = new BlitzObject
        {
            Type = t,
            I = new int[t.Ints],
            F = new float[t.Floats],
            S = Enumerable.Repeat("", t.Strs).ToArray(),
            Prev = t.Last,
        };
        if (t.Last is null) t.First = o; else t.Last.Next = o;
        t.Last = o;
        return o;
    }

    /// <summary>Unlinks; keeps o.Next so a For..Each positioned on o can still advance.</summary>
    public static void Delete(BlitzObject? o)
    {
        if (o is null || o.Deleted) return;
        var t = o.Type;
        if (o.Prev is null) t.First = o.Next; else o.Prev.Next = o.Next;
        if (o.Next is null) t.Last = o.Prev; else o.Next.Prev = o.Prev;
        o.Prev = null;
        o.Deleted = true;
        o.I = null; o.F = null; o.S = null; // field access now throws -> "Object does not exist"
    }

    public static BlitzObject? First(BlitzType t) => t.First;

    public static BlitzObject? EachNext(BlitzObject o)
    {
        var n = o.Next;
        while (n is not null && n.Deleted) n = n.Next;
        return n;
    }

    public static void PrintInt(int v) => Out.AppendLine(v.ToString());
    public static void OnStep(int id) => StepCount++;

    // Correct step hook: the flag may be set by another thread (Ctrl+Break / Stop request), so it must be
    // read with volatile semantics. Expression.Field emits a plain ldsfld (no volatile. prefix), so the read
    // goes through this C# helper, which the JIT inlines while keeping the volatile load.
    static volatile bool stepRequested;
    public static bool StepRequested() => stepRequested;
    public static void RequestStep(bool on) => stepRequested = on;

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void OnStepSlow(int id) => StepCount++;
}

// ======================================================================
// Error-location mechanisms
// ======================================================================

public enum LineMode { None, StaticStore, StaticStoreStep, StaticStoreStepVolatile, LocalStore, TryCatch, DebugInfo }

/// <summary>Wraps each Blitz statement according to the chosen error-location mechanism. One per lambda.</summary>
public sealed class Lines(LineMode mode, string file)
{
    static readonly FieldInfo StmtF = typeof(Rt).GetField(nameof(Rt.Stmt))!;
    static readonly FieldInfo CapF = typeof(Rt).GetField(nameof(Rt.ErrorCaptured))!;
    static readonly FieldInfo StepF = typeof(Rt).GetField(nameof(Rt.StepFlag))!;
    static readonly MethodInfo OnStepM = typeof(Rt).GetMethod(nameof(Rt.OnStep))!;
    static readonly MethodInfo StepRequestedM = typeof(Rt).GetMethod(nameof(Rt.StepRequested))!;
    static readonly MethodInfo OnStepSlowM = typeof(Rt).GetMethod(nameof(Rt.OnStepSlow))!;
    static readonly MethodInfo WrapM = typeof(Rt).GetMethod(nameof(Rt.Wrap))!;

    public readonly LineMode Mode = mode;
    readonly ParameterExpression local = Variable(typeof(int), "__stmt");
    readonly SymbolDocumentInfo doc = SymbolDocument(file);

    /// <summary>One Blitz statement at the given source line.</summary>
    public Expression S(int line, params Expression[] body)
    {
        Expression b = body.Length == 1 ? body[0] : Block(body);
        int id = Rt.Register(file, line);
        switch (Mode)
        {
            case LineMode.None:
                return b;
            case LineMode.StaticStore:
                return Block(Assign(Field(null, StmtF), Constant(id)), b);
            case LineMode.StaticStoreStep:
                return Block(
                    Assign(Field(null, StmtF), Constant(id)),
                    IfThen(Field(null, StepF), Call(OnStepM, Constant(id))),
                    b);
            case LineMode.StaticStoreStepVolatile:
                return Block(
                    Assign(Field(null, StmtF), Constant(id)),
                    IfThen(Call(StepRequestedM), Call(OnStepSlowM, Constant(id))),
                    b);
            case LineMode.LocalStore:
                return Block(Assign(local, Constant(id)), b);
            case LineMode.TryCatch:
                {
                    var ex = Parameter(typeof(Exception), "ex");
                    return TryCatch(
                        Block(typeof(void), b),
                        Catch(typeof(BlitzRuntimeError), Rethrow()),
                        Catch(ex, Throw(Call(WrapM, ex, Constant(id)))));
                }
            case LineMode.DebugInfo:
                return Block(DebugInfo(doc, line, 1, line, 2), b);
            default:
                throw new InvalidOperationException();
        }
    }

    /// <summary>Wraps a whole lambda body (LocalStore needs its local and one handler).</summary>
    public Expression Body(Expression body, Type ret)
    {
        if (Mode != LineMode.LocalStore) return body;
        var ex = Parameter(typeof(Exception), "ex");
        return Block(ret, [local],
            TryCatch(
                ret == typeof(void) ? Block(typeof(void), body) : body,
                Catch(ex, Block(
                    IfThen(Not(Field(null, CapF)), Block(
                        Assign(Field(null, StmtF), local),
                        Assign(Field(null, CapF), Constant(true)))),
                    Rethrow(ret)))));
    }
}

// ======================================================================
// Tree-building helpers for Blitz constructs
// ======================================================================

public static class B
{
    public static readonly MethodInfo NewM = typeof(Rt).GetMethod(nameof(Rt.New))!;
    public static readonly MethodInfo DeleteM = typeof(Rt).GetMethod(nameof(Rt.Delete))!;
    public static readonly MethodInfo FirstM = typeof(Rt).GetMethod(nameof(Rt.First))!;
    public static readonly MethodInfo EachNextM = typeof(Rt).GetMethod(nameof(Rt.EachNext))!;
    public static readonly MethodInfo PrintIntM = typeof(Rt).GetMethod(nameof(Rt.PrintInt))!;
    public static readonly FieldInfo IntFnsF = typeof(Rt).GetField(nameof(Rt.IntFns))!;

    public static Expression IntField(Expression o, int k) => ArrayAccess(Field(o, nameof(BlitzObject.I)), Constant(k));
    public static Expression StrField(Expression o, int k) => ArrayAccess(Field(o, nameof(BlitzObject.S)), Constant(k));
    public static Expression Print(Expression intValue) => Call(PrintIntM, intValue);

    /// <summary>For v = from To to (Step 1), inclusive, limit evaluated once.</summary>
    public static Expression ForTo(Lines l, int line, ParameterExpression v, Expression from, Expression to, bool flat, params Expression[] body) =>
        ForTo(l, line, v, from, to, flat, null, body);

    /// <summary>
    /// hoist != null: the hidden limit variable is declared by the caller at lambda level instead of in a
    /// block around the loop (needed when control can jump back into the loop from outside, e.g. Gosub/Return).
    /// </summary>
    public static Expression ForTo(Lines l, int line, ParameterExpression v, Expression from, Expression to, bool flat, List<ParameterExpression>? hoist, params Expression[] body)
    {
        var limit = Variable(typeof(int), "__limit");
        ParameterExpression[] scoped = [limit];
        if (hoist is not null) { hoist.Add(limit); scoped = []; }
        var brk = Label("for_end");
        var init = l.S(line, Assign(v, from), Assign(limit, to));
        Expression bodyBlock = body.Length == 0 ? Empty() : Block(body);
        if (!flat)
            return Block(scoped, init,
                Loop(Block(
                    IfThen(GreaterThan(v, limit), Break(brk)),
                    bodyBlock,
                    Assign(v, Add(v, Constant(1)))), brk));
        var top = Label("for_top");
        return Block(scoped, init,
            Label(top),
            IfThen(GreaterThan(v, limit), Goto(brk)),
            bodyBlock,
            Assign(v, Add(v, Constant(1))),
            Goto(top),
            Label(brk));
    }

    /// <summary>For v = Each T. Survives deletion of the current object (Delete keeps its Next link).</summary>
    public static Expression ForEach(Lines l, int line, ParameterExpression v, BlitzType t, bool flat, params Expression[] body)
    {
        var brk = Label("each_end");
        var init = l.S(line, Assign(v, Call(FirstM, Constant(t))));
        var isNull = Equal(v, Constant(null, typeof(BlitzObject)));
        if (!flat)
            return Block(init,
                Loop(Block(
                    IfThen(isNull, Break(brk)),
                    Block(body),
                    Assign(v, Call(EachNextM, v))), brk));
        var top = Label("each_top");
        return Block(init,
            Label(top),
            IfThen(isNull, Goto(brk)),
            Block(body),
            Assign(v, Call(EachNextM, v)),
            Goto(top),
            Label(brk));
    }

    /// <summary>Return-address stack + Switch dispatch for Gosub/Return inside one lambda.</summary>
    public sealed class GosubTable
    {
        public readonly ParameterExpression Stack = Variable(typeof(int[]), "__gstack");
        public readonly ParameterExpression Sp = Variable(typeof(int), "__gsp");
        readonly List<LabelTarget> returnSites = [];

        public Expression Init() => Block(Assign(Stack, NewArrayBounds(typeof(int), Constant(256))), Assign(Sp, Constant(0)));

        /// <summary>Gosub: push a return-site id, jump; the return site label follows.</summary>
        public Expression[] Gosub(Lines l, int line, LabelTarget target)
        {
            var site = Label($"gosub_ret{returnSites.Count}");
            int id = returnSites.Count;
            returnSites.Add(site);
            return
            [
                l.S(line,
                    Assign(ArrayAccess(Stack, Sp), Constant(id)),
                    Assign(Sp, Add(Sp, Constant(1))),
                    Goto(target)),
                Label(site),
            ];
        }

        /// <summary>Return (in main program): pop and dispatch. Return with empty stack ends the program.</summary>
        public Expression Return(Lines l, int line, LabelTarget end) =>
            l.S(line, IfThenElse(Equal(Sp, Constant(0)),
                Goto(end),
                Block(
                    Assign(Sp, Subtract(Sp, Constant(1))),
                    Switch(typeof(void), ArrayIndex(Stack, Sp),
                        Throw(Constant(new InvalidOperationException("bad gosub return site"))),
                        null,
                        returnSites.Select((s, k) => SwitchCase(Goto(s), Constant(k))).ToArray()))));
    }
}

// ======================================================================
// The brief's program, built by hand
// ======================================================================
// Line numbers are those of the brief's Blitz code block, 1-based:
//  1 Type Enemy / 2 Field / 3 End Type / 4 Dim scores(4) / 5 For i..Next
//  6 e.Enemy = New Enemy... / 7 e = New Enemy... / 8 total = 0 / 9 For e = Each Enemy
// 10 If e\hp > 4 Then Delete e : Goto skip / 11 total = total + e\hp / 12 .skip / 13 Next
// 14 Gosub report / 15 End / 16 .report / 17 Print ... / 18 Return
// 19 Function Twice / 20 Function Depth ... If / 21 Return 1 + Twice(Depth(n - 1))
public static class Prog18
{
    public const string File = "spike.bb";

    public enum Inject { None, NullReadAfterLoop, DeletedReadInLoop }

    public static Action Build(LineMode mode, bool flat, Inject inject)
    {
        var enemy = new BlitzType("enemy", 1, 0, 1);
        var table = new Func<int, int>[2];
        const int Twice = 0, Depth = 1;
        Expression CallFn(int f, Expression a) => Invoke(ArrayIndex(Constant(table), Constant(f)), a);
        var scores = new StrongBox<int[]>([]); // Dim arrays are global
        Expression scoresArr = Field(Constant(scores), nameof(StrongBox<int[]>.Value));

        // Function Twice(n) : Return n * 2 : End Function
        Expression<Func<int, int>> twice;
        {
            var l = new Lines(mode, File);
            var n = Parameter(typeof(int), "n");
            var ret = Label(typeof(int), "ret");
            twice = Lambda<Func<int, int>>(
                l.Body(Block(l.S(19, Return(ret, Multiply(n, Constant(2)))), Label(ret, Constant(0))), typeof(int)),
                "Twice", [n]);
        }
        // Function Depth(n) : If n = 0 Then Return 0
        //   Return 1 + Twice(Depth(n - 1)) : End Function
        Expression<Func<int, int>> depth;
        {
            var l = new Lines(mode, File);
            var n = Parameter(typeof(int), "n");
            var ret = Label(typeof(int), "ret");
            depth = Lambda<Func<int, int>>(
                l.Body(Block(
                    l.S(20, IfThen(Equal(n, Constant(0)), l.S(20, Return(ret, Constant(0))))),
                    l.S(21, Return(ret, Add(Constant(1), CallFn(Twice, CallFn(Depth, Subtract(n, Constant(1))))))),
                    Label(ret, Constant(0))), typeof(int)),
                "Depth", [n]);
        }

        var main = new Lines(mode, File);
        var i = Variable(typeof(int), "i");
        var e = Variable(typeof(BlitzObject), "e");
        var total = Variable(typeof(int), "total");
        var x = Variable(typeof(int), "x");
        var skip = Label("skip");
        var report = Label("report");
        var end = Label("end");
        var gosub = new B.GosubTable();

        var loopBody = new List<Expression>
        {
            main.S(10, IfThen(GreaterThan(B.IntField(e, 0), Constant(4)), Block(
                main.S(10, Call(B.DeleteM, e)),
                inject == Inject.DeletedReadInLoop ? main.S(10, Assign(x, B.IntField(e, 0))) : Empty(),
                main.S(10, Goto(skip))))),
            main.S(11, Assign(total, Add(total, B.IntField(e, 0)))),
            Label(skip),
        };

        var stmts = new List<Expression>
        {
            gosub.Init(),
            main.S(4, Assign(scoresArr, NewArrayBounds(typeof(int), Constant(5)))),
            B.ForTo(main, 5, i, Constant(0), Constant(4), flat,
                main.S(5, Assign(ArrayAccess(scoresArr, i), CallFn(Twice, i)))),
            main.S(6, Assign(e, Call(B.NewM, Constant(enemy)))),
            main.S(6, Assign(B.IntField(e, 0), Constant(3))),
            main.S(6, Assign(B.StrField(e, 0), Constant("a"))),
            main.S(7, Assign(e, Call(B.NewM, Constant(enemy)))),
            main.S(7, Assign(B.IntField(e, 0), Constant(5))),
            main.S(7, Assign(B.StrField(e, 0), Constant("b"))),
            main.S(8, Assign(total, Constant(0))),
            B.ForEach(main, 9, e, enemy, flat, loopBody.ToArray()),
        };
        stmts.AddRange(gosub.Gosub(main, 14, report));
        if (inject == Inject.NullReadAfterLoop)
            stmts.Add(main.S(15, B.Print(B.IntField(e, 0)))); // inserted line 15: Print e\hp  (e is Null after For..Each)
        stmts.Add(main.S(inject == Inject.NullReadAfterLoop ? 16 : 15, Goto(end))); // End
        stmts.Add(Label(report));
        stmts.Add(main.S(17, B.Print(Add(Add(total, ArrayIndex(scoresArr, Constant(4))), CallFn(Depth, Constant(3))))));
        stmts.Add(gosub.Return(main, 18, end));
        stmts.Add(Label(end));

        var mainLambda = Lambda<Action>(
            main.Body(Block(typeof(void), [i, e, total, x, gosub.Stack, gosub.Sp], stmts), typeof(void)), "Main", []);

        table[Twice] = twice.Compile();
        table[Depth] = depth.Compile();
        return mainLambda.Compile();
    }
}

// ======================================================================
// Program generator for compile-time tests and the "huge lambda" check
// ======================================================================

public static class Gen
{
    public static (ParameterExpression[] Vars, List<Expression> Stmts, Expression Checksum) Make(
        int count, Lines l, Func<Expression, Expression> twice, int firstLine, int seed = 12345)
    {
        var rnd = new Random(seed);
        var iv = Enumerable.Range(0, 40).Select(k => Variable(typeof(int), $"v{k}")).ToArray();
        var fv = Enumerable.Range(0, 20).Select(k => Variable(typeof(float), $"f{k}")).ToArray();
        ParameterExpression I() => iv[rnd.Next(iv.Length)];
        ParameterExpression F() => fv[rnd.Next(fv.Length)];
        var stmts = new List<Expression>(count);
        for (int s = 0; s < count; s++)
        {
            int line = firstLine + s;
            Expression st;
            switch (rnd.Next(4))
            {
                case 0:
                    st = Assign(I(), Add(I(), Multiply(I(), Constant(rnd.Next(1, 9)))));
                    break;
                case 1:
                    st = Assign(F(), Add(Multiply(F(), Constant(0.5f)), Convert(I(), typeof(float))));
                    break;
                case 2:
                    {
                        var t = I();
                        st = IfThenElse(GreaterThan(I(), I()),
                            l.S(line, Assign(t, Add(t, Constant(1)))),
                            l.S(line, Assign(t, Subtract(t, Constant(rnd.Next(1, 9))))));
                        break;
                    }
                default:
                    st = Assign(I(), twice(And(I(), Constant(1023))));
                    break;
            }
            stmts.Add(l.S(line, st));
        }
        Expression sum = Convert(fv[0], typeof(int));
        foreach (var v in iv) sum = Add(sum, v);
        return ([.. iv, .. fv], stmts, sum);
    }
}

// ======================================================================
// Benchmarks
// ======================================================================

public static class Bench
{
    public static int Sink;

    public static double Median(double[] xs)
    {
        var s = xs.OrderBy(v => v).ToArray();
        return s[s.Length / 2];
    }

    /// <summary>First call (includes JIT), then (warmups-1) more warm-up calls, then 5 timed runs.</summary>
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

    // ---------------- (a) arithmetic loop ----------------
    // For i = 1 To n : a = a + i : c = c + (a And 255) : f = f * 0.999 + 1.0 : Next
    // 5 arithmetic ops per iteration (2 int adds, 1 And, 1 float mul, 1 float add) -> n = 20M gives 100M ops.
    public const int AIters = 20_000_000;

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static int CsA(int n)
    {
        int a = 0, c = 0;
        float f = 0;
        for (int i = 1; i <= n; i++)
        {
            a = a + i;
            c = c + (a & 255);
            f = f * 0.999f + 1.0f;
        }
        return a + c + (int)f;
    }

    public static Expression<Func<int, int>> TreeA(LineMode mode, bool flat, int filler)
    {
        var l = new Lines(mode, "bench_a.bb");
        var n = Parameter(typeof(int), "n");
        var a = Variable(typeof(int), "a");
        var c = Variable(typeof(int), "c");
        var f = Variable(typeof(float), "f");
        var i = Variable(typeof(int), "i");
        var vars = new List<ParameterExpression> { a, c, f, i };
        var stmts = new List<Expression>();
        Expression extra = Constant(0);
        if (filler > 0)
        {
            var twiceTable = new Func<int, int>[] { k => k * 2 };
            var g = Gen.Make(filler, l, arg => Invoke(ArrayIndex(Constant(twiceTable), Constant(0)), arg), 1000);
            vars.AddRange(g.Vars);
            stmts.AddRange(g.Stmts);
            extra = g.Checksum;
        }
        stmts.Add(B.ForTo(l, 2, i, Constant(1), n, flat,
            l.S(3, Assign(a, Add(a, i))),
            l.S(4, Assign(c, Add(c, And(a, Constant(255))))),
            l.S(5, Assign(f, Add(Multiply(f, Constant(0.999f)), Constant(1.0f))))));
        stmts.Add(Add(Add(Add(a, c), Convert(f, typeof(int))), Multiply(extra, Constant(0))));
        return Lambda<Func<int, int>>(l.Body(Block(typeof(int), vars, stmts), typeof(int)), "BenchA", [n]);
    }

    // ---------------- (a2) dense variant: one integer op per statement, no long float latency chain ----------------
    // For i = 1 To n : a = a + i : b = b Xor a : c = c + b : d = d - i : e = e Xor c : Next
    // Same 100M ops, but 5 statements per iteration and nothing slow to hide per-statement overhead behind.
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static int CsA2(int n)
    {
        int a = 0, b = 0, c = 0, d = 0, e = 0;
        for (int i = 1; i <= n; i++)
        {
            a = a + i;
            b = b ^ a;
            c = c + b;
            d = d - i;
            e = e ^ c;
        }
        return a + b + c + d + e;
    }

    public static Expression<Func<int, int>> TreeA2(LineMode mode)
    {
        var l = new Lines(mode, "bench_a2.bb");
        var n = Parameter(typeof(int), "n");
        var v = Enumerable.Range(0, 5).Select(k => Variable(typeof(int), ((char)('a' + k)).ToString())).ToArray();
        var i = Variable(typeof(int), "i");
        var (a, b, c, d, e) = (v[0], v[1], v[2], v[3], v[4]);
        return Lambda<Func<int, int>>(l.Body(Block(typeof(int), [.. v, i],
            B.ForTo(l, 1, i, Constant(1), n, false,
                l.S(2, Assign(a, Add(a, i))),
                l.S(3, Assign(b, ExclusiveOr(b, a))),
                l.S(4, Assign(c, Add(c, b))),
                l.S(5, Assign(d, Subtract(d, i))),
                l.S(6, Assign(e, ExclusiveOr(e, c)))),
            Add(Add(Add(Add(a, b), c), d), e)), typeof(int)), "BenchA2", [n]);
    }

    // ---------------- (b) mutually recursive calls through the delegate table ----------------
    // Function Ping(n) : If n = 0 Then Return 0 : Return Pong(n - 1) + 1 : End Function
    // Function Pong(n) : If n = 0 Then Return 0 : Return Ping(n - 1) + (n And 1) : End Function
    // For i = 1 To m : s = s + Ping(19) : Next     -> 20 calls per iteration, m = 1M -> 20M calls
    public const int BIters = 1_000_000;

    public static int CsPing(int n) => n == 0 ? 0 : CsPong(n - 1) + 1;
    public static int CsPong(int n) => n == 0 ? 0 : CsPing(n - 1) + (n & 1);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static int CsB(int m)
    {
        int s = 0;
        for (int i = 1; i <= m; i++) s += CsPing(19);
        return s;
    }

    [MethodImpl(MethodImplOptions.NoInlining)] public static int NiPing(int n) => n == 0 ? 0 : NiPong(n - 1) + 1;
    [MethodImpl(MethodImplOptions.NoInlining)] public static int NiPong(int n) => n == 0 ? 0 : NiPing(n - 1) + (n & 1);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static int CsBNoInline(int m)
    {
        int s = 0;
        for (int i = 1; i <= m; i++) s += NiPing(19);
        return s;
    }

    public static readonly Func<int, int>[] CsTable = new Func<int, int>[2];
    static int DtPing(int n) => n == 0 ? 0 : CsTable[1](n - 1) + 1;
    static int DtPong(int n) => n == 0 ? 0 : CsTable[0](n - 1) + (n & 1);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static int CsBDelegates(int m)
    {
        CsTable[0] = DtPing;
        CsTable[1] = DtPong;
        int s = 0;
        for (int i = 1; i <= m; i++) s += CsTable[0](19);
        return s;
    }

    public enum TableKind { ClosureArray, ClosureHolder, StaticField, StaticHolder, ClosureStrongBox }

    public static FnTable StaticHolder = new();

    public sealed class FnTable
    {
        public Func<int, int>[] Fns = [];
    }

    public static Func<int, int> TreeB(LineMode mode, TableKind kind)
    {
        var table = new Func<int, int>[2];
        var holder = new FnTable { Fns = table };
        var boxes = new[] { new StrongBox<Func<int, int>>(), new StrongBox<Func<int, int>>() };
        if (kind == TableKind.StaticHolder) StaticHolder = holder;
        Expression Fn(int k) => kind switch
        {
            TableKind.StaticField => ArrayIndex(Field(null, B.IntFnsF), Constant(k)),
            TableKind.StaticHolder => ArrayIndex(Field(Field(null, typeof(Bench).GetField(nameof(StaticHolder))!), nameof(FnTable.Fns)), Constant(k)),
            TableKind.ClosureStrongBox => Field(Constant(boxes[k]), nameof(StrongBox<Func<int, int>>.Value)),
            TableKind.ClosureHolder => ArrayIndex(Field(Constant(holder), nameof(FnTable.Fns)), Constant(k)),
            _ => ArrayIndex(Constant(table), Constant(k)),
        };
        Expression<Func<int, int>> MakeFn(string name, int line, int other, Func<ParameterExpression, Expression> extra)
        {
            var l = new Lines(mode, "bench_b.bb");
            var n = Parameter(typeof(int), "n");
            var ret = Label(typeof(int), "ret");
            return Lambda<Func<int, int>>(l.Body(Block(
                l.S(line, IfThen(Equal(n, Constant(0)), l.S(line, Return(ret, Constant(0))))),
                l.S(line + 1, Return(ret, Add(Invoke(Fn(other), Subtract(n, Constant(1))), extra(n)))),
                Label(ret, Constant(0))), typeof(int)), name, [n]);
        }
        var ping = MakeFn("Ping", 1, 1, _ => Constant(1));
        var pong = MakeFn("Pong", 3, 0, n => And(n, Constant(1)));

        var ml = new Lines(mode, "bench_b.bb");
        var m = Parameter(typeof(int), "m");
        var i = Variable(typeof(int), "i");
        var s = Variable(typeof(int), "s");
        var main = Lambda<Func<int, int>>(ml.Body(Block(typeof(int), [i, s],
            ml.S(5, Assign(s, Constant(0))),
            B.ForTo(ml, 6, i, Constant(1), m, false,
                ml.S(6, Assign(s, Add(s, Invoke(Fn(0), Constant(19)))))),
            s), typeof(int)), "MainB", [m]);

        table[0] = ping.Compile();
        table[1] = pong.Compile();
        if (kind == TableKind.StaticField) Rt.IntFns = table;
        boxes[0].Value = table[0];
        boxes[1].Value = table[1];
        return main.Compile();
    }
}

// ======================================================================
// Driver
// ======================================================================

public static class Program
{
    sealed class CountingDebugInfoGenerator : DebugInfoGenerator
    {
        public int Calls;
        public override void MarkSequencePoint(LambdaExpression method, int ilOffset, DebugInfoExpression sequencePoint) => Calls++;
    }

    static void Header(string s)
    {
        Console.WriteLine();
        Console.WriteLine("=== " + s + " ===");
    }

    static string Runs(double[] r) => "[" + string.Join(", ", r.Select(v => v.ToString("F1"))) + "]";

    public static int Main(string[] args)
    {
        bool quick = args.Contains("quick");
        if (args.Contains("disasm"))
        {
            // For use with DOTNET_JitDisasmSummary=1 / DOTNET_JitDisasm=<name>: compiles and calls each shape once.
            Bench.Sink ^= Bench.TreeA(LineMode.None, false, 0).Compile()(10);
            Bench.Sink ^= Bench.TreeA(LineMode.StaticStore, false, 1000).Compile()(10);
            Bench.Sink ^= Bench.TreeA(LineMode.StaticStore, false, 5000).Compile()(10);
            Bench.Sink ^= Bench.TreeA2(LineMode.StaticStore).Compile()(10);
            Bench.Sink ^= Bench.TreeA2(LineMode.StaticStoreStep).Compile()(10);
            Bench.Sink ^= Bench.TreeA2(LineMode.StaticStoreStepVolatile).Compile()(10);
            Bench.Sink ^= Bench.TreeA2(LineMode.LocalStore).Compile()(10);
            Bench.Sink ^= Bench.TreeA2(LineMode.TryCatch).Compile()(10);
            Bench.Sink ^= Bench.TreeB(LineMode.None, Bench.TableKind.ClosureArray)(10);
            Bench.Sink ^= Bench.TreeB(LineMode.None, Bench.TableKind.StaticField)(10);
            return 0;
        }
        if (args.Contains("threshold"))
        {
            // With DOTNET_JitDisasmSummary=1: which main-lambda sizes make the JIT fall back to MinOpts?
            foreach (var mode in new[] { LineMode.None, LineMode.StaticStore })
                foreach (var filler in new[] { 1000, 1500, 2000, 2500, 3000, 4000 })
                {
                    var d = Bench.TreeA(mode, false, filler).Compile();
                    Console.WriteLine($"-- {mode} filler {filler}: IL {IlSize(d)} bytes");
                    Bench.Sink ^= d(10);
                }
            return 0;
        }
        if (args.Contains("cores") && OperatingSystem.IsWindows())
        {
            // Hybrid CPU: time the same loop pinned to each logical CPU to find the performance cores.
            for (int k = 0; k < Environment.ProcessorCount; k++)
            {
                Process.GetCurrentProcess().ProcessorAffinity = (IntPtr)(1L << k);
                Thread.Sleep(20);
                var t = Bench.Time(() => Bench.CsA2(5_000_000), 2, 3);
                var tb = Bench.Time(() => Bench.CsBNoInline(200_000), 2, 3);
                Console.WriteLine($"cpu {k,2}: int loop {t.Median:F2} ms, calls {tb.Median:F2} ms");
            }
            return 0;
        }
        int cpuArg = Array.IndexOf(args, "--cpu");
        if (cpuArg >= 0 && OperatingSystem.IsWindows())
        {
            int cpu = int.Parse(args[cpuArg + 1]);
            Process.GetCurrentProcess().ProcessorAffinity = (IntPtr)(1L << cpu);
            Console.WriteLine($"Pinned to logical CPU {cpu}");
        }
        try
        {
            Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.High;
        }
        catch
        {
            // best effort only
        }
        Console.WriteLine($"Runtime: {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}, " +
                          $"{System.Runtime.InteropServices.RuntimeInformation.OSDescription}, {Environment.ProcessorCount} logical CPUs");
        Console.WriteLine($"Release build: {!IsDebug()}  TieredCompilation env: {Environment.GetEnvironmentVariable("DOTNET_TieredCompilation") ?? "(default)"}" +
                          $"  TieredPGO env: {Environment.GetEnvironmentVariable("DOTNET_TieredPGO") ?? "(default)"}");
        Console.WriteLine($"RuntimeFeature.IsDynamicCodeSupported={RuntimeFeature.IsDynamicCodeSupported} IsDynamicCodeCompiled={RuntimeFeature.IsDynamicCodeCompiled}");

        // Cold compile first: the first Compile() in the process pays for JIT-ing the expression compiler itself.
        Header("Cold compile (first Compile() in the process), 5,000 statements, no line info");
        {
            var twiceTable = new Func<int, int>[] { k => k * 2 };
            var l = new Lines(LineMode.None, "gen.bb");
            var g = Gen.Make(5000, l, a => Invoke(ArrayIndex(Constant(twiceTable), Constant(0)), a), 1);
            var lam = Lambda<Func<int>>(Block(typeof(int), g.Vars, g.Stmts.Append(g.Checksum)));
            var sw = Stopwatch.StartNew();
            var d = lam.Compile();
            double c = sw.Elapsed.TotalMilliseconds;
            sw.Restart(); d(); double f1 = sw.Elapsed.TotalMilliseconds;
            Console.WriteLine($"cold Compile() {c:F1} ms, first call (JIT + run) {f1:F1} ms");
        }

        int failures = 0;
        failures += Step1();
        Step2();
        Probes();
        Step3(quick);
        Step4(quick);
        Step4a2(quick);
        Console.WriteLine();
        Console.WriteLine($"(sink {Bench.Sink})");
        return failures;
    }

    static bool IsDebug()
    {
#if DEBUG
        return true;
#else
        return false;
#endif
    }

    // -------------------------------------------------------------- Step 1
    static int Step1()
    {
        Header("Step 1: brief's program, expected output 18");
        int failures = 0;
        foreach (var mode in new[] { LineMode.None, LineMode.StaticStore, LineMode.StaticStoreStep, LineMode.StaticStoreStepVolatile, LineMode.LocalStore, LineMode.TryCatch, LineMode.DebugInfo })
            foreach (var flat in new[] { false, true })
            {
                Rt.Out.Clear();
                string result;
                try
                {
                    var prog = Prog18.Build(mode, flat, Prog18.Inject.None);
                    prog();
                    result = Rt.Out.ToString().Trim();
                }
                catch (Exception ex)
                {
                    result = "EXCEPTION " + ex.GetType().Name + ": " + ex.Message;
                }
                bool ok = result == "18";
                if (!ok) failures++;
                Console.WriteLine($"{mode,-16} loops={(flat ? "labels+goto" : "LoopExpression"),-15} output: {result,-6} {(ok ? "OK" : "FAIL")}");
            }
        return failures;
    }

    // -------------------------------------------------------------- Step 2
    static void Step2()
    {
        Header("Step 2: runtime error location");
        foreach (var inject in new[] { Prog18.Inject.NullReadAfterLoop, Prog18.Inject.DeletedReadInLoop })
        {
            Console.WriteLine($"-- {inject} (expected location: {Prog18.File}({(inject == Prog18.Inject.NullReadAfterLoop ? 15 : 10)}))");
            foreach (var mode in new[] { LineMode.None, LineMode.StaticStore, LineMode.LocalStore, LineMode.TryCatch, LineMode.DebugInfo })
                Console.WriteLine($"   {mode,-14} -> {RunAndLocate(() => Prog18.Build(mode, false, inject))}");
        }

        Console.WriteLine("-- error inside a function called from main (expected err.bb(2), innermost statement)");
        foreach (var mode in new[] { LineMode.None, LineMode.StaticStore, LineMode.LocalStore, LineMode.TryCatch })
            Console.WriteLine($"   {mode,-14} -> {RunAndLocate(() => ErrInFunction(mode))}");

        Header("Step 2b: what debug info does .NET 10 give compiled lambdas?");
        {
            var gen = new CountingDebugInfoGenerator();
            var prog = BuildDebugInfoNullRead();
            try
            {
                var d = prog.Compile(gen);
                Console.WriteLine($"Compile(DebugInfoGenerator) accepted; MarkSequencePoint calls: {gen.Calls}");
                try { d(); }
                catch (Exception ex)
                {
                    var st = new StackTrace(ex, true);
                    foreach (var fr in st.GetFrames().Take(3))
                        Console.WriteLine($"   frame: method={fr.GetMethod()?.Name ?? "(null)"} il=0x{fr.GetILOffset():x} file={fr.GetFileName() ?? "(none)"} line={fr.GetFileLineNumber()}");
                    Console.WriteLine("   ex.StackTrace first line: " + (ex.StackTrace ?? "").Split('\n')[0].Trim());
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Compile(DebugInfoGenerator) threw {ex.GetType().Name}: {ex.Message}");
            }
            try
            {
#pragma warning disable SYSLIB0008 // the obsoletion message itself says it throws; we confirm at run time
                var pdb = DebugInfoGenerator.CreatePdbGenerator();
#pragma warning restore SYSLIB0008
                Console.WriteLine("CreatePdbGenerator() returned " + pdb.GetType().FullName);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"DebugInfoGenerator.CreatePdbGenerator() threw {ex.GetType().Name}: {ex.Message}");
            }
            var cm = typeof(LambdaExpression).GetMethods().Where(m => m.Name == "CompileToMethod").ToArray();
            Console.WriteLine($"LambdaExpression.CompileToMethod overloads present: {cm.Length}");
        }
    }

    static Expression<Action> BuildDebugInfoNullRead()
    {
        var l = new Lines(LineMode.DebugInfo, "dbg.bb");
        var o = Variable(typeof(BlitzObject), "o");
        return Lambda<Action>(Block([o],
            l.S(1, Assign(o, Constant(null, typeof(BlitzObject)))),
            l.S(2, B.Print(B.IntField(o, 0)))));
    }

    static Action ErrInFunction(LineMode mode)
    {
        // 1 Function Bad(n) : Local o.T
        // 2   Return o\v + n          ; o is Null
        // 3 End Function
        // 4 x = 1
        // 5 x = Bad(x)
        var table = new Func<int, int>[1];
        var fl = new Lines(mode, "err.bb");
        var n = Parameter(typeof(int), "n");
        var o = Variable(typeof(BlitzObject), "o");
        var ret = Label(typeof(int), "ret");
        var bad = Lambda<Func<int, int>>(fl.Body(Block(typeof(int), [o],
            fl.S(2, Return(ret, Add(B.IntField(o, 0), n))),
            Label(ret, Constant(0))), typeof(int)), "Bad", [n]);
        var ml = new Lines(mode, "err.bb");
        var x = Variable(typeof(int), "x");
        var main = Lambda<Action>(ml.Body(Block(typeof(void), [x],
            ml.S(4, Assign(x, Constant(1))),
            ml.S(5, Assign(x, Invoke(ArrayIndex(Constant(table), Constant(0)), x)))), typeof(void)));
        table[0] = bad.Compile();
        return main.Compile();
    }

    static string RunAndLocate(Func<Action> build)
    {
        Rt.Stmt = 0;
        Rt.ErrorCaptured = false;
        Rt.Out.Clear();
        Action prog;
        try { prog = build(); }
        catch (Exception ex) { return $"compile failed: {ex.GetType().Name}: {ex.Message}"; }
        Rt.Stmt = 0;
        try
        {
            prog();
            return "no error raised (output " + Rt.Out.ToString().Trim().Replace(Environment.NewLine, "|") + ")";
        }
        catch (BlitzRuntimeError bre)
        {
            return "Runtime error " + bre.Message + "   [from BlitzRuntimeError.Stmt]";
        }
        catch (Exception ex)
        {
            return Rt.Stmt != 0
                ? $"Runtime error {Rt.Describe(Rt.Stmt, ex)}   [from Rt.Stmt]"
                : $"{ex.GetType().Name} with no Blitz location";
        }
    }

    // -------------------------------------------------------------- control-flow probes
    static void Probes()
    {
        Header("Control-flow probes");
        foreach (var flat in new[] { false, true })
            foreach (var mode in new[] { LineMode.None, LineMode.TryCatch })
            {
                string tag = $"[{(flat ? "labels+goto" : "LoopExpression")}, {mode}]";
                Console.WriteLine($"P1 Gosub from inside a For loop, Return back into it, limit in loop block {tag}: {Probe(() => P1(mode, flat, false), "6")}");
                Console.WriteLine($"P1h same, limit variable hoisted to lambda level {tag}: {Probe(() => P1(mode, flat, true), "6")}");
                Console.WriteLine($"P2 Goto out of two nested For loops {tag}: {Probe(() => P2(mode, flat), "206")}");
                Console.WriteLine($"P3 Goto from outside into a For loop body {tag}: {Probe(() => P3(mode, flat), null)}");
            }
        foreach (var mode in new[] { LineMode.None, LineMode.StaticStore, LineMode.TryCatch })
            Console.WriteLine($"P4 Goto into a multi-line If body (If wrapped as one statement) [{mode}]: {Probe(() => P4(mode), "7")}");
        Console.WriteLine($"P5 Goto into a label inside a multi-line If body, TryCatch wrapping only leaf statements: {Probe(() => P4(LineMode.TryCatch, wrapIf: false), "7")}");
        Console.WriteLine($"P6 block variable read after jumping out of and back into its block (prints tmp then lim): {Probe(ScopeReentry, "0|3")}");
    }

    static string Probe(Func<Action> build, string? expected)
    {
        Rt.Out.Clear();
        try
        {
            var a = build();
            a();
            var o = Rt.Out.ToString().Trim().Replace(Environment.NewLine, "|");
            return expected is null ? $"compiles and runs, output {o}" : (o == expected ? $"OK ({o})" : $"WRONG output {o}, expected {expected}");
        }
        catch (Exception ex)
        {
            return $"FAILS: {ex.GetType().Name}: {ex.Message}";
        }
    }

    // For k = 1 To 3 : Gosub add : Next : Print t : End : .add : t = t + k : Return
    static Action P1(LineMode mode, bool flat, bool hoistLimit)
    {
        var l = new Lines(mode, "p1.bb");
        var k = Variable(typeof(int), "k");
        var t = Variable(typeof(int), "t");
        var add = Label("add");
        var end = Label("end");
        var gs = new B.GosubTable();
        var vars = new List<ParameterExpression> { k, t, gs.Stack, gs.Sp };
        var body = new List<Expression> { gs.Init() };
        body.Add(B.ForTo(l, 1, k, Constant(1), Constant(3), flat, hoistLimit ? vars : null, gs.Gosub(l, 1, add)));
        body.Add(l.S(2, B.Print(t)));
        body.Add(l.S(3, Goto(end)));
        body.Add(Label(add));
        body.Add(l.S(4, Assign(t, Add(t, k))));
        body.Add(gs.Return(l, 5, end));
        body.Add(Label(end));
        return Lambda<Action>(l.Body(Block(typeof(void), vars, body), typeof(void))).Compile();
    }

    // Minimal reproduction of the P1 failure without Gosub:
    // a block-scoped variable keeps its value across a jump out of and back into its block?
    //   Block(var lim) { lim = 3; Goto out; back: Print lim; Goto done }  out: Block(var tmp){ tmp = 0 } Goto back  done:
    static Action ScopeReentry()
    {
        var lim = Variable(typeof(int), "lim");
        var tmp = Variable(typeof(int), "tmp");
        var outL = Label("out");
        var back = Label("back");
        var done = Label("done");
        return Lambda<Action>(Block(typeof(void),
            Block([lim], Assign(lim, Constant(3)), Goto(outL), Label(back), B.Print(lim), Goto(done)),
            Label(outL),
            Block([tmp], Assign(tmp, Constant(0)), B.Print(tmp)),
            Goto(back),
            Label(done))).Compile();
    }

    // For a = 1 To 10 : For b = 1 To 10 : If a * b = 12 Then Goto found : Next : Next : .found : Print a * 100 + b
    static Action P2(LineMode mode, bool flat)
    {
        var l = new Lines(mode, "p2.bb");
        var a = Variable(typeof(int), "a");
        var b = Variable(typeof(int), "b");
        var found = Label("found");
        return Lambda<Action>(l.Body(Block(typeof(void), [a, b],
            B.ForTo(l, 1, a, Constant(1), Constant(10), flat,
                B.ForTo(l, 2, b, Constant(1), Constant(10), flat,
                    l.S(3, IfThen(Equal(Multiply(a, b), Constant(12)), l.S(3, Goto(found)))))),
            Label(found),
            l.S(5, B.Print(Add(Multiply(a, Constant(100)), b)))), typeof(void))).Compile();
    }

    // k = 5 : Goto inside : For k = 1 To 3 : .inside : t = t + k : Next : Print t
    static Action P3(LineMode mode, bool flat)
    {
        var l = new Lines(mode, "p3.bb");
        var k = Variable(typeof(int), "k");
        var t = Variable(typeof(int), "t");
        var inside = Label("inside");
        return Lambda<Action>(l.Body(Block(typeof(void), [k, t],
            l.S(1, Assign(k, Constant(5))),
            l.S(2, Goto(inside)),
            B.ForTo(l, 3, k, Constant(1), Constant(3), flat,
                Label(inside),
                l.S(5, Assign(t, Add(t, k)))),
            l.S(7, B.Print(t))), typeof(void))).Compile();
    }

    // Goto inner : If x = 0 : .inner : Print 7 : EndIf
    static Action P4(LineMode mode, bool wrapIf = true)
    {
        var l = new Lines(mode, "p4.bb");
        var x = Variable(typeof(int), "x");
        var inner = Label("inner");
        Expression ifBody = Block(Label(inner), l.S(4, B.Print(Constant(7))));
        Expression ifStmt = wrapIf
            ? l.S(2, IfThen(Equal(x, Constant(0)), ifBody))
            : IfThen(Equal(x, Constant(0)), ifBody); // only the leaf statements are wrapped
        return Lambda<Action>(l.Body(Block(typeof(void), [x],
            l.S(1, Assign(x, Constant(1))),
            l.S(1, Goto(inner)),
            ifStmt), typeof(void))).Compile();
    }

    // -------------------------------------------------------------- Step 3
    static void Step3(bool quick)
    {
        Header("Step 3: compile time (warm: after the cold compile above). Median of 5, each on a freshly built tree");
        var twiceTable = new Func<int, int>[] { k => k * 2 };
        foreach (var mode in new[] { LineMode.None, LineMode.StaticStore })
            foreach (var count in quick ? new[] { 1000, 5000 } : new[] { 1000, 5000, 20000 })
            {
                var build = new double[5];
                var compile = new double[5];
                var first = new double[5];
                var second = new double[5];
                int ilSize = 0;
                for (int r = -1; r < 5; r++)
                {
                    var sw = Stopwatch.StartNew();
                    var l = new Lines(mode, "gen.bb");
                    var g = Gen.Make(count, l, a => Invoke(ArrayIndex(Constant(twiceTable), Constant(0)), a), 1);
                    var lam = Lambda<Func<int>>(Block(typeof(int), g.Vars, g.Stmts.Append(g.Checksum)));
                    double tb = sw.Elapsed.TotalMilliseconds;
                    sw.Restart();
                    var d = lam.Compile();
                    double tc = sw.Elapsed.TotalMilliseconds;
                    sw.Restart(); Bench.Sink ^= d(); double t1 = sw.Elapsed.TotalMilliseconds;
                    sw.Restart(); Bench.Sink ^= d(); double t2 = sw.Elapsed.TotalMilliseconds;
                    if (r < 0) { ilSize = IlSize(d); continue; } // warm-up
                    build[r] = tb; compile[r] = tc; first[r] = t1; second[r] = t2;
                }
                Console.WriteLine($"{mode,-12} {count,6} stmts: build {Bench.Median(build),8:F1} ms | Compile() {Bench.Median(compile),8:F1} ms {Runs(compile)} | first call (JIT+run) {Bench.Median(first),8:F1} ms | 2nd call {Bench.Median(second),6:F2} ms | IL {ilSize} bytes");
            }

        if (!quick)
        {
            Console.WriteLine("Stress: one lambda of 100,000 statements (single run, StaticStore)");
            try
            {
                var sw = Stopwatch.StartNew();
                var l = new Lines(LineMode.StaticStore, "gen.bb");
                var g = Gen.Make(100_000, l, a => Invoke(ArrayIndex(Constant(twiceTable), Constant(0)), a), 1);
                var lam = Lambda<Func<int>>(Block(typeof(int), g.Vars, g.Stmts.Append(g.Checksum)));
                double tb = sw.Elapsed.TotalMilliseconds;
                sw.Restart(); var d = lam.Compile(); double tc = sw.Elapsed.TotalMilliseconds;
                sw.Restart(); Bench.Sink ^= d(); double t1 = sw.Elapsed.TotalMilliseconds;
                Console.WriteLine($"   build {tb:F0} ms, Compile() {tc:F0} ms, first call (JIT+run) {t1:F0} ms, IL {IlSize(d)} bytes");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"   FAILED: {ex.GetType().Name}: {ex.Message}");
            }
        }

        Header("Is Compile() output JIT-compiled?");
        {
            var lam = Bench.TreeA(LineMode.None, false, 0);
            var compiled = lam.Compile(preferInterpretation: false);
            var interp = lam.Compile(preferInterpretation: true);
            Console.WriteLine($"Compile(false): Method={compiled.Method.GetType().Name} Target={compiled.Target?.GetType().FullName}");
            Console.WriteLine($"Compile(true):  Method={interp.Method.GetType().Name} Target={interp.Target?.GetType().FullName}");
            int n = AItersScaled(quick) / 100;
            var ti = Bench.Time(() => interp(n), 1, 3);
            var tcmp = Bench.Time(() => compiled(n), 1, 3);
            Console.WriteLine($"Bench (a) at {n:N0} iterations: interpreted {ti.Median:F1} ms, compiled {tcmp.Median:F2} ms ({ti.Median / tcmp.Median:F0}x)");
        }
    }

    static int IlSize(Delegate d)
    {
        try
        {
            if (d.Method is System.Reflection.Emit.DynamicMethod dm)
                return dm.GetILGenerator().ILOffset;
            // RTDynamicMethod wrapper: reach the owning DynamicMethod via reflection (spike-only)
            var owner = d.Method.GetType().GetField("m_owner", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(d.Method)
                        ?? d.Method.GetType().GetField("_owner", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(d.Method);
            if (owner is System.Reflection.Emit.DynamicMethod odm) return odm.GetILGenerator().ILOffset;
        }
        catch
        {
            // ignore: IL size is informational only
        }
        return -1;
    }

    static int AItersScaled(bool quick) => quick ? Bench.AIters / 10 : Bench.AIters;

    // -------------------------------------------------------------- Step 4
    static void Step4(bool quick)
    {
        int na = AItersScaled(quick);
        int nb = quick ? Bench.BIters / 10 : Bench.BIters;

        Header($"Step 4a: {na:N0} iterations x 5 ops = {na * 5L:N0} int/float ops (first call, median of 5 after warm-up)");
        var cs = Bench.Time(() => Bench.CsA(na));
        Console.WriteLine($"{"C# direct",-46} first {cs.First,7:F1} ms  median {cs.Median,7:F1} ms  1.00x  {Runs(cs.Runs)}  result {Bench.CsA(na)}");
        void RowA(string name, Func<int, int> f)
        {
            var t = Bench.Time(() => f(na));
            Console.WriteLine($"{name,-46} first {t.First,7:F1} ms  median {t.Median,7:F1} ms  {t.Median / cs.Median:F2}x  {Runs(t.Runs)}  result {f(na)}");
        }
        foreach (var flat in new[] { false, true })
            foreach (var mode in new[] { LineMode.None, LineMode.StaticStore, LineMode.LocalStore, LineMode.TryCatch, LineMode.StaticStoreStep, LineMode.StaticStoreStepVolatile, LineMode.DebugInfo })
                RowA($"ET {mode} {(flat ? "labels+goto" : "LoopExpression")}", Bench.TreeA(mode, flat, 0).Compile());
        Console.WriteLine("Hot loop placed after N filler statements in the same lambda (does a huge main lambda slow its loops?):");
        foreach (var filler in quick ? new[] { 5000 } : new[] { 1000, 5000, 20000 })
            foreach (var mode in new[] { LineMode.None, LineMode.StaticStore })
                RowA($"ET {mode} + {filler} filler stmts", Bench.TreeA(mode, false, filler).Compile());

        Header($"Step 4b: {nb * 20L:N0} calls between two mutually recursive functions");
        var csb = Bench.Time(() => Bench.CsB(nb));
        Console.WriteLine($"{"C# direct static methods",-46} first {csb.First,7:F1} ms  median {csb.Median,7:F1} ms  1.00x  {Runs(csb.Runs)}  result {Bench.CsB(nb)}");
        void RowB(string name, Func<int, int> f)
        {
            var t = Bench.Time(() => f(nb));
            Console.WriteLine($"{name,-46} first {t.First,7:F1} ms  median {t.Median,7:F1} ms  {t.Median / csb.Median:F2}x  {Runs(t.Runs)}  result {f(nb)}");
        }
        RowB("C# static methods, NoInlining", Bench.CsBNoInline);
        RowB("C# through a Func<int,int>[] table", Bench.CsBDelegates);
        RowB("ET Func[] array as closure constant, None", Bench.TreeB(LineMode.None, Bench.TableKind.ClosureArray));
        RowB("ET sealed holder as closure constant, None", Bench.TreeB(LineMode.None, Bench.TableKind.ClosureHolder));
        RowB("ET StrongBox per function, closure const, None", Bench.TreeB(LineMode.None, Bench.TableKind.ClosureStrongBox));
        RowB("ET holder object in static field, None", Bench.TreeB(LineMode.None, Bench.TableKind.StaticHolder));
        foreach (var mode in new[] { LineMode.None, LineMode.StaticStore, LineMode.StaticStoreStep, LineMode.StaticStoreStepVolatile, LineMode.LocalStore, LineMode.TryCatch })
            RowB($"ET static-field table, {mode}", Bench.TreeB(mode, Bench.TableKind.StaticField));
    }

    static void Step4a2(bool quick)
    {
        int na = AItersScaled(quick);
        Header($"Step 4a2 (extra): dense integer loop, {na:N0} iterations x 5 one-op statements");
        var cs = Bench.Time(() => Bench.CsA2(na));
        Console.WriteLine($"{"C# direct",-46} first {cs.First,7:F1} ms  median {cs.Median,7:F1} ms  1.00x  {Runs(cs.Runs)}  result {Bench.CsA2(na)}");
        foreach (var mode in new[] { LineMode.None, LineMode.StaticStore, LineMode.LocalStore, LineMode.TryCatch, LineMode.StaticStoreStep, LineMode.StaticStoreStepVolatile })
        {
            var f = Bench.TreeA2(mode).Compile();
            var t = Bench.Time(() => f(na));
            Console.WriteLine($"{"ET " + mode,-46} first {t.First,7:F1} ms  median {t.Median,7:F1} ms  {t.Median / cs.Median:F2}x  {Runs(t.Runs)}  result {f(na)}");
        }
    }
}
