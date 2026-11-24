# Milestone 1, Track A: Code Generation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every Blitz3D language construct compiles to expression trees and runs with Blitz3D's exact semantics; `BlitzProgram.LoadFromText(...).Run()` works on a test host.

**Architecture:** The Milestone 0 builders (`Deferred`) are changed to return a typed result (expression plus Blitz type). A `ProgramCompiler` turns a bound program into one lambda per function and one for the main program; program state (globals, arrays, function delegates, type objects) is reached through an `IStorage` whose implementation is chosen by measurement in Task A1. A small language runtime (`Runtime/Language`) holds what trees call into: conversions, object lists, arrays, data, the Gosub stack, error positions.

**Tech Stack:** .NET 10, C#, `System.Linq.Expressions`, `System.Reflection.Emit` (if Task A1 keeps it), Sprache 2.3.1, xUnit.

**Spec:** `docs/superpowers/specs/2026-11-23-m1-running-programs-design.md` (parent: `2026-11-23-blitz-engine-design.md`). Findings that bind this plan: `docs/reports/expression-tree-spike.md`.

## Global Constraints

- The Blitz3D source at commit `6beb288cb5962393684a59a4a44ac11524894939` is the authority for behaviour. It is cached at `%LOCALAPPDATA%/Bolt/corpus/6beb288cb5962393684a59a4a44ac11524894939` (the compiler is under `blitz/`, the runtime under `bbruntime/`, helpers under `stdutil/`). Every expected value in a conformance test that is not listed in this plan must be derived from that source and the test must cite the file and function in a comment.
- Every Blitz variable and hidden temporary is a lambda-level variable of its function's lambda, never declared in an inner `Expression.Block`.
- Nothing on a hot path is reached as `Expression.Constant` of a reference type other than `string`. Program state goes through `IStorage`.
- Int is `int` (wrapping, unchecked). Float is `float`; arithmetic is done in `float`. Strings are never null; unset is `""`.
- Runtime errors are `BlitzRuntimeException` with message `file.bb(line): text`. Compile errors stay `BlitzCompileException` with `file(line,col): text`.
- The s-expression `Text` of every builder and all 400 existing tests in `tests/Bolt.Blitz.Tests` keep passing unchanged, except tests that assert on `VarSymbol.Expression` or on `Build` returning `Expression`, which are updated to the new shape.
- `Bolt.Blitz` gets no reference to `Bolt` in this track.
- **Real Blitz3D is the final judge.** A Blitz3D 1.98 installation is at `Original/Blitz3D` in the main checkout (git-ignored, never committed, never modified). Task A1b wraps its command-line compiler as an oracle. From Task A2 on, every expected value in a conformance test is confirmed with the oracle before it is written down; where the oracle and this plan disagree, the oracle wins and the report says so. Where the oracle and the open-source Blitz3D code disagree, the oracle wins and the test comment notes it.
- Build with 0 warnings. No new NuGet packages; a missing capability stops the task and is reported, not worked around.
- Commit after each task, message prefixed `feat:`, `test:`, `fix:` or `docs:`, ending with the attribution line your session specifies.
- Each task follows the same cycle: write the listed tests, run them and see them fail for the stated reason, implement, run them and the whole `tests/Bolt.Blitz.Tests` project, commit. The steps below name what is specific to the task.

Test command: `dotnet test tests/Bolt.Blitz.Tests` (filter with `--filter "FullyQualifiedName~Name"`).

## Review Focus

1. A `Goto` or `Gosub` that jumps into a loop or `If` body, then the loop continues: variables must keep their values (spike Finding 2). Test in Task A5.
2. Deleting the current object, the next object, or every object inside `For ... Each`: the loop must end cleanly. Test in Task A8.
3. Mixed-type expressions a tutorial writer types without thinking: `Print "Score: " + 10 / 4`, `a# = 7 / 2`, `x = "12abc"`, comparing an int with a string. Test in Task A3.
4. A runtime error inside a function called from a function: the reported line is the innermost statement, and the program stops instead of continuing. Test in Task A6.
5. Recursion deep enough to exhaust the stack (`Function F() : F() : End Function`): reported as a Blitz runtime error if the CLR allows it, and never a silent hang. Test in Task A6 (a depth guard with `RuntimeHelpers.EnsureSufficientExecutionStack` at function entry, reported as `Stack overflow`).

---

## File Structure

```
src/Bolt.Blitz/
  Runtime/                      shared contract (Task A0)
    BlitzCommandAttribute.cs    [BlitzCommand], [BlitzCommands]
    BlitzRuntime.cs             per-run state, static Current
    BlitzRunOptions.cs
    BlitzRuntimeException.cs
    IBlitzHost.cs
    IBlitzDebugger.cs           (Task A10)
    TestHost.cs
    ConsoleHost.cs
    CommandRegistry.cs
    Commands/ConsoleCommands.cs Print, Write, Input
  Commands/CommandTable.cs      + Blitz3D (embedded), Merge
  Commands/blitz3d-commands.txt embedded resource, one rtSym string per line
  Runtime/Language/             what compiled trees call
    BlitzConvert.cs             int/float/string conversions, float formatting
    BlitzObjects.cs             type objects and lists (shape per Task A1)
    BlitzArrays.cs              Dim arrays, bounds errors
    BlitzData.cs                Data table and read pointer
    ProgramState.cs             statement id slot, Gosub stack, id-to-position map
  CodeGen/
    BlitzType.cs, Typed.cs      typed result
    Conversions.cs              implicit conversions and operator rules as expressions
    IStorage.cs + the chosen implementation
    ProgramCompiler.cs          lambdas, labels, function table
  BlitzProgram.cs               public API
tests/Bolt.Blitz.Tests/
  Runtime/                      contract tests
  Conformance/                  one file per language area, plus BlitzRun.cs helper
spikes/StorageSpike/            Task A1, not in Bolt.sln
```

---

### Task A0: Shared contract (done before Tracks B and D start)

**Files:** create everything under `src/Bolt.Blitz/Runtime/` listed above except `IBlitzDebugger.cs`; modify `Commands/CommandTable.cs`; create `Commands/blitz3d-commands.txt`; tests in `tests/Bolt.Blitz.Tests/Runtime/`.

**Interfaces (Produces):**

```csharp
namespace Bolt.Blitz;

[AttributeUsage(AttributeTargets.Method)]
public sealed class BlitzCommandAttribute : Attribute
{ public BlitzCommandAttribute(); public BlitzCommandAttribute(string name); public string? Name { get; } }

/// Marks a static class whose [BlitzCommand] methods are built in (found by reflection over this assembly).
[AttributeUsage(AttributeTargets.Class)] public sealed class BlitzCommandsAttribute : Attribute;

public class BlitzRuntimeException : Exception
{
    public BlitzRuntimeException(string blitzMessage);          // e.g. "Array index out of bounds"
    public string BlitzMessage { get; }
    public SourcePosition? Position { get; internal set; }
    public override string Message { get; }                     // "file.bb(12): text", or text when Position is null
}

public interface IBlitzHost
{
    void Write(string text);                 // no line end
    void WriteLine(string text);
    string ReadLine(string prompt);          // Input
    void DebugLog(string text);
    int MilliSecs { get; }
    void Delay(int milliseconds);
    bool KeyDown(int scancode);  int KeyHit(int scancode);      // DirectInput scancodes; KeyHit = presses since last asked
    int GetKey();  int WaitKey();  void FlushKeys();            // ASCII codes; GetKey 0 when none
    bool MouseDown(int button);  int MouseHit(int button);      // Blitz buttons 1..3
    int GetMouse();  int WaitMouse();  void FlushMouse();
    int MouseX { get; }  int MouseY { get; }  int MouseZ { get; }
    int MouseXSpeed();  int MouseYSpeed();  int MouseZSpeed();  // movement since last asked
    void MoveMouse(int x, int y);
    void ProgramEnded(bool byEnd);           // called once by Run when the program finishes; byEnd = the End statement
}

public sealed class BlitzRunOptions
{
    public bool Debug { get; set; } = true;
    public string CommandLine { get; set; } = "";
    public IList<Type> Commands { get; } = new List<Type>();    // extra command classes
    public IBlitzHost? Host { get; set; }                       // null = ConsoleHost in this track
    public int RefreshRate { get; set; } = 60;
    public string? WorkingDirectory { get; set; }
}

public sealed class BlitzRuntime
{
    public BlitzRuntime(IBlitzHost host, BlitzRunOptions options);
    public IBlitzHost Host { get; }
    public BlitzRunOptions Options { get; }
    public T State<T>() where T : class, new();                 // one instance of T per run, created on first use
    public static BlitzRuntime Current { get; }                 // the running program's; InvalidOperationException when none
    internal static IDisposable Enter(BlitzRuntime runtime);    // sets Current; throws if one is already running
}

public sealed record BoundCommand(CommandSignature Signature, System.Reflection.MethodInfo Method, bool TakesRuntime);

public sealed class CommandRegistry
{
    public CommandRegistry(IEnumerable<Type> classes);          // ArgumentException naming the method on a bad signature or duplicate name
    public static IReadOnlyList<Type> BuiltInClasses { get; }   // every [BlitzCommands] class in this assembly
    public bool TryGet(string name, out BoundCommand command);  // case-insensitive
    public IEnumerable<BoundCommand> All { get; }
}

public sealed class TestHost : IBlitzHost
{
    public TestHost(string input = "");                         // lines answered to Input, in order
    public StringWriter Output { get; }                         // Write/WriteLine, "\n" line ends
    public List<string> DebugLines { get; }
    public int Clock { get; set; }                              // MilliSecs; Delay(n) adds n
    public void Press(int scancode, int ascii = 0);             // queues a key press
    public void Click(int button);                              // queues a mouse click
    public bool Ended { get; }  public bool EndedByEnd { get; }
}
// CommandTable gains:
public static CommandTable Blitz3D { get; }                     // from the embedded file
public CommandTable Merge(IEnumerable<CommandSignature> more);  // later entries replace earlier ones of the same name
```

Rules the tests pin:

- A command method is `public static`, returns `void`, `int`, `float` or `string`, and takes `int`, `float` or `string` parameters, optionally preceded by one `BlitzRuntime`. C# default values become `DefaultText` (`0`, `1.5`, `""`). `void` maps to return tag `Int` (as `RuntimeSymbolReader.Parse` does for a symbol with no tag). Name: attribute name, else method name.
- `TestHost` keys: `KeyDown(s)` is true while the head of the queue is `s`; `KeyHit(s)` returns 1 and removes the head when it is `s`, else 0; `GetKey` removes and returns the head's ASCII or 0; `WaitKey`/`WaitMouse` remove the head, or throw `BlitzRuntimeException("TestHost: nothing left in the script")` when empty. The mouse queue works the same. 100,000 polls in a row that find an empty queue throw the same exception, so a test never hangs. `ReadLine` writes the prompt and the answered line to `Output`, and throws that exception when no input is left.
- `ConsoleHost`: `Console.Out`/`Console.In`, `Stopwatch` clock, `Thread.Sleep`; key and mouse members throw `BlitzRuntimeException("This command needs a window")`.
- `ConsoleCommands` (`[BlitzCommands]`): `Print(BlitzRuntime, string text = "")` → `WriteLine`; `Write(BlitzRuntime, string text = "")`; `string Input(BlitzRuntime, string prompt = "")`.
- `blitz3d-commands.txt` is produced by a test that runs only when `BOLT_WRITE_COMMAND_TABLE=1`: it writes every `rtSym` string that `RuntimeSymbolReader` finds in the corpus, sorted, and a normal test asserts the embedded file equals what the corpus gives (skipped when the corpus is not cached). `CommandTable.Blitz3D.Count == 536`.

- [ ] Tests: `CommandRegistryTests` (signature mapping including defaults and `TakesRuntime`; rejects `double`, instance methods, duplicates; `BuiltInClasses` contains `ConsoleCommands`), `TestHostTests` (each rule above), `BlitzRuntimeTests` (`State<T>` returns the same instance; `Current` throws outside `Enter`; nested `Enter` throws), `BlitzRuntimeExceptionTests` (both message forms), `EmbeddedCommandTableTests`.
- [ ] Implement, run all tests, commit `feat: Blitz runtime contract (commands, host, runtime)`.

### Task A1: Storage measurement and decision

**Files:** `spikes/StorageSpike/` (console project, not in `Bolt.sln`), `docs/reports/m1-storage.md`.

Measure, with hand-built trees as in `spikes/ExprTreeSpike`, Release, pinned to a performance core as that spike's report describes, median of 5 after warm-up:

| Case | Approach 1 (shared static tables) | Approach 2 (emitted program type) |
|---|---|---|
| global int and float read/write in a loop, 100M ops | `static int[]`/`float[]` slots | static fields of an emitted class |
| object field read/write, 100M ops | generic object with `int[]`/`float[]`/`string[]` field arrays | emitted class per Blitz type with real fields |
| 20M calls, signatures `(int,float,string)->float` and `()->int` | static `Delegate[]` + cast | static delegate fields of the emitted class |
| string building, 2M `s = s + Str(i)` then `Len` | same in both | same in both |

Also establish for approach 2: types are defined with `AssemblyBuilder.DefineDynamicAssembly(..., AssemblyBuilderAccess.RunAndCollect)`; compiled lambdas (`LambdaExpression.Compile()`) can read and write the emitted static fields and construct the emitted classes; the object classes derive from a C# base class `BlitzObject` (list links, `Deleted` flag) declared in the spike.

Decision rule (from the spec): keep approach 2 if it works and is no more than 10% slower than approach 1 on every case; else approach 1.

- [ ] Write the spike, run it, write the report: machine, method, table of results, the decision, and anything that did not work as expected.
- [ ] Commit `docs: storage measurement for Milestone 1`. Report the decision; later tasks say "the chosen storage".

### Task A1b: The Blitz3D oracle

**Files:** `tools/BlitzOracle/` (console project, in `Bolt.sln`), `tests/Bolt.Blitz.Tests/Oracle/OracleTests.cs`, `README.md` (a short "Checking against real Blitz3D" section).

**Interfaces (Produces):**

```csharp
namespace Bolt.Blitz.Oracle;
public static class Blitz3DOracle
{
    /// Path of blitzcc.exe: env BOLT_BLITZ3D (the Blitz3D folder) if set, else the first `Original/Blitz3D`
    /// found walking up from the current directory; null when there is none.
    public static string? CompilerPath { get; }
    public static bool IsAvailable { get; }
    /// Runs the program on real Blitz3D and returns what it printed, "
" line ends.
    /// Throws OracleException with the compiler's message on a compile error, and on a timeout (default 20 s) after killing the process tree.
    public static string Run(string source, string input = "", int timeoutMs = 20000);
}
```

Command line: `dotnet run --project tools/BlitzOracle -- program.bb [input.txt]` prints the output; exit code 1 and the message on a compile error or timeout.

How it works (verified by hand: `blitzcc.exe file.bb` with the `blitzpath` environment variable set to the Blitz3D folder compiles and runs a program with no window as long as the program opens none): real Blitz3D has no standard output, so the oracle rewrites the program. Outside string literals and comments, the words `Print`, `Write` and `Input` become `OPrint`, `OWrite` and `OInput`, and the oracle appends definitions of those three functions that write to a file in a fresh temporary directory (which is also the working directory and is deleted afterwards). `OPrint(s$="")` writes the pending `OWrite` text plus `s` as a line; `OInput$(prompt$="")` takes the next line of the scripted input (stored in a `Data`-free way, for example a second file read with `ReadLine`) and writes prompt plus answer as a line, which is exactly what `TestHost.ReadLine` records. Output is flushed on every line (close and reopen, or accept loss on a crash: choose and document), so a program that ends by a runtime error still yields what it printed before. A program that never ends is killed at the timeout.

Tests (each skipped with `Assert.Skip` when `!IsAvailable`): `Print 7/2` gives `3
`; `Write "a" : Write "b" : Print "c"` gives `abc
`; `n = Input("? ") : Print n * 2` with input `21` gives `? 21
42
`; a `Print` inside a string literal and inside a comment is untouched (`Print "Print x" ; Print y` gives `Print x
`); a compile error (`Print )`) throws `OracleException` containing Blitz3D's message; `While 1 : Wend` throws a timeout within the given 2 s and leaves no `blitzcc` or child process running; mixed case `pRiNt 1` works.

Later tasks use it two ways: by hand through the command line to find an expected value, and automatically: Task A3's `BlitzRun.Output` calls `Blitz3DOracle.Run` and asserts equal output whenever the environment variable `BOLT_ORACLE=1` is set and the oracle is available, so `BOLT_ORACLE=1 dotnet test tests/Bolt.Blitz.Tests --filter "FullyQualifiedName~Conformance"` checks every conformance program against real Blitz3D. Each compiler task from A3 on runs that command before committing and reports the result. (`BlitzRun.Fails` cases are not sent to the oracle: real Blitz3D reports runtime errors in a dialog.)

- [ ] Tests, implement, commit `feat: Blitz3D oracle for checking expected outputs`.

### Task A2: Conversions and the typed result

**Files:** `CodeGen/BlitzType.cs`, `CodeGen/Typed.cs`, `CodeGen/Conversions.cs`, `Runtime/Language/BlitzConvert.cs`; tests `Conformance/BlitzConvertTests.cs`, `CodeGen/ConversionsTests.cs`.

**Interfaces (Produces):**

```csharp
public readonly record struct Typed(Expression Expression, TypeTag Type)   // Type.Kind Unspecified = statement, no value
{ public static Typed Statement(Expression e); }

public static class BlitzConvert            // called from compiled code and from commands
{
    public static string ToString(int value);
    public static string ToString(float value);   // stdutil ftoa
    public static int ToInt(float value);         // Blitz3D float-to-int
    public static int ToInt(string value);        // atoi rules
    public static float ToFloat(string value);    // atof rules
}

static class Conversions
{
    public static Typed To(Typed value, TypeTag target, SourcePosition at);     // BlitzCompileException "Illegal type conversion" when not allowed
    public static Typed Binary(string op, Typed left, Typed right, SourcePosition at);
    public static Typed Unary(string op, Typed operand, SourcePosition at);
    public static Expression Truth(Typed value, SourcePosition at);             // bool for If/While
}
```

Values this plan fixes (all others from the source, cited: `blitz/exprnode.cpp`, `blitz/codegen_x86`, `stdutil/stdutil.cpp`):

- `ToString(1.0f)` = `"1.0"`, `ToString(3.5f)` = `"3.5"`, `ToString(-0.25f)` = `"-0.25"`, `ToString(1f/3)` = `"0.333333"`; large and tiny magnitudes, exponent forms, infinity and NaN: from `ftoa`, with at least eight cases cited.
- `ToInt("12abc")` = 12, `ToInt("abc")` = 0, `ToInt("  7")` = 7, `ToFloat("1.5x")` = 1.5.
- `ToInt(2.5f)` = 2, `ToInt(3.5f)` = 4, `ToInt(-2.5f)` = -2 (round half to even, the x87 default the generated code uses; confirm in the source and cite).
- Binary operand typing: if either side is string, `+` concatenates and comparisons compare strings; otherwise float if either is float, else int. `^` is always float. `And`, `Or`, `Xor`, `Shl`, `Shr`, `Sar`, `Mod` on floats: per the source. Comparisons return int 1/0. `Not x` is 1 when x is 0 else 0. Object operands allow only `=` and `<>` (same type or `Null`).
- Int `/` and `Mod` by zero call a helper that throws `BlitzRuntimeException("Integer divide by zero")`.

- [ ] Tests as listed, plus one test per operator and operand-type pair for `Binary` (compile the returned expression and evaluate it).
- [ ] Implement, commit `feat: Blitz conversions and typed results`.

### Task A3: Pipeline, expressions, locals, command calls

**Files:** modify `Deferred.cs` (`Build` returns `Typed`), `Symbols.cs`, `Context.cs`, `Parsing/BlitzGrammar.Expressions.cs`, the assignment and command-call parts of `Parsing/BlitzGrammar.Statements.cs`, `ProgramBinder.cs`; create `CodeGen/IStorage.cs`, `CodeGen/ProgramCompiler.cs`, `BlitzProgram.cs`, `Runtime/Language/ProgramState.cs`; tests `Conformance/BlitzRun.cs`, `Conformance/ExpressionTests.cs`.

**Interfaces (Produces):**

```csharp
public enum VarStorage { Local, Parameter, Global, Constant }
public sealed record VarSymbol(string Name, TypeTag Tag, VarScope Scope);      // no ParameterExpression
// Context gains (internal): Expression Access(VarSymbol), constants' folded values, the current function's lambda-level variable list.

public sealed class BlitzProgram
{
    public static BlitzProgram LoadFromText(string fileName, string source, BlitzRunOptions? options = null, Func<string, string?>? readInclude = null);
    public static BlitzProgram Load(string mainFile, BlitzRunOptions? options = null);
    public void Run();                                        // BlitzRuntimeException on a runtime error
    public IReadOnlyCollection<string> CommandsUsed { get; }
    public IReadOnlyCollection<string> CommandsMissing { get; }
}

// tests/Conformance/BlitzRun.cs
static class BlitzRun
{
    public static string Output(string source, string input = "", bool debug = true);   // runs on a TestHost, returns Output with "\n" line ends
    public static BlitzRuntimeException Fails(string source);
}
```

Behaviour:

- Command lookup at compile time: the options' classes and `CommandRegistry.BuiltInClasses` first; a name only in `CommandTable.Blitz3D` compiles to a call that throws `BlitzRuntimeException("Command 'Name' is not implemented yet")` and is listed in `CommandsMissing`. Arguments are converted to the parameter types with `Conversions.To`; omitted ones take the default; too many or too few without defaults is the existing compile error.
- Before each statement the tree stores the statement's id into `ProgramState`'s static slot; `Run` catches `BlitzRuntimeException` without a position, and CLR `NullReferenceException`, `IndexOutOfRangeException`, `DivideByZeroException`, and attaches the position of the last stored id (messages for the CLR ones: `Object does not exist`, `Array index out of bounds`, `Integer divide by zero`).
- An untagged variable is int; a tag on a later use that differs from the first is the existing "Variable type mismatch" error. Constants fold to their value converted to the constant's type (`Const ratio = 3.5` prints `4`).
- `Run` calls `Host.ProgramEnded(byEnd)` exactly once, also after an error.

Tests (`ExpressionTests`, each `Assert.Equal(expected, BlitzRun.Output(src))`):

| Source | Output |
|---|---|
| `Print 7/2` | `3\n` |
| `Print 7.0/2` | `3.5\n` |
| `Print 2^3` | `8.0\n` |
| `Print 10 Mod 3` | `1\n` |
| `Print "Score: " + 10 / 4` | `Score: 2\n` |
| `a# = 7 / 2 : Print a` | `3.0\n` |
| `x = "12abc" : Print x + 1` | `13\n` |
| `Print 1 + "2"` | `12\n` |
| `Print 5 > 3 : Print 3 = 4` | `1\n0\n` |
| `Print Not 5 : Print Not 0` | `0\n1\n` |
| `Print "b" > "a"` | `1\n` |
| `a$ = "x" : a = a + 1 : Print a` | `x1\n` |
| `Const ratio = 3.5 : Print ratio` | `3\n` |
| `Print 1 Shl 4 : Print -16 Sar 2 : Print -16 Shr 28` | `16\n-4\n15\n` |
| `Print Int(2.5) : Print Float(3) : Print Str(4) + 1` | `2\n3.0\n41\n` |
| `z = 0 : Print 5 / z` | fails with `m.bb(1): Integer divide by zero` |
| `Print 5 / 0` | compile error `Division by zero` (real Blitz3D folds constants) |
| `m = -7 : Print m / 2 : k = 2 : Print m / k` | `-4
-3
` (division by a constant power of two is a shift) |
| `Flip` (in the Blitz3D table, not implemented) | fails with `m.bb(1): Command 'Flip' is not implemented yet`; `CommandsMissing` contains `flip` |
| `Print` (no argument) | `\n` |

Plus `Abs`, `Sgn`, `Pi`, `True`, `False`, unary minus, operator precedence (`Print 2 + 3 * 4` → `14`, `Print -2 ^ 2`: from the source), and `Input` (`n = Input("? ") : Print n * 2` with input `21` → `? 21\n42\n`).

- [ ] Write the tests and the `BlitzRun` helper; implement; update the Milestone 0 tests that the `Typed`/`VarSymbol` change breaks; commit `feat: expressions, locals and command calls generate code`.

### Task A4: Control flow

**Files:** `Parsing/BlitzGrammar.Statements.cs`, `Context.cs` (loop exit labels), `CodeGen/ProgramCompiler.cs`; tests `Conformance/ControlFlowTests.cs`.

`If`/`ElseIf`/`Else` (one-line and block), `Select`/`Case` (several values per case, `Default`, first match only, the selector evaluated once), `While`, `Repeat ... Until`, `Repeat ... Forever`, `For ... To ... Step` (int and float counters; the limit and step are evaluated once, the step must be constant as the source requires; negative steps; body skipped when the range is empty), `Exit` (innermost loop), `End` (unwinds to `Run`, `ProgramEnded(true)`).

Tests, minimum: each construct's ordinary case, plus `For i = 1 To 0 : Print i : Next : Print "done"` → `done\n`; `For i = 10 To 1 Step -3` → 10, 7, 4, 1; `For f# = 0 To 1 Step 0.25` prints five values `0.0` … `1.0`; the limit expression calling `Input` is asked once; `Exit` inside `Select` inside `While` leaves the `While`; `Print 1 : End : Print 2` → `1\n` with `EndedByEnd`; nested loops 3 deep.

- [ ] Tests, implement, commit `feat: control flow generates code`.

### Task A5: Labels, Goto, Gosub, Return

**Files:** as A4; `Runtime/Language/ProgramState.cs` (Gosub stack); tests `Conformance/JumpTests.cs`.

`Goto` anywhere within the same function or the main program, including into and out of loop and `If` bodies; `Gosub`/`Return` in the main program as an int stack plus a switch over return sites (spike Finding 9); `Return` in the main program with an empty stack ends the program as the source does (confirm and cite).

Tests, minimum: forward and backward `Goto`; `Goto` out of three nested loops; **Review Focus 1**: 

```
For i = 1 To 3
  Gosub show
Next
Print "end" : End
.show
Print i
Return
```
→ `1\n2\n3\nend\n`; a `Goto` into a `For` body from outside followed by the loop finishing with the counter intact; nested `Gosub` 1,000 deep returns correctly; a label inside an `If` body reached by `Goto`.

- [ ] Tests, implement, commit `feat: Goto and Gosub generate code`.

### Task A6: Functions, globals, constants

**Files:** `CodeGen/ProgramCompiler.cs`, the chosen `IStorage` implementation, `Context.cs`, grammar call sites; tests `Conformance/FunctionTests.cs`.

**Interfaces (Produces):** `IStorage` (internal): `Expression Global(VarSymbol)`, `Expression FunctionDelegate(FunctionSymbol)` plus what Tasks A7 and A8 add. Its final members are the implementer's choice; nothing outside `CodeGen/` uses the concrete storage type.

One lambda per function, reached through the chosen storage so calls can be made in any order (mutual recursion). Parameters by value with defaults filled at the call site; locals zeroed per call; `Return` with no value or falling off the end gives 0, `0.0`, `""` or `Null`; the return value is converted to the function's type; `Global` initialisers run where they are written in the main program; a function reading a global sees the current value.

Tests, minimum: recursion (`Fact(10)` → `3628800`); mutual recursion declared in reverse order; defaults (`Function F(a, b = 5)`), string and float parameters and returns; a local with the same name as a main-program local is separate; `Global g = 3` changed in a function and read in main; a function used before its definition; `Function F#()` falling off the end prints `0.0`; **Review Focus 4**: an error two calls deep reports the innermost line and nothing after it prints; **Review Focus 5**: unbounded recursion fails with `Stack overflow` at a Blitz line.

- [ ] Tests, implement, commit `feat: functions and globals generate code`.

### Task A7: Arrays and Data

**Files:** `Runtime/Language/BlitzArrays.cs`, `Runtime/Language/BlitzData.cs`, storage, grammar; tests `Conformance/ArrayTests.cs`, `Conformance/DataTests.cs`.

`Dim a(n)`, `Dim m#(x, y)`, `Dim s$(n)`, arrays of objects; index 0..n inclusive per dimension; re-`Dim` at run time replaces the array with a cleared one of the new size; arrays are program-wide and usable from functions. Debug mode checks each dimension (`Array index out of bounds`); release checks only the flattened index. Blitz arrays (`Local a[10]`, `Global v#[3]`): fixed size, 0..n, bounds-checked, passed to functions by reference as the source allows. `Data`, `Read` (converting to the variable's type), `Restore` and `Restore label`; reading past the end is `Out of data`.

Tests, minimum: fill and sum a 1-D and a 2-D array; index `n` is legal and `n + 1` fails with the line; `m(0, 5)` on `Dim m(3, 3)` fails in debug mode; re-`Dim` clears; string arrays start as `""`; `Read a, b#, c$` from `Data 1, 2, 3` gives `1`, `2.0`, `3`; `Data "x", 1.5` read into ints; `Restore lbl` re-reads from the label; reading past the end fails with `Out of data`.

- [ ] Tests, implement, commit `feat: arrays and Data generate code`.

### Task A8: Types and objects

**Files:** `Runtime/Language/BlitzObjects.cs`, storage, grammar; tests `Conformance/TypeTests.cs`.

`Type`/`Field` (int, float, string, object and `Field v[n]` vector fields), `New`, `Delete`, `Delete Each`, field access `p\x`, chains `a\b\c`, `First`, `Last`, `After`, `Before`, `Insert ... Before/After`, `For x.T = Each T`, `Null`, object `=`/`<>`, `Handle`, `Object.T`. Shapes per spike Finding 9: `New` appends to the type's list; `Delete` unlinks, marks the object dead and keeps its next link; a dead object equals `Null`; field access on `Null` or a dead object is `Object does not exist`; `Delete Null` does nothing; `Object.T(h)` is `Null` for an unknown handle or one of another type.

Tests, minimum: create three, iterate in creation order; `Insert` reorders; `First`/`Last`/`After Last` is `Null`; **Review Focus 2**: inside `For ... Each` delete the current object, delete the next object, and `Delete Each`, each ending cleanly with the right count printed; a deleted object compares equal to `Null`; field read on `Null` fails with the line; string fields start `""`; vector field bounds; `Handle`/`Object` round trip and mismatch; an object field holding another object, three levels of `\`; objects passed to and returned from functions; two types keep separate lists.

- [ ] Tests, implement, commit `feat: types and objects generate code`.

### Task A9: Whole-corpus compile

**Files:** `tests/Bolt.Blitz.Tests/CorpusCompileTests.cs`, `tests/Bolt.Blitz.Tests/corpus-known-failures.txt` (add kind `compile`), `tests/Bolt.Blitz.Tests/CorpusParseReport.cs` → also writes `docs/reports/corpus-compile.md` under `BOLT_WRITE_CORPUS_REPORT=1`.

Every bundled program that binds today compiles with `BlitzProgram.Load` (no `Run`) or fails with an allow-listed error whose reason cites the Blitz3D source. The report lists: programs compiled, failures, the programs whose main program or any function exceeds 2,000 statements (name and count), total compile time, and the ten slowest.

- [ ] Write the test; fix every failure it exposes in the builders (each fix gets a conformance test first); a failure that is a real error in the Blitz program goes on the allow-list.
- [ ] Regenerate reports, commit `test: every bundled program compiles to delegates`.

### Task A10: Debug mode hooks

**Files:** `Runtime/IBlitzDebugger.cs`, `Runtime/Language/ProgramState.cs`, `CodeGen/ProgramCompiler.cs`, `BlitzRunOptions.cs` (`Debugger` property), grammar (`Stop`); tests `Conformance/DebugTests.cs`.

**Interfaces (Produces):**

```csharp
public interface IBlitzDebugger
{
    /// Called on the program's thread when it pauses. Return how to go on.
    DebugAction Paused(DebugPause pause);
}
public enum DebugAction { Continue, Step, StepOver, Quit }
public sealed record DebugVariable(string Name, TypeTag Type, object? Value);
public sealed record DebugFrame(string Function, SourcePosition Position);          // "" for the main program
public sealed record DebugPause(SourcePosition Position, IReadOnlyList<DebugFrame> Stack,
                                IReadOnlyList<DebugVariable> Locals, IReadOnlyList<DebugVariable> Globals);
// BlitzRunOptions: public IBlitzDebugger? Debugger { get; set; }
// BlitzRuntime:    public void RequestPause();     // thread-safe; pauses at the next statement (Ctrl+Break uses it)
```

In debug mode every statement, after storing its id, checks a pause flag through a C# helper that reads a `volatile` field (spike Finding 8); only when it is set does the tree build the locals array and call the `NoInlining` handler. `Stop` sets the flag. `Step` pauses at the next statement anywhere; `StepOver` at the next statement at the same or a shallower call depth; `Quit` ends the program like `End`. With no debugger set, `Stop` does nothing. In release mode no check is emitted and `Stop` is a no-op. `DebugLog text` calls `Host.DebugLog` in both modes (add it to `ConsoleCommands`).

Tests (a recording `IBlitzDebugger`): `Stop` pauses at its own line with the locals' names and current values and the globals; inside a function the stack has two frames and the locals are the function's; `Step` three times visits three consecutive statements including into a called function; `StepOver` does not enter it; `Quit` ends with `Ended`; `RequestPause` from another thread stops a `While 1 : Wend` loop; release mode never calls the debugger; `DebugLog "x"` reaches `TestHost.DebugLines`.

- [ ] Tests, implement, commit `feat: debug mode with Stop, stepping and variable inspection`.

### Task A11: Speed check

**Files:** `tools/BlitzBench/` (console project in `Bolt.sln`), `docs/reports/m1-speed.md`.

The spike's benchmarks (a) and (b), written as Blitz source and compiled by `BlitzProgram`, plus the same loops over globals and over object fields, each against the equivalent C#; method as in the spike report. Gate: (a) and (b) within 3x of C# in release mode. Debug mode is measured and reported without a gate.

- [ ] Write, run, write the report. If the release gate fails, stop and report; do not tune without direction. If debug mode is worse than 3x, say so in the report and recommend the back-edge-only check.
- [ ] Commit `docs: Milestone 1 speed report`.
