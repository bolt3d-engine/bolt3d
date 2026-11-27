# A missing array bounds check in .NET 10 optimised code (follow-up to Milestone 3)

Status: **reproduced and confirmed as a runtime defect; cause not pinned down** (the investigation was time-boxed by the
owner). The exposure survey of Bolt's code and the benchmark of a project setting were **not done**. No project file or
runtime setting of the repository was changed. Nothing was posted or searched for on the web.

## What was seen

A safe, single-threaded C# method copied from NVorbis 0.10.5 (`Codebook.ComputeCodewords`) indexes a `uint[32]` with 32.
Called cold it throws `IndexOutOfRangeException`, as the language requires. After 100,000 calls with valid data, the same
call with the bad data **returns `True`**: the loop ran through `array[32]` (a read, then stores of 0 and of new values)
with no exception. In NVorbis itself the process later dies with `AccessViolationException`
(`fix-mesh-audio-report.md`, case d).

Machine: Windows 11 Pro 10.0.26300, x64, Intel Core Ultra 9 275HX. SDK 10.0.202. Release build, `net10.0`.
`RuntimeInformation.FrameworkDescription` printed by the program: **.NET 10.0.6** (`win-x64`); also reproduced on
**10.0.0** and **10.0.1** (`dotnet --fx-version`). Installed Microsoft.NETCore.App runtimes: 5.0.17, 8.0.22, 9.0.11,
10.0.0, 10.0.1, 10.0.6. .NET 8 and 9 were not tried.

Why it is a runtime defect and not something ordinary: no `unsafe`, no threads, no undefined operation
(`1 << 32 - j` is a masked shift). With the bad lengths, at `j = 27` the first thing evaluated is `array[32]` on a
`uint[32]`, and no path to `return true` avoids it. A variant that records the largest index about to be used in a static
field printed `max index used on uint[32]: 32` together with `returned True`. What was **not** shown directly: changed
contents of a neighbouring object or stack slot (no time). The evidence for the write is that the method completed its
loop, which stores to `array[num2]` right after the read.

Reliability: 5 of 5 default runs on 10.0.6 returned True on the first and the 50th bad call. With 10 warm-up calls
instead of 100,000: threw, both.

## Switch table

`dotnet bin/Release/net10.0/jit.dll 100000 800`, runtime 10.0.6, one setting at a time as environment variables.
"T" = returned True (defect), "X" = threw `IndexOutOfRangeException` (correct). First / 50th bad call.

| Setting | Result | Runs |
|---|---|---|
| none | T / T | 5 |
| `DOTNET_TieredPGO=0` | X / X | 5 |
| `DOTNET_TieredCompilation=0` | X / X | 1 |
| `DOTNET_TC_OnStackReplacement=0` | X / X | 4 |
| `DOTNET_TC_QuickJitForLoops=0` | **T / X** | 4 |
| `DOTNET_TC_QuickJitForLoops=0` and `DOTNET_TC_OnStackReplacement=0` | **T / X** | 1 |
| `DOTNET_ReadyToRun=0` | T / T | 1 |
| `DOTNET_JitObjectStackAllocation=0` | T / T | 2 |
| `DOTNET_JitObjectStackAllocationArray=0` | T / T | 1 |
| `DOTNET_JitObjectStackAllocationConditionalEscape=0` | T / T | 1 |
| `DOTNET_JitCloneLoops=0` | T / T | 1 |
| `DOTNET_JitDoRangeAnalysis=0` | T / T | 1 |
| `DOTNET_JitEnableGuardedDevirtualization=0` | T / T | 1 |
| `DOTNET_JitOptRepeat=0` | T / T | 1 |

Caution on the `Jit...` rows: I did not verify that a release runtime reads each of these names (some JIT switches exist
only in checked builds, and the names were written from memory). "T / T" there means "no effect seen", not "that
optimisation is cleared". In particular the reviewer's hypothesis (stack allocation of the non-escaping array) is
**neither confirmed nor ruled out**.

Source variants (10.0.6, one run each):

| Variant | default | `DOTNET_TC_OnStackReplacement=0` |
|---|---|---|
| `[MethodImpl(MethodImplOptions.NoInlining)]` on `ComputeCodewords` | X / X | X / X |
| `[MethodImpl(MethodImplOptions.AggressiveOptimization)]` on `ComputeCodewords` | T / T | T / X |

What this says, and what stays unknown:
- With `NoInlining` on the method the defect is gone. So the wrong code is most likely not the method's own compiled
  body but the copy **inlined into its caller** (here the top-level program, whose long-running loops are compiled by
  on-stack replacement or straight to optimised code). That would also account for the row the reviewer found odd:
  which version of the *caller* is running can change during the 50 bad calls ("T / X"), and the switches that change
  how the caller is compiled (OSR, QuickJitForLoops) change the result. This is an inference from two runs, not a
  finding from the generated code.
- Dynamic PGO off gave the correct result in every run of the unmodified program. But the "T / X" rows and the
  `AggressiveOptimization` variant with OSR off show wrong code in configurations where I would not expect a profile of
  the method to be in play, and I did not run the variants with `TieredPGO=0`. So **"PGO off is a sufficient guard" is
  not established**.
- Not done: reduction to a smaller program (the earlier fixer's two shortened forms did not reproduce); a look at the
  generated code of the caller (`DOTNET_JitDisasm`) to see the missing check; .NET 8/9; another machine or CPU.

## Minimal repro so far (full source)

`jit.csproj`: `Microsoft.NET.Sdk`, `OutputType` Exe, `TargetFramework` net10.0, `Nullable` disable, `ImplicitUsings`
enable, `RollForward` LatestPatch. Build with `dotnet build -c Release`, run
`dotnet bin/Release/net10.0/jit.dll 100000 800`.
Expected: `0 threw IndexOutOfRangeException`, `49 threw IndexOutOfRangeException`. Actual: `0 returned True`,
`49 returned True`.

```csharp
var good = new[] { 2, 4, 5, 4, 5, 4, 5, 4, 5, 5, 5, 5, 5, 5, 6, 5, 6, 5, 6, 6, 7, 6, 7, 6, 8, 7, 8, 8, 8, 7, 8, 7 };
var bad = new[] { 2, 4, 5, 4, 5, 4, 5, 4, 5, 5, 5, 5, 5, 5, 6, 5, 6, 5, 6, 6, 7, 6, 7, 6, 8, 7, 24, 32, 8, 7, 8, 7 };
Console.WriteLine(System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription + " " + System.Runtime.InteropServices.RuntimeInformation.RuntimeIdentifier);
var loops = int.Parse(args[0]);
long sum = 0;
for (var k = 0; k < loops; k++) { var cw = new int[good.Length]; C.ComputeCodewords(false, cw, null, good, good.Length, null); sum += cw[3]; }
Thread.Sleep(int.Parse(args[1]));
for (var k = 0; k < 50; k++)
{
    try { var cw = new int[bad.Length]; var r = C.ComputeCodewords(false, cw, null, bad, bad.Length, null); if (k == 0 || k == 49) Console.WriteLine(k + " returned " + r); }
    catch (Exception e) { if (k == 0 || k == 49) Console.WriteLine(k + " threw " + e.GetType().Name); }
}
Console.WriteLine("end " + sum);

static class C
{
    public static bool ComputeCodewords(bool sparse, int[] codewords, int[] codewordLengths, int[] len, int n, int[] values)
    {
        int num = 0;
        uint[] array = new uint[32];
        int i;
        for (i = 0; i < n && len[i] <= 0; i++)
        {
        }
        if (i == n)
        {
            return true;
        }
        AddEntry(sparse, codewords, codewordLengths, 0u, i, num++, len[i], values);
        for (int j = 1; j <= len[i]; j++)
        {
            array[j] = (uint)(1 << 32 - j);
        }
        for (int j = i + 1; j < n; j++)
        {
            int num2 = len[j];
            if (num2 <= 0)
            {
                continue;
            }
            while (num2 > 0 && array[num2] == 0)
            {
                num2--;
            }
            if (num2 == 0)
            {
                return false;
            }
            uint num3 = array[num2];
            array[num2] = 0u;
            AddEntry(sparse, codewords, codewordLengths, BitReverse(num3), j, num++, len[j], values);
            if (num2 != len[j])
            {
                for (int num4 = len[j]; num4 > num2; num4--)
                {
                    array[num4] = num3 + (uint)(1 << 32 - num4);
                }
            }
        }
        return true;
    }
    static uint BitReverse(uint n) { n = ((n & 0xAAAAAAAAu) >> 1) | ((n & 0x55555555) << 1); n = ((n & 0xCCCCCCCCu) >> 2) | ((n & 0x33333333) << 2); n = ((n & 0xF0F0F0F0u) >> 4) | ((n & 0xF0F0F0F) << 4); n = ((n & 0xFF00FF00u) >> 8) | ((n & 0xFF00FF) << 8); return (n >> 16) | (n << 16); }
    static void AddEntry(bool sparse, int[] codewords, int[] codewordLengths, uint huffCode, int symbol, int count, int len, int[] values)
    {
        if (sparse) { codewords[count] = (int)huffCode; codewordLengths[count] = len; values[count] = symbol; }
        else { codewords[symbol] = (int)huffCode; }
    }
}
```

The index-recording variant differs in three places: a field `public static int MaxIndex;`, the statement
`if (num2 > C.MaxIndex) C.MaxIndex = num2;` before the `while`, and the field printed on the last line.

## Exposure in Bolt

**Not surveyed** (time box). What is known: the one place found by fuzzing, NVorbis's `ComputeCodewords`, is refused
before NVorbis sees it (`src/Bolt.Audio/VorbisGuard.cs`, codeword length limit 31). Open: any code in NVorbis, NLayer or
Bolt's loaders that relies on a bounds check to reject bad data. The `NoInlining` result suggests the risk sits with
methods that get inlined into a hot caller, which may narrow a later search, but it is one observation, not a rule.

## Options for the owner

1. **File the issue, keep the explicit guards, change no setting.** The known case is guarded by a length check of our
   own, and 20,000 fuzz inputs a file on hot code found no other. Cost: none. Risk: an unknown second place.
2. **Turn dynamic PGO off for Bolt programs** (`<TieredPGO>false</TieredPGO>`). It restored the exception in every run
   of this program, but it is not shown to be sufficient in general (see above), and its cost on Bolt's benchmarks was
   **not measured**.
3. **Do the survey** (loops that index with values from a file and rely on the bounds check: NVorbis, NLayer, our
   loaders) and add range checks of our own where found, as was done for case d.

Recommendation: 1 now and 3 as a small task of its own. Decide on 2 only after its cost is measured and the variants are
re-run with PGO off: a setting not known to cover the defect should not be paid for in speed.

## Issue text for dotnet/runtime (ready to file; not filed)

**Title:** JIT: array bounds check missing in optimised code on .NET 10 (safe code reads and writes `uint[32]` at index 32)

**Description**

The program below is safe C# (no `unsafe`, single thread). `ComputeCodewords` (taken from NVorbis 0.10.5) is called
100,000 times with valid data, then 50 times with data that makes it evaluate `array[32]` on a `uint[32]`. The expected
`IndexOutOfRangeException` is thrown when the code is cold (10 warm-up calls), but after 100,000 warm-up calls the call
returns `True`: the out-of-range element is read and written. In the original library this ends in an
`AccessViolationException` later.

**Reproduction**

Console project, `net10.0`, Release; `dotnet bin/Release/net10.0/jit.dll 100000 800`. Source: the program in the section
"Minimal repro so far" above, pasted in full.

**Expected:** `0 threw IndexOutOfRangeException` / `49 threw IndexOutOfRangeException`.
**Actual:** `0 returned True` / `49 returned True`.

**Configuration**

- .NET 10.0.6 (also 10.0.0 and 10.0.1), SDK 10.0.202, win-x64
- Windows 11 Pro 10.0.26300, Intel Core Ultra 9 275HX
- Not tried: .NET 8/9, other operating systems or architectures

**Other information**

- `DOTNET_TieredPGO=0`, `DOTNET_TieredCompilation=0`, `DOTNET_TC_OnStackReplacement=0`: correct (throws).
- `DOTNET_TC_QuickJitForLoops=0`: the first bad call returns True, the 50th throws.
- `DOTNET_ReadyToRun=0`, `DOTNET_JitObjectStackAllocation=0`: no change (still returns True).
- `[MethodImpl(MethodImplOptions.NoInlining)]` on `ComputeCodewords`: correct. `AggressiveOptimization` on it: still
  wrong. So the faulty code appears to be the copy inlined into the caller (top-level statements).
- Not reduced further yet. Replacing the `AddEntry` / `BitReverse` calls by plain stores, or making the bad call once
  instead of in a loop of 50, made it disappear.
