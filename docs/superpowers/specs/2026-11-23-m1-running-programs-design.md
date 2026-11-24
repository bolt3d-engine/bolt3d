# Milestone 1: Blitz programs run

Date: 2026-11-23
Status: draft, awaiting approval
Parent: `2026-11-23-blitz-engine-design.md` (approved). This document
details the Milestone 1 row of its roadmap and does not reopen it.

Items marked **(decided)** come from the project owner or the approved
parent design. Items marked **(my call)** were filled in by the design
author and are open to correction.

## Intent and why

After Milestone 0 the compiler reads every bundled Blitz3D program and
checks its names, but produces no code: almost every builder returns an
empty expression. The engine draws 2D from C#, but nothing connects the
two. Milestone 1 closes that gap. At the end, `bolt run hello.bb` compiles
a Blitz program to expression trees and runs it in a window.

The milestone is mostly about the **language**. Of the 325 bundled
programs only about 30 avoid 3D, and 25 of those are the `basic_tuts`
tutorials (`Print`, `Input`, loops, arrays, types). Every later milestone,
including the 21 `samples/mak` programs that are the first finish line,
runs on the language core built here. So the language must be complete
and exact now; the 2D command set only needs to cover what the bundled
programs use.

## Goals

1. **The whole language generates code.** Every bundled program that
   parses today (344 of 347) compiles to runnable delegates. A command the
   runtime does not have yet does not stop compilation; calling it at run
   time raises a clear error naming the command.
2. **Blitz3D's semantics, exactly.** Conversions, operators, integer and
   float behaviour, string formatting, `Type` lists, `Data`, `Gosub`,
   arrays and function calls behave as the Blitz3D source says. The source
   at commit `6beb288` is the authority, as in Milestone 0.
3. **The 25 `tutorials/basic_tuts` programs run correctly**, unchanged,
   from `bolt run`.
4. **The non-3D commands the bundled programs use are implemented**:
   maths, strings, files, time, input and 2D graphics (list under
   "Command scope").
5. **Runtime errors name the Blitz file and line.**
6. **Debug mode**: `Stop`, `DebugLog` and the console prompt described in
   the parent design.
7. **Running a program from C# is a few lines**, and a C# developer can
   add their own commands (the route the shader commands will take in
   Milestone 5).

## Non-goals

- Any 3D command (`Graphics3D`, entities, cameras, meshes), audio,
  networking (TCP, UDP, DirectPlay) and joystick force feedback. They
  compile, and fail at the call with "not implemented yet".
- 2D commands no bundled program uses, unless they fall out for free.
- Writing compiled programs to disk. They live in memory.
- Splitting very large program bodies across several compiled methods
  (see "Known limits").
- Linux and macOS.
- A graphical debugger.

## Anti-goals

- Behaviour that is "close enough". A program that prints `3.5` where
  Blitz3D prints `3.50000` is a failure, because later programs lean on
  these details in ways nobody will spot by eye.
- Blitz concepts leaking into the engine. The engine gains general
  features (reading pixels back, pumping events); handles, masks as Blitz
  defines them, scancodes and buffers-by-number stay in the Blitz runtime.
- A design that only works for the tutorials. Each choice below is made
  for the 3D programs that come next.

## Constraints

- Expression trees, compiled in process **(decided)**. The spike's findings
  bind this design:
  - every Blitz variable and hidden temporary is declared at the level of
    its function's lambda, never in an inner block;
  - anything on a hot path must not be reached as a constant embedded in
    the tree (4-5x slower); it is reached through static storage;
  - there is no debug information; source positions are carried
    explicitly;
  - a volatile read needs a C# helper.
- .NET 10, Windows first, existing packages only. A missing dependency
  stops that piece and goes to the owner **(decided)**.
- `Bolt` (engine) keeps no dependency on `Bolt.Blitz` **(decided)**.
- The engine stays usable on its own terms: additions are ordinary public
  C# API, idiomatic, documented, tested with the fake GPU device.

## Approaches

How the compiled program stores its state is the one real choice, because
it decides speed, whether two programs can exist in one process, and how
the debugger sees variables.

1. **Everything in shared static tables.** Globals in static arrays
   (`int[]`, `float[]`, `string[]`, `object[]`) indexed by slot; functions
   in a static delegate array; `Type` objects as the spike's generic class
   with one array per field kind. Pure expression trees, no other code
   generation. Costs: every global access is an array access with a bounds
   check, object fields cost two indirections, and only one program can be
   loaded per process.
2. **A small emitted "program type", code still in expression trees.**
   `System.Reflection.Emit` defines, per program, one class with a static
   field per global, per `Dim` array and per function delegate, and one
   class per Blitz `Type` with real fields. No method bodies are emitted:
   all code is still expression trees, which read these fields with
   `Expression.Field`. Costs: a second mechanism (about a hundred lines)
   and one more thing to verify on .NET 10. Gains: static-field speed for
   globals and calls, typed fields for objects, several programs per
   process, and objects whose fields a debugger can simply read.
3. **Emit IL for everything.** Rejected: it abandons the owner's choice of
   expression trees, and the spike found no need for it.

**Chosen: 2, proven first (my call).** The first compiler task measures 1
and 2 on the cases the spike left unmeasured (global reads and writes,
object field access, string building, calls with mixed signatures) through
the real builders. Approach 2 is kept if it works on .NET 10 and is no more
than 10% slower than approach 1 on any of the four cases; otherwise
approach 1 is used, with the one-program-per-process limit the owner has
already been told about.

"Several programs per process" means one after another, or loaded side by
side but **run one at a time**. Two Blitz programs running at once on
different threads is not supported in this milestone, so the current
statement id, the running `BlitzRuntime` and the pause flag may live in
shared static slots under either approach. Either way the
compiler hides the choice behind one small interface (`IStorage`: "give me
the expression for global X / field F of type T / function F"), so nothing
else in the compiler knows which is in use.

## Design

### Packages and layout **(my call)**

| Project | Change |
|---|---|
| `Bolt` | Additions listed under "Engine additions" |
| `Bolt.Blitz` | Gains a reference to `Bolt`. Holds the compiler (existing), code generation, the language runtime and the command implementations |
| `bolt` (new, `tools/Bolt.Cli`) | `bolt run file.bb [--release] [-- args]` |
| `Bolt.Blitz.Tests` | Language conformance tests, command tests, tutorial transcripts |

One package for compiler and runtime, as the parent design says. Inside
it, code that needs a window sits behind a small host interface (below),
so everything except graphics and input commands is tested without one.

### Running a program from C#

```csharp
using Bolt.Blitz;

var program = BlitzProgram.Load("game.bb");      // parse, bind, compile; throws BlitzCompileException
program.Run();                                   // opens a window when the program needs one

// or, with choices:
var options = new BlitzRunOptions
{
    Debug = true,                                // checks, Stop, DebugLog; default true
    CommandLine = "level2",
    Commands = { typeof(MyCommands) },           // extra commands, see below
};
BlitzProgram.Load("game.bb", options).Run();
```

`BlitzProgram.LoadFromText(name, source, options)` compiles from a string.
`Run` returns when the program ends (end of main program, `End`, window
closed) and throws `BlitzRuntimeException` (message in the form
`file.bb(12): Array index out of bounds`) when the program fails.
`program.CommandsUsed` and `program.CommandsMissing` list what it calls and
what the runtime lacks.

### Commands

A command is a public static C# method marked `[BlitzCommand]`. Its Blitz
signature is read from the method: `int`, `float`, `string` parameters and
return, C# default values as Blitz defaults, the method name as the
command name unless the attribute gives one.

```csharp
public static class MyCommands
{
    [BlitzCommand] public static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
```

Commands that need the running program's state (current drawing buffer,
handle tables, open files) take a `BlitzRuntime` as their first parameter;
the compiler supplies it and it is not part of the Blitz signature.

The table read from the Blitz3D source in Milestone 0 stays the reference
for built-in commands: a test checks every built-in implementation against
it (name, return type, parameter count, types and defaults) and fails on
any mismatch. A second generated report lists, per command, implemented or
not and how many bundled programs use it.

How the runtime object reaches a command cheaply (a static slot, or a
field of the emitted program type) is settled by the storage measurement
above.

### Typed builders (the rework of `Deferred` and `Context`)

Today a builder returns an `Expression` and most return an empty one.

- A builder returns a **typed result**: the expression and its Blitz type
  (int, float, string, object of type T, or none for a statement). All
  conversion decisions use the Blitz type, never the CLR type of the
  expression.
- One place (`Conversions`) holds every implicit conversion and the
  operator rules: which operand type wins, what each operator returns,
  int to float, float to int (Blitz3D's rounding), number to string
  (Blitz3D's float formatting), string to number, comparisons of strings
  and objects, `Null`.
- `VarSymbol` no longer owns a `ParameterExpression`. It names a storage
  kind: lambda-level local, parameter, global (through `IStorage`),
  constant (folded to its value at compile time), or vector (`Local a[10]`,
  `Field a[10]`).
- `Context` gains what code generation needs and Milestone 0 only counted:
  the exit label of each enclosing loop, the function's return label and
  return type, the Gosub return sites of the main program, label targets,
  and the offset of each `Data` label.
- The s-expression `Text` of each builder stays as it is; the parser tests
  keep passing unchanged.

### Code generation

One compiled lambda per Blitz function and one for the main program. The
shapes the spike proved are used as proven: `Gosub` as a return-address
stack with a switch over return sites, `Goto` as a direct jump, loops as
labels and jumps, `For ... Each` stepping safely over deleted objects,
`Delete` unlinking the object and leaving it recognisably dead.

Details fixed here:

- **Numbers.** Int is 32-bit and wraps. Float is 32-bit; arithmetic is
  done in `float`, not widened. Integer division or `Mod` by zero is a
  runtime error. `^` gives float. Comparison gives int 1 or 0. `And`,
  `Or`, `Xor`, shifts are bitwise on ints; `Not` is logical.
- **Strings** are .NET strings holding characters 0-255, as Blitz strings
  hold bytes. `Chr`, `Asc`, file reads and writes map one byte to one
  character (Latin-1). An unset string is `""`, never null.
- **Objects.** A variable of a Blitz type holds a reference or null.
  Reading a field of `Null` or of a deleted object is the runtime error
  Blitz3D gives in debug mode. A deleted object compares equal to `Null`.
  `Handle` and `Object.T` go through a per-program handle table.
- **Arrays.** `Dim` arrays are program-wide, sized `n + 1` per dimension,
  may be re-`Dim`med at run time, and are bounds-checked per dimension.
- **Functions.** Arguments by value, defaults filled in at the call,
  locals zeroed on each call, missing `Return` value is 0, `""` or `Null`.
- **`Data`.** One program-wide table of typed values, converted at `Read`
  to the variable's type.
- **`End`** unwinds with an internal exception caught by `Run`.
- **Source positions.** Each statement stores its id into a static slot
  before it runs (the spike's recommended mechanism, 1.0-1.4x). The
  runtime maps the id to file and line when an error is raised.
- **Debug and release (my call; this narrows the parent design's "no
  checks in release").** Debug mode (default) adds the per-statement step
  check, makes `Stop` live and checks each array dimension separately.
  Release mode omits the step check, makes `Stop` a no-op and checks only
  that the flattened array index is inside the array. The position store
  stays in both modes, so every runtime error names its file and line in
  both.

Wherever this list is silent, the Blitz3D source decides.

### The host: where output and input go

Blitz programs call `Print` and `Input` with or without `Graphics`. The
runtime talks to the outside through one interface, `IBlitzHost`, with two
implementations:

- **Window host** (default). `Graphics w,h` opens a Bolt window of that
  size. A program that never calls `Graphics` gets a 400x300
  window, the default display Blitz3D opens at start (`graphics_create`);
  `EndGraphics` returns to it. **(my call)** All modes
  are windowed in this milestone; the depth and mode arguments are
  accepted and ignored, and the gfx-mode enumeration commands report a
  short fixed list.
- **Test host**. No window. `Print` goes to a `TextWriter`, `Input` reads
  from a scripted `TextReader`, time is a fake clock, and key and mouse
  commands (`KeyHit`, `WaitKey`, `MouseWait` and the rest) are answered
  from a script. Drawing commands fail with a clear error. This is what
  makes the language and the text tutorials testable in milliseconds.
  **(my call)** It has no pretend drawing surface: programs that call
  `Graphics` are tested in a real window by the smoke tests.

When the main program ends without `End`, the window host shows "Program
has ended" and waits for a key, as the Blitz3D IDE does; otherwise the
tutorials would flash and vanish. `--release` and `End` close at once.
**(my call)**

### Blitz 2D on the engine

Blitz draws immediately into a "current buffer" (front buffer, back
buffer or an image) and shows the result with `Flip`. The engine draws
inside a `Frame`. The runtime bridges them without changing that rule:

- **One surface (corrected 2026-11-24 from the Blitz3D source; this
  replaces the earlier "two targets, Flip copies").** In a Blitz window the
  front buffer and the back buffer are the same pixels:
  `gxRuntime::openWindowedGraphics` passes one surface for both, and
  `Flip` only paints it. So `FrontBuffer()` and `BackBuffer()` are two
  different handles onto ONE `RenderTarget` of the `Graphics` size. `Flip`
  presents it to the window and waits for the pace clock; nothing is
  copied or swapped, and what was drawn stays. The runtime keeps a `Frame`
  open with the current buffer (the display, or an image) as its target.
- **Pace (my call).** `Flip` and `VWait` wait for the next tick of a 60 Hz
  clock by default, not for the monitor, so programs written for 60 Hz
  displays do not run two or four times too fast on a 144 or 240 Hz one.
  `Flip False` does not wait. `BlitzRunOptions.RefreshRate` changes the
  rate; 0 follows the monitor. On the test host the fake clock advances
  one tick per waiting `Flip` or `VWait`.
- **Text commands (from the source).** `Print`, `Write` and `Input` always
  draw on the display surface, whatever `SetBuffer` says, ignoring
  `Origin` and `Viewport`. The text cursor is in pixels, moves only by
  those commands and `Locate`, and resets on `SetBuffer`, `Graphics` and
  `EndGraphics`. `LoadFont`'s height is a pixel cell height.
- A program that draws to the front buffer and never flips (every `Print`
  tutorial) is presented whenever it waits (`Input`, `WaitKey`, `Delay`,
  `VWait`) and at most every 16 ms while it draws.
- An image is a texture or render target plus Blitz's extras: mask colour
  (black by default), handle point, animation frames. `DrawImage` treats
  mask-coloured pixels as transparent; `DrawBlock` does not. How the mask
  is applied (alpha written when the image is loaded or changed, or a
  shader that discards the mask colour) is left to the builder; drawing
  into an image and then drawing that image must respect the mask.
- `LockBuffer`, `ReadPixel(Fast)`, `WritePixel(Fast)`, `GetColor`, `Plot`
  and pixel-exact `ImagesCollide` work on a CPU copy of the buffer that is
  read back on demand and written back before the next GPU draw.
- `Print`, `Write`, `Input` and `Locate` keep a text cursor on the current
  buffer, in the current font and colour, scrolling as Blitz3D does.
- `LoadFont "Arial", 24, bold, italic, underline` finds an installed font
  by family name. The default font is whatever Blitz3D's source selects,
  matched as closely as the installed fonts allow.
- Key commands take DirectInput scancodes; the runtime maps them to the
  engine's `Key` values.

### Engine additions

General features, each public and tested with the fake device:

1. Read pixels back from a render target (and from the window).
2. Pump window events and advance input without presenting a frame, so a
   Blitz loop that polls keys without flipping still sees them.
3. Find an installed font file by family name and style (Windows first).
4. A shader hook or blend rule sufficient for mask-colour transparency,
   only if the builder chooses the shader route.
5. Whatever small gaps the 2D commands in scope expose (for example
   drawing a sub-rectangle tiled, or scaled and rotated image copies).
   A gap larger than a day's work goes to the owner first.

### Command scope

In scope, by Blitz3D runtime module, every command of the module that a
bundled program uses, plus the rest of the module where it is a few lines:

- maths and strings (all of both modules);
- system: `MilliSecs`, `Delay`, timers, `CommandLine`, `AppTitle`,
  `RuntimeError`, `End`, `Stop`, `DebugLog`, `SeedRnd`, `Rnd`, `Rand`;
- files, directories and streams; banks;
- input: keyboard and mouse fully; joystick commands return "no joystick";
- 2D graphics: `Graphics`, buffers, `Cls`, `Color`, `Plot`, `Line`,
  `Rect`, `Oval`, `Text`, fonts, images (load, create, draw, block, tile,
  rect, mask, handle, grab, copy, scale, rotate, resize, save, collide and
  overlap tests), pixel access, `CopyRect`, viewport and origin.

`ExecFile` (used by two launcher samples) is reported, not run. **(my
call)**

### The debugger

As the parent design describes. Concretely for this milestone:

- `Stop` in debug mode, or Ctrl+Break in the console, pauses at the next
  statement.
- The prompt, in the console `bolt` was started from, shows file, line and
  the source line, and takes: `c` continue, `s` step, `o` step over a
  call, `bt` call stack, `p name` print a variable, `l` list locals and
  globals, `q` quit.
- Locals are CLR locals and invisible from outside, so in debug mode the
  step check, only when a pause is actually pending, hands the handler an
  array of the current function's local values; names come from a table
  built at compile time. The cost when not paused is the flag check the
  spike measured.
- The prompt talks to the runtime through a small public interface
  (`IBlitzDebugger`), so another front end can replace the console later.

## Work split

Three tracks can run at the same time; the fourth follows.

| Track | Contents | Needs |
|---|---|---|
| A. Compiler | Storage measurement, typed builders, conversions, code generation, error positions, `BlitzProgram` API | nothing |
| B. Language runtime | Object lists, strings and float formatting, `Data`, arrays, handles, command binding, test host; maths, string, file, bank, time commands | the command-binding contract, agreed with A on day one |
| C. Engine | The engine additions above | nothing |
| D. Blitz 2D and input | Window host, buffers, images, text, fonts, input, the `bolt` tool, debugger prompt | A, B and C |

## Testing and done

- **Conformance tests**: small Blitz programs run on the test host, output
  compared with the expected text. One group per language area; each
  expectation is justified by the Blitz3D source or documentation, cited
  in the test.
- **Corpus compile test**: every bundled program compiles to delegates, or
  fails with an error on the allow-list.
- **Tutorial transcripts**: each of the 21 `basic_tuts` programs that
  never call `Graphics` runs on the test host with scripted input, and its
  output matches a checked-in transcript derived from the program text.
  The four that do (`counter`, `doublebuffering`, `types1`, `types2`) and
  the text cursor behaviour are run in a real window by the smoke tests
  (they run to the end without error; chosen pixels are checked) and by
  the owner by eye.
- **Speed**: the spike's two benchmarks, written in Blitz and compiled by
  the real compiler, stay within 3x of C# in release mode. Debug mode is
  measured and reported, with no gate; if it is worse than 3x, checking
  for a pause only at loop back-edges and function entries is the first
  remedy.
- **A 2D demo written for this project** (`samples/blitz/`), since the
  bundled programs barely use images: sprites with masks, a loaded font,
  keyboard and mouse.

Milestone 1 is done when all of the above pass, the build has no warnings
and the reports are regenerated.

## Known limits accepted for this milestone

- A main program or function over roughly 2,000 statements is compiled
  unoptimised by the .NET JIT and runs about 2x slower. It still runs
  correctly. The corpus compile test reports which programs are affected;
  splitting is designed when a target program needs it.
- (Lifted on 2026-11-23: the owner supplied a Blitz3D 1.98 installation
  under `Original/`, git-ignored. Its command-line compiler is used as an
  oracle: expected outputs of the conformance tests and tutorial
  transcripts are confirmed against real Blitz3D, and it wins over both
  this document and the open-source code where they disagree.)
- Fonts are rasterised by a different library than Windows GDI, so text
  matches in metrics as closely as possible, not pixel for pixel.

## Left to the builder

- All internal names and file layout.
- The form of the typed result and of `IStorage`.
- How masks are applied.
- The order of commands inside a track, guided by the usage counts in the
  command inventory.
- Test organisation, within the groups above.

## To verify first

1. `System.Reflection.Emit` types with static fields, used from compiled
   expression trees on .NET 10, and their speed against static arrays
   (decides approach 1 or 2).
2. Reading a render target back and drawing to it again within one frame
   on the OpenGL device.
3. How many bundled programs cross the 2,000-statement limit.
