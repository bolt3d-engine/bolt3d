using System.Runtime.CompilerServices;
using Bolt.Blitz;

namespace BlitzBench;

/// <summary>The C# side of every benchmark: the loop a C# programmer would write for the same job, returning the same
/// checksum text the Blitz program prints. All are NoInlining and fully optimised from the first call, so the baseline
/// is not distorted by tiering (see the storage report, finding 5).</summary>
static class CSharp
{
    const MethodImplOptions O = MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization;

    [MethodImpl(O)]
    public static string Spike(int n)
    {
        int a = 0, c = 0; float f = 0;
        for (int i = 1; i <= n; i++) { a = a + i; c = c + (a & 255); f = f * 0.999f + 1.0f; }
        return $"{a},{c},{(int)MathF.Round(f)}";
    }

    static int ga, gc; static float gf;

    [MethodImpl(O)]
    public static string SpikeGlobals(int n)
    {
        ga = 0; gc = 0; gf = 0;
        for (int i = 1; i <= n; i++) { ga = ga + i; gc = gc + (ga & 255); gf = gf * 0.999f + 1.0f; }
        return $"{ga},{gc},{(int)MathF.Round(gf)}";
    }

    [MethodImpl(O)]
    public static string Dense(int n)
    {
        int a = 0, b = 0, c = 0, d = 0, e = 0;
        for (int i = 1; i <= n; i++) { a = a + i; b = b ^ a; c = c + b; d = d - i; e = e ^ c; }
        return (a + b + c + d + e).ToString();
    }

    [MethodImpl(MethodImplOptions.NoInlining)] static int Ping(int n) => n == 0 ? 0 : Pong(n - 1) + 1;
    [MethodImpl(MethodImplOptions.NoInlining)] static int Pong(int n) => n == 0 ? 0 : Ping(n - 1) + (n & 1);

    [MethodImpl(O)]
    public static string PingPong(int m)
    {
        int s = 0;
        for (int i = 1; i <= m; i++) s += Ping(19);
        return s.ToString();
    }

    // The same calls with the callees fully optimised from the first call (no tier-up), the strict baseline.
    [MethodImpl(O)] static int PingAo(int n) => n == 0 ? 0 : PongAo(n - 1) + 1;
    [MethodImpl(O)] static int PongAo(int n) => n == 0 ? 0 : PingAo(n - 1) + (n & 1);

    [MethodImpl(O)]
    public static string PingPongAo(int m)
    {
        int s = 0;
        for (int i = 1; i <= m; i++) s += PingAo(19);
        return s.ToString();
    }

    // Diagnosis only: what the compiler adds to every call, added by hand to the C# loop. (1) the stack check on entry;
    // (2) the check plus the statement-id bookkeeping: save the caller's id on entry, an id store before the If and before
    // the Return, restore on exit (the shape Context.FunctionFrame and Context.Statement emit).
    [MethodImpl(O)] static int PingCk(int n) { if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) throw new InvalidOperationException(); return n == 0 ? 0 : PongCk(n - 1) + 1; }
    [MethodImpl(O)] static int PongCk(int n) { if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) throw new InvalidOperationException(); return n == 0 ? 0 : PingCk(n - 1) + (n & 1); }

    [MethodImpl(O)]
    public static string PingPongCheck(int m)
    {
        int s = 0;
        for (int i = 1; i <= m; i++) s += PingCk(19);
        return s.ToString();
    }

    static int statement;
    [MethodImpl(O)] static int PingSt(int n) { if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) throw new InvalidOperationException(); int caller = statement; statement = 1; int r; if (n == 0) r = 0; else { statement = 2; r = PongSt(n - 1) + 1; } statement = caller; return r; }
    [MethodImpl(O)] static int PongSt(int n) { if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) throw new InvalidOperationException(); int caller = statement; statement = 3; int r; if (n == 0) r = 0; else { statement = 4; r = PingSt(n - 1) + (n & 1); } statement = caller; return r; }

    [MethodImpl(O)]
    public static string PingPongStatements(int m)
    {
        int s = 0;
        for (int i = 1; i <= m; i++) s += PingSt(19);
        return s.ToString();
    }

    sealed class E { public int X; public float F; public string Name = ""; public E? Next; }

    [MethodImpl(O)]
    public static string ForEach(int objects, int passes)
    {
        E? first = null, last = null;
        for (int i = 1; i <= objects; i++)
        {
            var e = new E { Name = "ab" + i };
            if (last is null) first = e; else last.Next = e;
            last = e;
        }
        int t = 0;
        for (int p = 1; p <= passes; p++)
            for (var e = first; e is not null; e = e.Next)
            { e.X = e.X + 1; t = t + e.X + e.Name.Length; e.F = e.F + 1; }
        return $"{t},{first!.X},{(int)MathF.Round(first.F)}";
    }

    sealed class D { public int X; public float F; public string? Name; public D? Other; public int Y; public D? Next, Prev; }

    /// <summary>The same rounds on a doubly linked list; a deleted object is unlinked and its references cleared.</summary>
    [MethodImpl(O)]
    public static string NewDelete(int rounds, int objects)
    {
        int t = 0;
        for (int i = 1; i <= rounds; i++)
        {
            D? first = null, last = null, prev = null;
            for (int k = 1; k <= objects; k++)
            {
                var d = new D { X = k, F = k, Name = "n", Other = prev, Y = i, Prev = last };
                if (last is null) first = d; else last.Next = d;
                last = d;
                prev = d;
            }
            for (var d = first; d is not null;)
            {
                var n = d.Next;
                t = t + d.X;
                if (n is not null) n.Prev = null;
                d.Name = null; d.Other = null; d.Next = null;
                d = n;
            }
        }
        return t.ToString();
    }

    sealed class P { public int A; public int C; public float F; }

    [MethodImpl(O)]
    public static string OneObject(int n)
    {
        var p = new P();
        for (int i = 1; i <= n; i++) { p.A = p.A + i; p.C = p.C + (p.A & 255); p.F = p.F * 0.999f + 1.0f; }
        return $"{p.A},{p.C},{(int)MathF.Round(p.F)}";
    }

    [MethodImpl(O)]
    public static string IntArray(int size, int passes)
    {
        var a = new int[size];
        int s = 0;
        for (int p = 1; p <= passes; p++)
            for (int i = 0; i < size; i++) { a[i] = a[i] + i; s = s + a[i]; }
        return s.ToString();
    }

    [MethodImpl(O)]
    public static string FloatArray2D(int side, int passes)
    {
        var m = new float[side, side];
        float t = 0;
        for (int p = 1; p <= passes; p++)
            for (int i = 0; i < side; i++)
                for (int j = 0; j < side; j++) { m[i, j] = m[i, j] * 0.5f + 1.0f; t = t + m[i, j]; }
        return ((int)MathF.Round(t)).ToString();
    }

    [MethodImpl(O)]
    public static string Concat(int n)
    {
        string s = ""; int total = 0;
        for (int i = 1; i <= n; i++)
        {
            s = s + BlitzConvert.ToString(i);
            total = total + s.Length;
            if (i % 100 == 0) s = "";
        }
        return total.ToString();
    }

    [MethodImpl(O)]
    public static string FloatToString(int n)
    {
        float f = 0; int t = 0;
        for (int i = 1; i <= n; i++) { f = f + 0.37f; string s = BlitzConvert.ToString(f); t = t + s.Length; }
        return t.ToString();
    }

    [MethodImpl(O)]
    public static string MidLen(int n)
    {
        string s = "The quick brown fox jumps over the lazy dog"; int t = 0;
        for (int i = 1; i <= n; i++) t = t + StringCommands.Mid(s, i % 30 + 1, 5).Length;
        return t.ToString();
    }

    [MethodImpl(O)]
    public static string Floor(int n)
    {
        float f = 0; int t = 0;
        for (int i = 1; i <= n; i++) { t = t + (int)MathF.Round(MathCommands.Floor(f)); f = f + 0.5f; }
        return t.ToString();
    }

    [MethodImpl(O)]
    public static string Rnd(BlitzRuntime rt, int n)
    {
        MathCommands.SeedRnd(rt, 7);
        int t = 0;
        for (int i = 1; i <= n; i++) t = t + (int)MathF.Round(MathCommands.Rnd(rt, 0, 100));
        return t.ToString();
    }

    [MethodImpl(O)]
    public static string Bank(BlitzRuntime rt, int n)
    {
        int b = BankCommands.CreateBank(rt, 1024), t = 0;
        for (int i = 0; i < n; i++) { BankCommands.PokeByte(rt, b, i & 1023, i); t = t + BankCommands.PeekByte(rt, b, i & 1023); }
        return t.ToString();
    }

    static int gt;
    [MethodImpl(MethodImplOptions.NoInlining)] static void Bump(int i) { gt = gt + i; }

    [MethodImpl(O)]
    public static string Gosub(int n)
    {
        gt = 0;
        for (int i = 1; i <= n; i++) Bump(i);
        return gt.ToString();
    }

    [MethodImpl(O)]
    public static string Select8(int n)
    {
        int t = 0;
        for (int i = 1; i <= n; i++)
        {
            switch (i & 7)
            {
                case 0: t = t + 1; break;
                case 1: t = t + i; break;
                case 2: t = t - i; break;
                case 3: t = t ^ i; break;
                case 4: t = t + (i >> 1); break;
                case 5: t = t - 3; break;
                case 6: t = t ^ (i << 2); break;
                case 7: t = t + 7; break;
            }
        }
        return t.ToString();
    }
}
