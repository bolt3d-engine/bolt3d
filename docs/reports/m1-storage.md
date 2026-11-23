# Storage measurement for Milestone 1 (Task A1)

**Question:** should compiled Blitz code keep program state in shared static tables (approach 1), or in a small type emitted per program with `Reflection.Emit` (approach 2)? The design's rule: keep approach 2 if it works on .NET 10 and is no more than 10% slower than approach 1 on any of the four cases; otherwise approach 1.

**Decision: approach 2 is kept.** It works on .NET 10 with `AssemblyBuilderAccess.RunAndCollect` (every check in Question 2 passed). On the four cases it is between 0.76x and 1.00x of approach 1, apart from strings, where its median ranged from 0.97x to 1.07x run to run. One refinement is recommended (Finding 1): keep globals, function delegates and type lists as **instance fields of one emitted program object**, which a plain C# static slot points at, rather than as static fields. Collectible static fields cost a helper call each time a function runs. That cost does not show in the four cases, but it makes a small function that touches a global 1.25x slower than approach 1.

**Passing the runtime to commands:** read it from a **plain C# static field** at each call (`Expression.Field(null, slotField)`). That costs the same as a C# local (1.00x) and the same as threading a parameter through every function. `AsyncLocal` costs 4.6-9.8x, an emitted collectible static 2.3-4.4x inside functions, and a tree constant 1.13-1.37x.

Spike code: `spikes/StorageSpike/Program.cs` (throwaway, not in `Bolt.sln`). Reproduce with `dotnet run -c Release --project spikes/StorageSpike -- --cpu 12`. The `dense` and `disasm` options run the investigations below.

## Machine and method

- Same machine as the expression-tree spike: Intel Core Ultra 9 275HX (8 performance + 16 efficiency cores), 32 GB RAM, Windows 11 (10.0.26300), .NET 10.0.6 runtime, SDK 10.0.202. Release build, High process priority, **pinned to logical CPU 12 (a performance core)**.
- Each benchmark is called once (the "first" call), called once more to warm up, then timed 5 times; the median of those 5 is its result. I ran the whole program three times, and the tables show the median of the three medians. I made one further run with `DOTNET_TieredCompilation=0`, and it agreed (column "TC=0").
- Every tree is built once against a small `IStorage` interface (global / field / function / new / type list), the shape the design asks for, so the two approaches run the same trees and only the storage expressions differ. Every variant returns a checksum, and all variants of a case returned the same checksum.
- **Approach 1:** `Tables.Ints/Floats/Strs` (`int[]`, `float[]`, `string[]`, slot per global), `Tables.Fns` (`Delegate[]`, cast to the function's delegate type at each call), `Tables.Types` (`BlitzType[]` list heads), objects as one `GenericObject : BlitzObject` with `int[]/float[]/string[]` field arrays. `Delete` nulls the arrays, so a field read of a deleted object fails without an explicit check.
- **Approach 2:** `AssemblyBuilder.DefineDynamicAssembly(..., RunAndCollect)`. It defines one public static class `Blitz.Program` with a static field per global, per function delegate and per type list, plus a runtime slot. It also defines one sealed class per Blitz `Type`, deriving from the spike's C# `BlitzObject` (list links, `Deleted` flag), with real public fields. The only emitted method bodies are the default constructors that `DefineDefaultConstructor` generates. Code is still expression trees, compiled with `LambdaExpression.Compile()`. Real fields survive `Delete`, so **approach 2 needs an explicit `Deleted` check on every field access** to report "Object does not exist". The decision uses the rows that include that check. Other rows are for diagnosis: `Run` (non-collectible), no `Deleted` check, and the "program object" variant of Finding 1.
- C# baselines are marked `[AggressiveOptimization]`. Compiled lambdas are DynamicMethods, which the JIT compiles fully optimised at once (finding 4 of the earlier spike). Without the attribute, the shorter C# baselines spent their runs in tier-0 code and looked 2x slower than the trees.

## Results (median ms; ratio to approach 1)

The four cases of the brief (rows 1, 2a/2b, 3a/3b, 4), plus two extra rows (1b, 3c) that probe what the four cases hide.

| Case | C# | A1 tables | **A2 collectible, Deleted check** | A2 program object (cast), Deleted check | A2 non-collectible `Run` | TC=0, A2 col. 3 vs A1 |
|---|---|---|---|---|---|---|
| 1 globals: 20M x (`a = a + i : c = c + (a And 255) : f = f * 0.999 + 1`), 100M ops | locals 23.2, statics 50.8 | 50.5 | **50.3 (1.00)** | 50.8 (1.01) | 50.4 (1.00) | 0.97 |
| 1b (extra) dense int globals: 20M x 5 one-op statements | locals 7.5, statics 26.7 | 15.8 | **26.9 (1.70)** | 26.9 (1.70) | 28.5 (1.80) | 1.81 |
| 2a object fields, one object in a local: 20M x 3 statements, 100M ops | 23.3 | 50.4 | **50.5 (1.00)** | 50.5 (1.00) | 51.9 (1.03) | 1.00 |
| 2b object fields, `For Each` over 1,000 objects x 20,000 passes (`e\x = e\x + 1 : t = t + e\x + Len(e\name) : e\f = e\f + 1`) | 23.4 | 43.3 | **36.4 (0.84)** | 36.3 (0.84) | 23.7 (0.55)* | 0.84 |
| 3a 20M calls `Mix#(a%, b#, s$)` | 11.7 (delegate 19.5) | 15.4 | **11.7 (0.76)** | 14.3 (0.93) | 11.9 (0.77) | 0.75 |
| 3b 20M calls `Tick%()` | 11.7 (delegate 19.3) | 12.8 | **11.6 (0.91)** | 11.7 (0.91) | 11.6 (0.91) | 0.75 |
| 3c (extra) 20M calls `Bump%()`: `counter = counter + 1 : Return counter` | 14-21 | 18.6 | **23.3 (1.25)** | 16.2 (0.87) | 11.8 (0.63) | 1.22 |
| 4 strings: 2M x `s = s + Str(i)` (see note), then `total = total + Len(s)`; `s`, `total` global | 26.0 | 26.3 | **25.5 (0.97)** | 26.9 (1.02) | 26.0 (0.99) | 1.06 |

\* without the `Deleted` check; 2b with `Run` + check was not measured, and the collectible run without the check was 23.3 (0.54).

**Applying the rule** to the four cases: case 1 1.00, case 2 1.00 / 0.84, case 3 0.76 / 0.91, case 4 0.97 (same code with and without the `Deleted` check ranged 0.97-1.07 between runs: the string case is allocation-bound and its run-to-run spread is about ±10%). No case is more than 10% slower: **approach 2 is kept.**

**Case 4 note.** The brief says "2M `s = s + Str(i)` then `Len`". Taken literally (one string grown 2M times) that is quadratic: the final string would hold about 13M characters, and the copying would total terabytes, which is hours of run time. I kept 2M concatenations but reset `s` every 100 appends (20,000 x 100), so each copy is short. The case still measures what it is for: a string global read and written on every iteration, plus `Str` and `Len` calls.

## Question 1: passing the runtime to a command

20M calls of `Trivial(BlitzRuntime rt, int x) => x ^ rt.Seed`, both as `NoInlining` (realistic for a real command) and inlinable. Medians of three runs; ratio to C# with `rt` in a local.

| Where the tree gets `rt` | main loop, NoInlining | main loop, inlinable | inside a Blitz function `W(x)` called 20M times, NoInlining | same, inlinable |
|---|---|---|---|---|
| C# baseline, `rt` in a local | 11.8 (1.00) | 5.8 (1.00) | n/a | n/a |
| **plain C# static field** | **11.7 (1.00)** | **5.3 (0.91)** | **15.6 (1.32)** | **11.7 (2.02)** |
| lambda parameter threaded through every function | 11.7 (0.99) | 5.2 (0.91) | 15.7 (1.33) | 11.7 (2.04) |
| emitted static field, non-collectible | 11.7 (1.01) | 5.2 (0.90) | 15.5 (1.32) | 11.7 (2.02) |
| emitted static field, collectible | 11.8 (1.01) | 5.2 (0.90) | **27.2 (2.31)** | **23.4 (4.05)** |
| field of the emitted program object (Finding 1) | 12.3 (1.05) | 5.3 (0.92) | 15.8 (1.34) | 13.5 (2.34) |
| `[ThreadStatic]` C# field | 11.7 (0.99) | 5.3 (0.91) | 20.0 (1.70) | 20.1 (3.45) |
| `BlitzRuntime.Current` (`AsyncLocal`) | 54.8 (4.66) | 46.8 (8.11) | not measured | not measured |
| tree constant (closure) | 13.5 (1.15) | 7.2 (1.24) | not measured | not measured |

The "inside a function" column includes the cost of the delegate call to `W` itself. Every row whose cost is the same as the plain static field pays only for that call.

**Recommendation: a plain C# static field** in `Bolt.Blitz` (for example an internal `static BlitzRuntime Running`), set when a program starts and cleared when it ends, read with `Expression.Field(null, field)` and passed as the command's first argument. It is as fast as threading a parameter through every function, without adding a parameter to every lambda, Gosub and callback. It also does not depend on how the program type is emitted. Costs: one running program per process at a time (the design already says so). Tests that run Blitz programs must not run them in parallel on different threads (one xUnit collection, or parallelisation off for those tests). If parallel tests turn out to matter more than about 0.2 ns per command call inside functions, `[ThreadStatic]` is the fallback: free in loops, +4.4 ms per 20M calls inside functions. `BlitzRuntime.Current` stays useful for C# code outside compiled programs, but compiled code must not read it per call.

## Question 2: does approach 2 work on .NET 10?

Yes. All 18 checks in `Checks.Run()` pass on every run:

- A collectible dynamic assembly's types are usable from `Compile()` delegates (DynamicMethods): static `int`, `float`, `string`, `int[]` and object fields are read and written from compiled lambdas.
- `Expression.New` of emitted classes works. So do instance field reads and writes, a field typed as its own class, and mutually referencing classes (`Thing.partner : Other`, `Other.back : Thing`).
- The emitted classes derive from the C# `BlitzObject`; `New` links them into the type list; string fields start as `""`. A debugger can read real fields by reflection. A read after `Delete` reports "Object does not exist" through the `Deleted` check.
- A delegate-typed static field invoked with `Expression.Invoke` works, both `Func<int,int>` and `Func<Thing,int>`, a delegate type over an emitted class, whose lambda takes the emitted class as a parameter.
- **Two programs coexist.** Both have assemblies with types of identical names (`Blitz.Program`, `Blitz.T_Thing`), and each keeps its own state. Their `Thing` types are distinct CLR types: a tree that assigns one program's object to the other's global is rejected when the tree is built (`ArgumentException`), not at run time. Nothing else prevents coexistence; each program needs its own `AssemblyBuilder` (the spike numbers them `BlitzProgram1`, `BlitzProgram2`, ...).
- **Unloading works.** With every reference to a program dropped (its delegates included), its collectible assembly is collected after `GC.Collect()`; a `WeakReference` to its program type dies.

One thing did not work the first time: reading `FieldInfo.FieldType` of a created class whose field refers to a class not created yet throws `TypeLoadException`. The emitter must call `CreateType()` on every Blitz type before it inspects any of their fields.

## Findings

1. **Collectible static fields cost a helper call per method that touches them (JIT).** For a static field of a type in a collectible assembly, the JIT emits `call CORINFO_HELP_GETDYNAMIC_NONGCSTATIC_BASE_NOCTOR` (statics of collectible types do not live at a fixed address). The call is made once per compiled method and its result is reused (CSE'd and hoisted out of loops). So loops that use globals are unaffected (cases 1, 2, 3a, 3b, 4, all at 1.00x or better), but every *call* of a small function that touches a global pays it: case 3c, `Bump()`, is 1.25x approach 1 and 2.0x the non-collectible emitted type. The same happens for the runtime slot (Question 1, 2.3-4.1x inside functions). A non-collectible emitted type (`Run`) gets plain absolute addresses, as C# statics do, and is the fastest in every case (3c 0.63x), but its program types can never be unloaded.
   **Recommended variant:** make the emitted program class an ordinary class with *instance* fields (globals, `Dim` arrays, function delegates, type lists). Create one object of it per program, and have the runtime point a plain C# static slot (typed `object`) at it while the program runs. Trees read `((Program)Slot).global` with a normal cast: two loads plus a method-table compare, no helper. Measured: 3c 0.87x, the four cases 0.84-1.02x, 3a 0.93x (the cast is paid per call). It stays collectible, a debugger still reads named fields of one object, and two loaded programs are each one object. Reading the slot through `Unsafe.As` instead of a cast was not faster (3c 1.02x, 3a 0.80x) and turns a wrong slot into memory corruption, so use the cast.
2. **Shared tables: the JIT does well with constant slots.** A1 loads `Tables.Ints` once per method and does one bounds check for the highest constant index used (`cmp edx, 8`), so global access costs almost nothing extra. A1 loses where it needs two indirections per field (2b, 43.3 vs 23.3 ms without the `Deleted` check) and where a call goes through `Delegate[]` plus a cast (3a 1.32x C#).
3. **The `Deleted` check costs real time where objects change (2b).** With real fields, every field access in a `For Each` loop tests `Deleted` (the loop variable changes every iteration, so the test cannot be hoisted): 23.3 → 36.4 ms. A1 avoids the test because `Delete` nulls the field arrays, and pays more for its double indirection (43.3 ms). In 2a the check was free: the object never changes, and the loop is bound by the float chain anyway. A cheaper scheme (one check per statement per object, or checking only after a statement that can delete) is left to code generation; per-access checking is already faster than A1.
4. **Case 1b, dense integer globals: A1 is faster, and the reason is CPU-specific (not explained).** With five integer globals updated every iteration, A1 ran 14.6-20 ms and approach 2 26.5-30 ms. But approach 2 runs exactly as fast as plain C# static fields (26.7 ms) and as C# indexing a static `int[]` with constant slots (28 ms, `dense` mode). Its machine code is tighter than A1's: it keeps the running value in a register and uses read-modify-write stores. A1's tree code reloads each value through a different address register than it stores through, and on this CPU that ran faster. That suggests a store-to-load forwarding or memory-renaming effect of this core rather than a storage cost, but I did not prove it. A1 was not consistently fast either: in one earlier full run it measured 26.5 ms (1.0x). Case 1, the brief's version of this case, with a float chain, measured 1.00x throughout. I do not think 1b should overturn the decision. It is reported because it is the one row where A2 is measurably slower and I cannot fully explain it.
5. **Tiering distorts C# baselines.** Without `[AggressiveOptimization]`, short C# baselines ran at tier 0 for most of their runs (the background tier-up does not finish within a 25 ms benchmark), and the trees looked 2x faster than C#. Compiled lambdas are always fully optimised. All C# rows above use the attribute, and the TC=0 run agrees with them.
6. **`[ThreadStatic]` inside DynamicMethods** is inlined (no helper call) but takes about five dependent loads from the thread's TLS block, costing about 0.2 ns per function call.
7. **Constants embedded in the tree are still slow** (closure load), as the earlier spike found: the runtime as a tree constant costs 1.13-1.37x. Nothing on a hot path should be a tree constant, under either approach.
8. **Delegate calls from trees beat C# delegate fields.** Calling through a typed static delegate field from a tree (11.7 ms per 20M) matched a direct C# `NoInlining` call. A C# method calling the same kind of static delegate field took 19.5 ms. I did not investigate; it does not affect the decision.

## What this means for the next tasks

- "The chosen storage" is **approach 2**: per program, one collectible dynamic assembly holding a program class and one class per Blitz `Type` deriving from `BlitzObject`, with code in expression trees reading those fields.
- Recommended, pending the owner's word on Finding 1: globals, `Dim` arrays, function delegates and type lists are instance fields of one program object, which a plain C# static slot points at, read with a cast. The alternative, static fields as the design describes, also passes the rule but costs 1.25x on small functions that touch globals.
- Every field access of a Blitz object checks `Deleted`.
- The runtime reaches commands through a plain C# static field. `BlitzRuntime.Current` (`AsyncLocal`) is not read from compiled code.
- The emitter creates all object classes before inspecting their fields, and gives every program its own `AssemblyBuilder`.
