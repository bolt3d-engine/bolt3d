# Expression tree spike (Task 11)

**Question:** can `System.Linq.Expressions` trees, compiled in process, carry Gosub/Return, Type objects with per-type lists, mutually recursive functions and Goto out of loops, with acceptable compile time and run time?

**Overall: YES.** All four criteria pass. Two of the brief's suggested shapes had to change (see Findings 1 and 2), and the JIT's size limit (Finding 3) constrains how big a single compiled method may get.

Spike code: `spikes/ExprTreeSpike/Program.cs` (throwaway, not in `Bolt.sln`). Reproduce with `dotnet run -c Release --project spikes/ExprTreeSpike -- --cpu 12`.

## Machine and method

- CPU: Intel Core Ultra 9 275HX (8 performance cores + 16 efficiency cores, 24 logical CPUs), 32 GB RAM, Windows 11 (10.0.26300).
- .NET 10.0.6 runtime, SDK 10.0.202, Release build, default tiered compilation, High process priority.
- This is a hybrid CPU: call-heavy code runs about 1.9x slower on an efficiency core than on a performance core. Unpinned runs gave bimodal results depending on where the thread landed, so **the numbers below come from runs pinned to logical CPU 12 (a performance core)**. Each benchmark is run once (that first call is reported separately), then once more as a warm-up, then timed 5 times; the median of those 5 is reported. I ran the whole program three times; the three medians agreed within about 1%, and the table shows a typical run. I also ran it once more with tiered compilation switched off (`DOTNET_TieredCompilation=0`) as a stricter C# baseline.

## The four criteria

| # | Criterion | Target | Measured | Result |
|---|-----------|--------|----------|--------|
| 1 | Brief's program prints the right answer | `18` | `18` in all 12 variants (6 error-location modes x 2 loop lowerings) | **PASS** |
| 2 | Runtime error reported as Blitz file and line | e.g. `spike.bb(15): Object does not exist` | `spike.bb(15)` for a Null read after the loop, `spike.bb(10)` for a read of a just-deleted object, `err.bb(2)` for an error inside a called function. Recommended mechanism: a per-statement store of a statement id into a static field. It costs 1.00x on benchmark (a). | **PASS** |
| 3 | `Compile()` of a 5,000-statement main program | under 2 s | 16-19 ms median, or 23-32 ms with error location on. The first compile in a fresh process takes 30-34 ms. | **PASS** (about 60x under target) |
| 4a | 100M int/float ops on locals vs C# | within 3x | 23.2 ms vs C# 23.2 ms = **1.00x**; with error location on also **1.00x** | **PASS** |
| 4b | 20M calls between two functions through a delegate table vs C# | within 3x | 12.7 ms vs C# 11.4 ms = **1.11x** with the table in a static field. The brief's shape (table as a tree constant) gave **4.6x** | **PASS** after the shape change; the original shape **FAILS** |

## Benchmark detail (pinned, median ms, ratio to C#)

**(a)** `For i = 1 To 20,000,000 : a = a + i : c = c + (a And 255) : f = f * 0.999 + 1.0 : Next` is 5 arithmetic ops per iteration, 100M in total.

| Variant | ms | vs C# |
|---|---|---|
| C# | 23.2 | 1.00 |
| Tree, no error location | 23.2 | 1.00 |
| + statement id stored in a static field (recommended) | 23.2 | 1.00 |
| + statement id in a local, one try/catch per function | 23.2 | 1.00 |
| + try/catch around every statement | 23.2 | 1.00 |
| + static store + debugger step check (volatile) | 23.2 | 1.00 |
| Same loop after 1,000 other statements in the same lambda | 23.2 | 1.00 |
| Same loop after 5,000 or 20,000 other statements in the same lambda | 50.2 | **2.17** (Finding 3) |

Benchmark (a) is bound by the latency of the float chain (`f` depends on itself every iteration), and that hides the per-statement overhead. I added a denser variant with five one-op integer statements per iteration (100M ops) to expose it: C# 7.5 ms; tree 7.4 ms (1.00x); static store **1.29x**; local store 1.00x; try/catch 1.00x; static store plus volatile step check **2.1x**.

**(b)** `Ping(n)` calls `Pong(n-1)` and back, to depth 20, 1M times (20M calls in total).

| Variant | ms | vs C# |
|---|---|---|
| C# static methods | 11.4 | 1.00 |
| C# static methods, `NoInlining` | 12.7 | 1.11 |
| C# through a `Func<int,int>[]` table | 22.3 | 1.97 |
| Tree, `Func[]` table as a tree constant (brief's shape) | 52.4 | **4.6** |
| Tree, sealed holder object as a tree constant | 60.7 | 5.3 |
| Tree, one `StrongBox` per function as a tree constant | 46.3 | 4.1 |
| Tree, holder object reached through a static field | 14.4 | 1.27 |
| **Tree, table in a static field** | **12.7** | **1.11** |
| + static store | 15.7 | 1.38 |
| + local store | 16.6 | 1.46 |
| + try/catch per statement | 16.6 | 1.46 |
| + static store + volatile step check | 20.5 | 1.80 |

With tiered compilation off, C# direct drops to 6.8 ms (the JIT then inlines the recursion more deeply). Against that stricter baseline, the static-field table is 2.0x, 2.4x with the static store, and 3.2x with the step check as well. Everything else in that run matched the default run.

## Findings

1. **Function table: keep it in a static field, not in the tree as a constant (shape changed).** Any value a tree reaches as a constant is loaded through the compiled delegate's hidden `Closure` argument. On a call-heavy path that cost 4-5x, whatever form the constant took (array, holder object, `StrongBox`). The same table reached through a static field costs 1.11x, roughly the same as a C# call that isn't inlined. The disassembly shows only a few extra loads plus a cast check that succeeds on its fast path. I could not explain the 4x from the code alone and did not dig further. One consequence: the runtime needs a static "current program" slot, so one Blitz program runs per process at a time. A holder object behind a static field (1.27x) allows swapping programs between runs.
2. **Declare every variable at lambda level, never in an inner block (shape changed).** When a block is exited, the expression compiler reuses that block's local slots for other temporaries. Jumping back into the block later (as Gosub/Return into a loop body, or Goto into a loop, do) reads clobbered values. Reproduced in isolation: the value stored before the jump reads back as 0 afterwards. A `For` loop whose hidden limit variable lived in a block printed `1` instead of `6` when a Gosub inside the loop returned. With the limit variable at lambda level it printed `6`. The rule for the real compiler: all Blitz locals and hidden temporaries are lambda-level variables.
3. **JIT size cliff: a main program larger than about 2,000 statements is compiled without optimisation.** The JIT's summary output reports such methods as `Tier-0 switched MinOpts`: at about 2,000 mixed statements the method crosses the JIT's limits (60 KB of IL, or its basic-block and instruction counts). Every loop in such a method then runs about 2.2x slower (still within 3x, but avoidable). These limits are fixed in a release runtime; the configuration settings for them had no effect. They belong to the JIT, so **emitting IL directly would hit exactly the same cliff**, and this is not an argument against expression trees. The fix is the same either way: split large programs so no single compiled method crosses the limit. Functions are separate lambdas already, so only the main program and very large functions need splitting, and Goto/Gosub crossing a split point would need care. That work is not done here.
4. **Compiled lambdas are fully optimised from the first call.** `Compile()` (`preferInterpretation: false`) produces a `DynamicMethod`, and the JIT summary marks every lambda `FullOpts`: no tier-0 code, no on-stack replacement, no profile-guided optimisation. JIT compilation happens inside `Compile()`: the first call of a 5,000-statement program takes 0.1 ms. The interpreter (`preferInterpretation: true`) is about 105x slower. Pinned to one core, first calls with default tiering are sometimes 10-20 ms slower than later ones, because the background tier-up of the C# code shares that core. With tiering off, first and later calls match.
5. **Compile time scales roughly linearly.** Median warm `Compile()` times: 6 ms for 1,000 statements, 16-19 ms for 5,000, 145-157 ms for 20,000 (23-32 ms and 164-191 ms with error location on). A single 100,000-statement lambda (3.2 MB of IL) compiled in 0.8-1.0 s and ran correctly. I hit no hard limit in the expression compiler, only the JIT cliff above.
6. **No debug info is available on .NET 10.** `CompileToMethod` does not exist. `DebugInfoGenerator.CreatePdbGenerator()` throws `PlatformNotSupportedException`, and the build marks it obsolete. `Compile(DebugInfoGenerator)` is accepted, but the expression compiler never called it (0 sequence points). `DebugInfo` nodes compile to nothing: the stack frame of a compiled lambda has no file, no line and no IL offset. Error location therefore has to be explicit.
7. **Error-location mechanisms compared:**
   - *Statement id stored in a static field* (recommended). It is simple, always gives the innermost statement (also inside called functions), places no limits on Goto, and the debugger can read the same field as its "current line". Cost: 1.00x on (a), 1.29x on the dense loop, 1.38x on calls.
   - *Statement id in a local plus one try/catch per function* costs 1.00x on both loops, but only because the JIT deleted the stores it could prove dead: no statement in those loops can throw. In real code full of field reads, array indexing and calls the stores stay. On calls it was 1.46x, no cheaper than the static store, and it needs an "already captured" flag so outer functions don't overwrite the location.
   - *try/catch around each statement* costs nothing in loops and 1.46x on calls. But Goto cannot enter a try block (`InvalidOperationException: Control cannot enter a try block`), so only leaf statements can be wrapped: a label inside a wrapped multi-line `If` becomes unreachable. Doing so also roughly doubles the IL.
   - *`DebugInfo` nodes / PDB* do not work (Finding 6).
8. **Debugger step hook (for `Stop`).** A per-statement check of a "step requested" flag costs 1.00x on (a), about 2.1x on the dense loop (1.6x on top of the static store) and 1.8x on calls. Read the flag with volatile semantics. A plain static-field read (all `Expression.Field` can emit; trees have no `volatile.` prefix) was hoisted out of the loop by the JIT once the inlined handler left no calls in it. A flag set from another thread (Ctrl+Break) would then never be seen. Reading the flag through a one-line C# helper over a `volatile` field fixes it, and the handler should be `NoInlining`. The cost is acceptable for a debug build. If it proves too high, checking only at loop back-edges and function entries would be cheaper (not measured).
9. **Shapes that worked as the brief described:**
   - *Type objects* as one generic class holding typed field arrays (`int[]`, `float[]`, `string[]`, to avoid boxing) plus `Prev`/`Next` links into a per-type list.
   - *`New`* appends to the end. *`Delete`* unlinks the object and nulls its field arrays, so a later field access throws and is reported as "Object does not exist". It keeps the object's `Next` link, and `For…Each` steps over deleted objects, so deleting the current object, or any other, inside the loop is safe.
   - *Gosub/Return* as an int return-address stack plus a `Switch` over return-site labels.
   - *Functions* as separately compiled lambdas called through a table (with the change in Finding 1).
   - *Goto* as `Expression.Goto`. It works out of nested loops, into a loop body from outside, and into a multi-line `If` body.
   - *Loop lowering:* `LoopExpression` and plain labels-plus-gotos produced the same speed.
10. **Expected output.** I derived `18` independently before coding: total 3, `scores(4)` = 8, `Depth(3)` = 7. I agree with the brief.

## What expression trees could not express (all have workarounds above)

- Debug info / sequence points (Finding 6).
- A volatile field read (Finding 8).
- A jump into a try block (Finding 7).
- Variables whose slots survive leaving and re-entering a block (Finding 2).
- Cheap access to constants embedded in the tree (Finding 1).
- Not tested, but worth knowing: compiled lambdas live only in memory. Expression trees cannot write a standalone assembly on .NET 10, so if shipping compiled games as files is ever a goal, that part would need IL emission (for example `PersistedAssemblyBuilder`).
