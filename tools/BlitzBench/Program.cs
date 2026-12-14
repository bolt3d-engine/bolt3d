using System.Diagnostics;
using Bolt.Blitz;
using BlitzBench;

// dotnet run -c Release --project tools/BlitzBench -- [--cpu N] [--only 1a,3] [--runs N]    speed table
// dotnet run -c Release --project tools/BlitzBench -- --compile <what> [--cpu N]            compile times
// dotnet run -c Release --project tools/BlitzBench -- --sprites | --3d [--cpu N]             2D and 3D drawing (opens windows)
int cpu = -1, runs = 5;
HashSet<string>? only = null;
string? compileWhat = null;
for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--cpu") cpu = int.Parse(args[++i]);
    else if (args[i] == "--runs") runs = int.Parse(args[++i]);
    else if (args[i] == "--only") only = args[++i].Split(',').ToHashSet();
    else if (args[i] == "--compile") compileWhat = args[++i];
}
if (cpu >= 0 && OperatingSystem.IsWindows())
{
    Process.GetCurrentProcess().ProcessorAffinity = (IntPtr)(1L << cpu);
    Console.WriteLine($"Pinned to logical CPU {cpu}");
}
try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.High; } catch { }

if (compileWhat is not null) return CompileTimes.Run(compileWhat);
if (args.Contains("--sprites")) return SpriteBench.Run();   // D5b: sprite batching baseline (opens windows)
if (args.Contains("--3d")) return World3DBench.Run();        // B6: the 21 samples/mak programs and the stress scenes (opens windows)

var rt = new BlitzRuntime(new TestHost(), new BlitzRunOptions());

const int N = 20_000_000;
var cases = new (string Id, string Name, string Blitz, Func<string> Cs)[]
{
    ("1a", "(a) 20M x 3 stmts, locals in a function", Sources.SpikeFunction, () => CSharp.Spike(N)),
    ("1b", "(a) 20M x 3 stmts, locals in main", Sources.SpikeMain, () => CSharp.Spike(N)),
    ("2", "dense 20M x 5 one-op int stmts", Sources.Dense, () => CSharp.Dense(N)),
    ("3", "(b) Ping/Pong depth 20, 1M x (20M calls)", Sources.PingPong, () => CSharp.PingPong(1_000_000)),
    ("3b", "(b) again, C# callees AggressiveOptimization", Sources.PingPong, () => CSharp.PingPongAo(1_000_000)),
    ("3c", "(b) diagnosis: C# + stack check per call", Sources.PingPong, () => CSharp.PingPongCheck(1_000_000)),
    ("3d", "(b) diagnosis: C# + stack check + statement ids", Sources.PingPong, () => CSharp.PingPongStatements(1_000_000)),
    ("4a", "(a) over Globals, loop in main", Sources.GlobalsMain, () => CSharp.SpikeGlobals(N)),
    ("4b", "(a) over Globals, loop in a function", Sources.GlobalsFunction, () => CSharp.SpikeGlobals(N)),
    ("5a", "For Each 1,000 objects x 20,000 passes", Sources.ForEach, () => CSharp.ForEach(1000, 20000)),
    ("5b", "(a) on one object's fields, 20M", Sources.OneObject, () => CSharp.OneObject(N)),
    ("5c", "1M New + Delete, 5 fields, 100 at a time", Sources.NewDelete, () => CSharp.NewDelete(10_000, 100)),
    ("6a", "Dim int(1M) sum+update x 20", Sources.IntArray, () => CSharp.IntArray(1_000_000, 20)),
    ("6b", "Dim float(1000,1000) x 20 passes", Sources.FloatArray2D, () => CSharp.FloatArray2D(1000, 20)),
    ("7a", "2M concatenations + Len, reset every 100", Sources.Concat, () => CSharp.Concat(2_000_000)),
    ("7b", "2M float to string (s$ = f#)", Sources.FloatToString, () => CSharp.FloatToString(2_000_000)),
    ("7c", "5M Len(Mid(s, k, 5))", Sources.MidLen, () => CSharp.MidLen(5_000_000)),
    ("8a", "20M Floor (no runtime)", Sources.Floor, () => CSharp.Floor(N)),
    ("8b", "20M Rnd (takes the runtime)", Sources.Rnd, () => CSharp.Rnd(rt, N)),
    ("8c", "2M PokeByte + PeekByte on a bank", Sources.Bank, () => CSharp.Bank(rt, 2_000_000)),
    ("9a", "20M Gosub/Return", Sources.Gosub, () => CSharp.Gosub(N)),
    ("9b", "20M Select with 8 cases", Sources.Select8, () => CSharp.Select8(N)),
};

// One call (the first), warm-up calls (at least 2 and 400 ms), then `runs` timed calls; the median. The function returns the checksum; the time
// is measured by the caller around the whole call, except for Blitz programs, which pass their own Run() timer.
static (double Ms, string Check) Measure(Func<(string Check, double Ms)> f, int runs)
{
    var check = f().Check;
    // Warm up for at least 400 ms (and twice): the runtime's own C# helpers that compiled code calls start at tier 0 and
    // are promoted by a background timer, which a single warm-up run would not wait for.
    var warm = Stopwatch.StartNew();
    for (int w = 0; w < 2 || warm.ElapsedMilliseconds < 400; w++) f();
    var times = new List<double>();
    for (int i = 0; i < runs; i++)
    {
        var (r, ms) = f();
        times.Add(ms);
        if (r != check) check += " UNSTABLE:" + r;
    }
    times.Sort();
    return (times[times.Count / 2], check);
}

Console.WriteLine($"{"id",-3} {"benchmark",-44} {"C# ms",8} {"rel ms",8} {"x",6} {"dbg ms",9} {"x",6}  checksum");
foreach (var (id, name, blitz, cs) in cases)
{
    if (only is not null && !only.Contains(id)) continue;
    var c = Measure(() =>
    {
        var sw = Stopwatch.StartNew();
        var r = cs();
        return (r, sw.Elapsed.TotalMilliseconds);
    }, runs);
    var ms = new double[2];
    var checks = new string[2];
    for (int mode = 0; mode < 2; mode++)
    {
        var host = new TestHost();
        var program = BlitzProgram.LoadFromText(id + ".bb", blitz, new BlitzRunOptions { Debug = mode == 1, Host = host });
        var t = Measure(() =>
        {
            host.Output.GetStringBuilder().Clear();
            var sw = Stopwatch.StartNew();
            program.Run();
            var elapsed = sw.Elapsed.TotalMilliseconds;
            return (host.Output.ToString().Trim(), elapsed);
        }, runs);
        ms[mode] = t.Ms;
        checks[mode] = t.Check;
    }
    var ok = checks[0] == c.Check && checks[1] == c.Check ? c.Check : $"MISMATCH cs={c.Check} rel={checks[0]} dbg={checks[1]}";
    Console.WriteLine($"{id,-3} {name,-44} {c.Ms,8:F1} {ms[0],8:F1} {ms[0] / c.Ms,6:F2} {ms[1],9:F1} {ms[1] / c.Ms,6:F2}  {ok}");
}
return 0;
