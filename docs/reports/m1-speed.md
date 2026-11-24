# Milestone 1 speed check (Task A11, regenerated after the final-review fixes)

**Gate verdict: PASS.** Benchmark (a) is 1.00x of C#. Benchmark (b), the 20M-call Ping/Pong, is **1.99x** in release mode (20.3 ms against C# 10.1 ms, median of three full runs; the plan's limit is 3x). Before the final-review fixes it was 2.97x on the same machine and day (3.12x in the first version of this report). Every release-mode benchmark is now at or under 2.2x of C#; the worst are object fields (2.16x) and `For Each` (1.65x). Debug mode (no gate) is still over 3x on the calls (5.5x), `Select` (4.0x) and the 2-D array pass (4.0x).

What changed (final review, branch `milestone-1`, commits `f784045`..`24424f9`; the full before/after per step is in the fix report):

- **Calls (P2).** A function no longer saves and restores its caller's statement id; the caller stores its id again after a call only when something later in the same statement can still fail (release and debug). In release mode a statement that cannot fail stores no id at all. Only functions that are targets of back edges of the call graph (so on a recursion cycle) check the stack. Ping/Pong: 2.97x -> 2.65x -> 2.59x -> 1.99x after the three steps.
- **`Select` (P1, and final-review item 12).** A condition now uses a comparison's boolean directly (3.36x -> 2.22x), and a `Select` over an int with constant `Case` values is one switch (2.22x -> 1.04x).
- **Dense statements (P2 ii).** 1.56x -> 1.00x: none of the five statements can fail, so release mode stores no statement id there.
- **Debug mode (item 6, P3).** One pause block per function instead of a locals snapshot in every statement: debug compile of the 5,000-statement synthetic program 871-884 ms -> 479-545 ms. The debug-mode array subscript check is now inlined by the JIT (2-D arrays 5.37x -> 4.03x).

Bench code: `tools/BlitzBench/` (in `Bolt.sln`). Reproduce with `dotnet run -c Release --project tools/BlitzBench -- --cpu 12` (speed table) and `-- --cpu 12 --compile <file under _release | synthetic>` (compile times).

## Machine and method

- Same machine as the two spikes: Intel Core Ultra 9 275HX (8 performance + 16 efficiency cores), 32 GB RAM, Windows 11 (10.0.26300), .NET 10 runtime (the newest installed, 10.0.6), SDK 10.0.202. Release build, default tiered compilation, High process priority, **pinned to logical CPU 12 (a performance core)**.
- Each program is compiled once with `BlitzProgram.LoadFromText` (release mode: `Debug = false`; debug mode: `Debug = true`), with a `TestHost`. Only `Run()` is timed (`Stopwatch` around the call; `Load` and the host's output are outside it). Each benchmark prints one checksum line. **Every one of the 18 Blitz programs, in both modes, printed the same checksum as its C# version.**
- Per benchmark and per column: one first call, then warm-up calls for at least 400 ms (and at least two), then 5 timed calls; the median of the 5. The whole table was run three times and the table shows the median of the three medians. (A first version warmed up with one call only; it showed debug `Ping/Pong` at 112 ms and `Gosub` at 44 ms instead of 52 and 31. The runtime's own C# helpers that compiled code calls start at tier 0 and are promoted by a background timer, so one warm-up run is not enough. All numbers below use the longer warm-up.)
- C# baselines: static methods, `NoInlining | AggressiveOptimization` (so tiering does not distort them, as in the storage report), plain `int`/`float`/`string`, a sealed class for objects, a linked list for `For Each`. Where a Blitz command is measured, the C# loop calls the same command method (`MathCommands.Floor`, `MathCommands.Rnd`, `BankCommands.PeekByte`) with a real `BlitzRuntime`, so the ratio isolates what compiled code adds to the call, not the command's own work. Float-to-string calls `BlitzConvert.ToString(float)`, the runtime's own conversion.
- **Baseline drift for (b).** The first spike measured C# `NoInlining` Ping/Pong at 12.7 ms (11.4 without `NoInlining`). Here it is 9.1-9.5 ms, with or without `AggressiveOptimization` on the callees (rows 3 and 3b). I did not find why; the C# disassembly was not inspected. The tree's own time here (28.5 ms) is the real compiler's, not the spike's hand-built tree (12.7 ms).
- Iteration counts are in the table. Where the brief left the form open: `Floor`/`Rnd` loops are 20M calls feeding an int sum; the bank test is 2M `PokeByte` + 2M `PeekByte`; `Mid`/`Len` is 5M; the 2-D array pass is `m(i,j) = m(i,j) * 0.5 + 1.0 : t = t + m(i,j)` over 1000x1000, 20 passes; `Select` has 8 `Case` blocks on `i And 7`.

## Results

Median ms; ratio = Blitz / C#. "rel" is release mode, "dbg" debug mode. Each cell is the median of three full runs of the table (each run itself the median of 5 timed calls after warm-up), pinned to CPU 12. The "before" columns are the same three-run medians of the code before the final-review fixes (HEAD `3c7e630`), measured the same day.

| # | Benchmark | C# ms | rel ms | rel x | rel x before | dbg ms | dbg x | dbg x before |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| 1a | (a) 20M x `a=a+i : c=c+(a And 255) : f=f*0.999+1.0`, locals in a function | 23.4 | 23.5 | 1.00 | 1.01 | 23.4 | 1.00 | 1.00 |
| 1b | same, locals in the main program | 23.4 | 23.4 | 1.00 | 1.01 | 23.4 | 1.00 | 1.00 |
| 2 | dense: 20M x 5 one-op int statements | 7.5 | 7.5 | 1.00 | 1.56 | 13.8 | 1.84 | 2.17 |
| 3 | **(b)** `Ping`/`Pong` to depth 20, 1M times (20M calls) | 10.1 | 20.3 | 1.99 | 2.97 | 55.4 | 5.46 | 6.44 |
| 3b | (b) with `AggressiveOptimization` C# callees | 10.1 | 20.3 | 2.00 | 2.96 | 56.4 | 5.53 | 6.40 |
| 3c | (b) diagnosis: C# + stack check on every call | 24.1 | 20.2 | 0.84 | 1.27 | 55.6 | 2.31 | 2.78 |
| 3d | (b) diagnosis: C# + stack check + statement-id stores | 29.4 | 20.2 | 0.69 | 1.00 | 55.1 | 1.88 | 2.25 |
| 4a | (a) over `Global`s, loop in main | 50.7 | 50.7 | 1.00 | 1.00 | 50.7 | 1.00 | 1.00 |
| 4b | (a) over `Global`s, loop in a function | 50.7 | 50.7 | 1.00 | 1.00 | 50.7 | 1.00 | 1.00 |
| 5a | `For Each`, 1,000 objects x 20,000 passes | 24.0 | 39.5 | 1.65 | 1.64 | 48.3 | 2.01 | 1.59 |
| 5b | (a) on one object's fields (local `p.P`), 20M | 23.4 | 50.6 | 2.16 | 2.16 | 50.6 | 2.17 | 2.16 |
| 6a | `Dim` int(1M), sum and update, 20 passes | 7.6 | 11.6 | 1.53 | 1.84 | 20.6 | 2.72 | 2.74 |
| 6b | `Dim` float(1000,1000), 20 passes | 12.8 | 23.5 | 1.84 | 1.84 | 52.1 | 4.03 | 5.37 |
| 7a | 2M concatenations + `Len`, reset every 100 | 60.4 | 62.2 | 1.02 | 1.08 | 62.7 | 1.04 | 1.08 |
| 7b | 2M `s$ = f#` | 163.9 | 164.4 | 1.00 | 1.04 | 163.4 | 1.00 | 1.01 |
| 7c | 5M `Len(Mid(s, k, 5))` | 13.0 | 15.0 | 1.15 | 1.25 | 15.6 | 1.21 | 1.29 |
| 8a | 20M `Floor` | 101.0 | 104.2 | 1.03 | 1.03 | 105.0 | 1.04 | 1.04 |
| 8b | 20M `Rnd` (takes the runtime) | 70.5 | 70.4 | 1.00 | 1.02 | 70.4 | 1.00 | 1.03 |
| 8c | 2M `PokeByte` + `PeekByte` | 10.4 | 10.8 | 1.04 | 1.06 | 11.8 | 1.14 | 1.30 |
| 9a | 20M `Gosub`/`Return` | 26.1 | 35.3 | 1.35 | 1.65 | 43.2 | 1.66 | 1.65 |
| 9b | 20M `Select` with 8 cases | 8.4 | 8.3 | 0.99 | 3.36 | 33.7 | 4.03 | 4.75 |
Rows 3c and 3d are not Blitz benchmarks: they are the C# loop of row 3 with the old compiler's per-call work added by hand (a stack check on every call; plus statement-id saves and stores), kept to show what the calls cost before. The Blitz code now does less than either, so their ratios are below 1. Every Blitz program printed the same checksum as its C# version in both modes, in every run.

## Compile times

`BlitzProgram.Load` (parse, bind, build trees, emit storage types, compile all delegates; includes read of the file). Two fresh processes each, pinned to CPU 12. "First" is the first load in a fresh process (release mode), so it includes JIT of the compiler itself. "Warm" is the median of 7 further loads in the same process.

| Program | Size | First (release) | Warm release | Warm debug |
|---|---:|---:|---:|---:|
| `Games/wing_ring/wing_ring.bb` | 49 KB | 350-353 ms | 250-280 ms | 244-261 ms |
| `Games/TunnelRun/tr.bb` | 20 KB | 237 ms | 166-196 ms | 149-253 ms |
| `Games/bb3d_asteroids/EdzUpAsteroids.bb` | 23 KB | 180-252 ms | 65-91 ms | 129 ms |
| Synthetic, 5,500 lines (about 5,000 statements in the main program: assignments, calls, `If`, `For`) | 160 KB | 550-563 ms | 455-546 ms | 515-545 ms |

The three corpus rows are from the first version of this report and were not measured again. The synthetic row is the final code; before the final-review fixes it was 449-536 ms warm in release and 900-910 ms warm in debug (the debug figure is the one item 6 addressed: debug mode now costs no more to compile than release). The first spike measured 16-19 ms for 5,000 statements of a hand-built tree, so the real compiler is still about 25 times that; I did not profile where the time goes. A 5,000-statement main program is past the JIT's size limit (spike Finding 3).

## Findings, ranked by impact

1. **Calls are 2.0x in release (gate pass), 5.5x in debug.** What is left in release per call is the delegate invoke through the program's function table, one statement-id store in the calling statement (Ping and Pong each have one statement that calls), and a stack check on one function of each cycle (Ping, not Pong). Debug mode adds `DebugState.Enter`/`Leave` per call and the pause check per statement.
2. **Object field access is 2.2x on one object, 1.65x in `For Each`.** The JIT's disassembly shows the liveness check fully inlined into the compiled code (only the call that throws "Object does not exist" stays a call); what costs is the test of the object's deleted flag before each of the seven field accesses per iteration, which the JIT cannot hoist past the field stores. A cheaper scheme (checking once per statement, or after the last statement that can delete) belongs to the object-list work, not to the compiler.
3. **Debug mode is over 3x on calls (5.5x), `Select` (4.0x) and 2-D arrays (4.0x).** Every debug statement still stores its id and asks `PauseRequested()` (inlined: one volatile read); the pause block (item 6) made the code smaller but jumps back into loops from outside them, which made `For Each` slower in debug mode (1.59x -> 2.01x) and the dense loop faster (2.17x -> 1.84x). Checking only at loop back-edges and function entries would cut more, but stepping would then no longer stop at every statement.
4. **`Dim` arrays are 1.5x (1-D) and 1.8x (2-D) in release.** One CLR array access on the flattened index, plus the 2-D index arithmetic with the scale read from storage each time.
5. **`Gosub`/`Return` is 1.35x.** The return-site stack is a helper call per `Gosub` and per `Return`.
6. **Everything else is within 1.2x:** locals, globals, the dense loop, strings, commands with or without the runtime, banks and `Select`.

## What a Blitz programmer should expect

In a release run a program that loops over numbers, strings, globals, arrays and commands runs about as fast as hand-written C#: usually within a few percent, at most twice as slow. That includes small functions and recursion, which used to be the slowest part (now about twice C#), and `Select`, which now compiles to the same jump table C# uses. Reading and writing the fields of `Type` objects is about twice as slow as C# fields. In debug mode (the editor's default) programs run one to five and a half times slower than C#, worst for tight loops full of calls, `Select` or 2-D array accesses; release mode is the one to use for speed. None of these numbers include the drawing and sound commands, which do not exist yet.
