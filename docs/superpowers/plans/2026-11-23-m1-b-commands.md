# Milestone 1, Track B: Non-graphics Commands Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The Blitz3D maths, string, system, time, input, file, stream and bank commands exist as C# methods that behave as the Blitz3D runtime does.

**Architecture:** Each Blitz3D runtime module becomes one static class marked `[BlitzCommands]` under `src/Bolt.Blitz/Runtime/Commands/`, with one `[BlitzCommand]` method per command. Methods that need per-run state take a `BlitzRuntime` first and keep their state in a class obtained from `runtime.State<T>()`. Nothing here needs the compiler: commands are tested by calling the methods.

**Tech Stack:** .NET 10, C#, xUnit. No new packages.

**Spec:** `docs/superpowers/specs/2026-11-23-m1-running-programs-design.md`.

**Starts after:** Task A0 of `2026-11-23-m1-a-compiler.md` (the contract: `BlitzCommandAttribute`, `BlitzCommandsAttribute`, `BlitzRuntime`, `IBlitzHost`, `TestHost`, `BlitzRuntimeException`, `CommandRegistry`, `CommandTable.Blitz3D`). Read that task's Interfaces block first.

## Global Constraints

- The Blitz3D source at commit `6beb288cb5962393684a59a4a44ac11524894939`, cached at `%LOCALAPPDATA%/Bolt/corpus/<commit>/bbruntime`, is the authority: `bbmath.cpp`, `bbstring.cpp`, `bbsystem.cpp`, `bbinput.cpp`, `bbfilesystem.cpp`, `bbstream.cpp`, `bbbank.cpp`, and `stdutil/` for helpers. Each command's edge-case behaviour (out-of-range arguments, empty strings, invalid handles) is taken from its C++ body, and tests of an edge case cite the function.
- Every command's name, return type, parameter count, parameter types and defaults match its `rtSym` entry in `CommandTable.Blitz3D`. Task B1 adds the test that enforces this for all built-in classes; it must stay green.
- Angles are degrees. Strings hold characters 0-255 and are never null. Files are read and written as bytes, one byte per character (Latin-1). Ints in files and banks are little-endian.
- Errors a Blitz program can cause are `BlitzRuntimeException` with the Blitz3D debug-mode message where the source has one. Handles are ints from a per-run table, starting at 1 and never reused within a run; 0 is "none".
- Only files under `src/Bolt.Blitz/Runtime/Commands/` and `tests/Bolt.Blitz.Tests/Commands/` are created or changed, plus `HandleTable.cs` in `src/Bolt.Blitz/Runtime/`. Nothing in `Parsing/`, `CodeGen/` or `Runtime/Language/` (Track A owns those). `ConsoleCommands.cs` exists already; add to it only where a task says so.
- Build with 0 warnings. Commit after each task with the attribution line your session specifies.
- Each task: write the tests, see them fail, implement, run `dotnet test tests/Bolt.Blitz.Tests`, commit.

## Review Focus

1. Out-of-range string arguments: `Mid("abc", 0)`, `Mid("abc", 5)`, `Left("abc", -1)`, `Right("abc", 10)`, `Instr("abc", "", 1)`, `String("ab", -1)`. Each returns what the C++ gives and none throws a CLR exception. Tests in Task B2.
2. A command given a handle that was never issued, was freed, or belongs to another kind of object (a bank handle passed to `CloseFile`). A Blitz error, never an `InvalidCastException`. Tests in Tasks B3, B5, B6.
3. File paths as old programs write them: backslashes, mixed case, relative to the program's directory, a trailing slash on a directory. Tests in Task B5.
4. Reading past the end of a file or bank: `Eof` turns true, reads return 0 or `""`, peeks outside a bank are an error. Tests in Tasks B5 and B6.
5. `Rnd` and `Rand` with reversed or equal bounds, and the same seed giving the same sequence as Blitz3D. Tests in Task B1.

---

### Task B1: Maths, random numbers, and the signature check

**Files:** `Runtime/Commands/MathCommands.cs`; tests `Commands/MathCommandsTests.cs`, `Commands/BuiltInSignatureTests.cs`, `Commands/CommandCoverageReport.cs`.

Commands (`bbmath.cpp`): `Sin Cos Tan ASin ACos ATan ATan2 Sqr Floor Ceil Exp Log Log10 Rnd Rand SeedRnd RndSeed`. The generator is Blitz3D's own (constants and arithmetic copied from `bbmath.cpp`), state in `runtime.State<RandomState>()`, initial seed as the source sets it.

Tests: `Sin(90)` = 1, `Cos(180)` = -1, `ATan2(1, 1)` = 45 (tolerance 1e-5); `Sqr(-1)` is NaN; `Floor(-1.5)` = -2, `Ceil(-1.5)` = -1 (floats); after `SeedRnd(1234)` the first three `Rnd(0, 1)` and the first three `Rand(1, 6)` values equal those computed by hand from the C++ (worked in a comment); `RndSeed` returns the current seed; **Review Focus 5**: `Rand(6, 1)` and `Rnd(5, 5)` behave as the C++ does.

`BuiltInSignatureTests`: for every `BoundCommand` in `new CommandRegistry(CommandRegistry.BuiltInClasses).All`, `CommandTable.Blitz3D.TryGet(name)` succeeds and return tag, parameter count, each parameter's tag and each default (compared as values: `0` equals `0`, `""` equals `""`, `-1` equals `-1`) are equal; the failure message names the command and both signatures.

`CommandCoverageReport`: when `BOLT_WRITE_CORPUS_REPORT=1`, writes `docs/reports/command-coverage.md`: a table of every command in `CommandTable.Blitz3D` with its module file, implemented yes/no, and the number of bundled programs using it (from `docs/reports/command-inventory.json`), sorted by use count; totals first.

- [ ] Tests, implement, commit `feat: Blitz maths commands and the built-in signature check`.

### Task B2: Strings

**Files:** `Runtime/Commands/StringCommands.cs`; tests `Commands/StringCommandsTests.cs`.

Commands (`bbstring.cpp`): `String Left Right Replace Instr Mid Upper Lower Trim LSet RSet Chr Asc Len Hex Bin CurrentDate CurrentTime`. Date and time read the clock through a `Func<DateTime>` in `runtime.State<ClockState>()` so tests can fix it; formats from the C++.

Tests: `Left("hello", 2)` = `he`; `Right("hello", 3)` = `llo`; `Mid("hello", 2, 3)` = `ell`; `Mid("hello", 2)` = `ello`; `Instr("hello", "l")` = 3; `Instr("hello", "l", 4)` = 4; `Instr("hello", "z")` = 0; `Replace("aXbXc", "X", "--")` = `a--b--c`; `Upper`/`Lower`; `Trim("  a b  ")` = `a b`; `LSet("ab", 4)` = `ab  `; `RSet("ab", 4)` = `  ab`; `LSet("abcdef", 3)` and `RSet("abcdef", 3)` per the C++; `Chr(65)` = `A`; `Chr(200)` has char code 200; `Asc("A")` = 65; `Asc("")` per the C++; `Len("")` = 0; `Hex(255)` = `000000FF`; `Bin(5)` is 32 characters ending `101`; `String("ab", 3)` = `ababab`; `CurrentDate`/`CurrentTime` for a fixed clock; **Review Focus 1**: the six cases listed there, expected values from the C++.

- [ ] Tests, implement, commit `feat: Blitz string commands`.

### Task B3: System, time and timers

**Files:** `Runtime/HandleTable.cs`, `Runtime/Commands/SystemCommands.cs`; tests `Commands/HandleTableTests.cs`, `Commands/SystemCommandsTests.cs`.

**Interfaces (Produces):**

```csharp
public sealed class HandleTable        // one per run: runtime.State<HandleTable>()
{
    public int Add(object item);                                  // 1, 2, 3 ...; never reused
    public T Get<T>(int handle, string missingMessage) where T : class;   // BlitzRuntimeException(missingMessage) when absent or not a T
    public bool TryGet<T>(int handle, out T item) where T : class;
    public bool Remove(int handle);
    public IEnumerable<T> All<T>() where T : class;
}
```

Commands (`bbsystem.cpp` and the time parts of `bbruntime`): `MilliSecs` and `Delay` (through the host), `CreateTimer WaitTimer FreeTimer` (a timer of `hertz` ticks; `WaitTimer` delays through the host until the next tick and returns the ticks elapsed since the last wait, as the C++ does), `CommandLine` (`Options.CommandLine`), `AppTitle` (stored in `State<AppState>`; Track D shows it), `RuntimeError` (throws `BlitzRuntimeException(message)`), `SystemProperty`, `GetEnv`, `SetEnv`, `ExecFile` (throws `BlitzRuntimeException("ExecFile is not supported")`), `DebugLog` if Track A has not added it (check `ConsoleCommands.cs`; do not duplicate).

`End` and `Stop` are language statements and belong to Track A.

Tests: handle table rules (numbering, wrong type gives the message, removed handle gives the message); `MilliSecs` follows `TestHost.Clock`; `Delay(50)` advances it by 50; a 10 Hz timer on the test clock: first `WaitTimer` returns 1 and leaves the clock at 100, after `Delay(350)` the next returns the tick count the C++ gives; `WaitTimer` on a freed timer fails with the source's message (**Review Focus 2**); `RuntimeError "boom"` throws with `BlitzMessage == "boom"`; `CommandLine`.

- [ ] Tests, implement, commit `feat: Blitz system and timer commands`.

### Task B4: Keyboard, mouse and joystick

**Files:** `Runtime/Commands/InputCommands.cs`; tests `Commands/InputCommandsTests.cs`.

Commands (`bbinput.cpp`): `KeyDown KeyHit GetKey WaitKey FlushKeys MouseDown MouseHit GetMouse WaitMouse MouseWait MouseX MouseY MouseZ MouseXSpeed MouseYSpeed MouseZSpeed FlushMouse MoveMouse` delegate to `runtime.Host`. Joystick commands (`JoyType JoyDown JoyHit GetJoy WaitJoy FlushJoy JoyX JoyY JoyZ JoyU JoyV JoyPitch JoyYaw JoyRoll JoyHat JoyXDir JoyYDir JoyZDir JoyUDir JoyVDir`) answer "no joystick": 0 or `0.0`; `WaitJoy` throws `BlitzRuntimeException("No joystick")`. `ShowPointer`/`HidePointer` set a flag in `State<AppState>` for Track D. Skip the `Enable/DirectInput` and force-feedback entries.

Tests on a `TestHost`: `Press(1)` then `KeyHit(1)` is 1 and then 0; `KeyDown(57)` true while queued; `WaitKey` returns the queued ASCII; `GetKey` 0 when empty; `Click(1)` then `MouseHit(1)`; `WaitMouse`/`MouseWait` return the button; `JoyType()` = 0; all joystick readers return zero.

- [ ] Tests, implement, commit `feat: Blitz input commands`.

### Task B5: Files, directories and streams

**Files:** `Runtime/Commands/FileCommands.cs`, `Runtime/Commands/StreamCommands.cs`, `Runtime/Commands/BlitzPath.cs`; tests `Commands/FileCommandsTests.cs`.

**Interfaces (Produces):** `static string BlitzPath.Resolve(BlitzRuntime runtime, string path)`: backslashes accepted, relative paths resolved against the run's current directory (`State<FileState>.CurrentDirectory`, initially `Options.WorkingDirectory` or the process directory), and on a case-sensitive file system a case-insensitive match is used when the exact one does not exist. Track D uses it for images and fonts.

Commands (`bbfilesystem.cpp`, `bbstream.cpp`): `OpenFile ReadFile WriteFile CloseFile FilePos SeekFile ReadDir CloseDir NextFile CurrentDir ChangeDir CreateDir DeleteDir FileType FileSize CopyFile DeleteFile`; `Eof ReadAvail ReadByte ReadShort ReadInt ReadFloat ReadString ReadLine WriteByte WriteShort WriteInt WriteFloat WriteString WriteLine CopyStream`. `ReadBytes`/`WriteBytes` come with banks in Task B6. Opening a file that does not exist returns 0; `ReadString` is a 4-byte length then the bytes; `ReadLine` ends at LF and drops CR, as the C++ does; `FileType` is 0 none, 1 file, 2 directory; `CurrentDir` ends with a separator as the C++ does; `NextFile` returns `""` at the end.

Tests in a temporary directory: write then read back each of byte, short, int, float, string, line, with the exact bytes on disk asserted for int (little-endian) and string; `Eof` false then 1 at the end (**Review Focus 4**: reading past the end returns 0 or `""`); `SeekFile`/`FilePos`; `OpenFile` updates in place; `ReadFile("missing")` = 0; `FileType` three ways; `FileSize`; `CopyFile`, `DeleteFile`; `CreateDir`, `ChangeDir` then a relative open, `ReadDir`/`NextFile` listing three entries then `""`, `DeleteDir`; **Review Focus 3**: `ReadFile("sub\\File.TXT")`, a trailing slash on `FileType("sub\\")`; **Review Focus 2**: `CloseFile(999)` and `ReadInt` on a closed handle fail with the source's message; a character 200 written with `WriteLine` is the single byte 200.

- [ ] Tests, implement, commit `feat: Blitz file and stream commands`.

### Task B6: Banks

**Files:** `Runtime/Commands/BankCommands.cs`; tests `Commands/BankCommandsTests.cs`.

Commands (`bbbank.cpp`): `CreateBank FreeBank BankSize ResizeBank CopyBank PeekByte PeekShort PeekInt PeekFloat PokeByte PokeShort PokeInt PokeFloat`, and `ReadBytes`/`WriteBytes` (bank, stream, offset, count; they return the count transferred).

Tests: poke and peek each width, little-endian byte layout asserted with `PeekByte`; `PeekByte` is 0-255, `PeekShort` 0-65535 as the C++ returns them; `ResizeBank` keeps contents and zero-fills growth; `CopyBank` between two banks and overlapping within one; **Review Focus 4**: peek or poke at a negative offset or past the end fails with the source's debug message; **Review Focus 2**: a file handle passed to `BankSize` fails with the bank message; `WriteBytes` then `ReadBytes` round trip through a temporary file, and `ReadBytes` at end of file returns the short count.

- [ ] Tests, implement, regenerate `docs/reports/command-coverage.md` with `BOLT_WRITE_CORPUS_REPORT=1`, commit `feat: Blitz bank commands; command coverage report`.
