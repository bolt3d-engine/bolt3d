# Writing brief: the command reference

Read this whole file before you write or review a page. The tests list every failing page at once, so run them and fix the whole list. It is all you are given of the design. The rules are checked
by `tests/Bolt.Ide.Tests/Core/HelpContentTests.cs`; a page that passes the tests can still be bad, and the reviewer's
checklist at the end is what catches that.

## Who reads a page

A beginner in Blitz BASIC, in Bolt3D (the editor), who pressed F1 on a command, or who is scrolling a category
page or the completion list. They want to know what the command does, what to pass, what to watch for, and to see a
small program that works. They do not know the source code, Blitz3D's manual or what "the runtime" means. Write plain
short sentences in British spelling (colour, centre, initialise). No jokes, no praise ("powerful", "easy"), no
filler ("This command allows you to ..."). A page is usually 80 to 250 words plus the example.

## The page file

One file for each command: `docs/help/commands/<Name>.md`, the name exactly as the catalog spells it. It is Markdown
with prose only: **no level-1 heading and no signature** (the editor shows both). Sections, each only when it has
something to say, always in this order:

1. An opening paragraph (always).
2. `## Parameters`: one bullet for each parameter, named exactly as the signature shows it, with its `#` or `$`
   sign, in the signature's order: `- `name#`: what it is.` Each says the unit and range where there is one (pixels,
   degrees, 0 to 1, milliseconds), and what the default does when the parameter is optional.
3. `## Returns`: present exactly when the command returns a value. Says what the value is, and what comes back on
   failure (for example 0 from a `Load` command).
4. `## Things to know`: what a reader would otherwise find out the hard way. Needed mode (`Graphics` or `Graphics3D`
   first); the error message that a bad handle or value stops the program with, quoted exactly; order effects; what
   must be freed. Where `docs/blitz-differences.md` lists a difference from Blitz3D for this command, one item says
   so, starting "In Blitz3D".
5. `## See also`: required. Two to six names, each one code span alone in a bullet, each an existing command, never
   the page's own.
6. `## Example`: required for every implemented command (see below).

Other headings are refused by the tests. Do not write the page's name as a heading. Links are allowed only to
pages that exist (`[text](example:path.bb)` for a sample program; the existing pages show the form).

### The opening paragraph

The first sentence says what the command does and stands alone: the completion list shows it by itself. It does not
start with the command's name, ends with a full stop, is at least 20 characters, and uses no `e.g.`, `i.e.` or
`etc.` anywhere in the paragraph (the sentence is cut at the first full stop followed by a space).

### The example

A short complete program, usually under 30 lines, that shows this command doing its job.

- It uses only what the program draws itself or the files in `samples/blitz/media` and `samples/blitz/sprites`,
  loaded as `"../media/stones.png"` and `"../sprites/ship.bmp"` (the Run button runs a block from a `help` folder
  beside copies of those two folders). Any other media file name fails the tests unless the program creates the file.
  Examples that write files are marked ```bb (no Run button) for now.
- A window is at most 640 x 480. `Graphics3D` is allowed. A loop ends on Esc (`KeyHit(1)`).
- Marked ` ```bb run ` (it gets a Run button) unless it plays sound, in which case ` ```bb `. No `Sound`, `Music` or
  `Channel` command in a `run` block.
- Close relatives may share one example text (`PeekByte` and `PokeByte`), repeated on each page.
- A command that cannot be shown safely or alone gets a program that compiles, marked ` ```bb ` without `run`, with a
  line under it saying why there is no Run button: starting other programs (`ExecFile`), the network commands,
  full-screen modes, anything that changes files outside the temporary folder.
- An example never calls a command Bolt does not implement.
- Never write that a command stops with "This command needs a window": a program always has a window, and that
  message is met only by tests and tools (`docs/blitz-differences.md`). Run a probe without `Graphics` to see what
  really happens.
- `Not` applies to everything after it, as in Blitz3D: `While Not KeyHit(1) And n < 40` means
  `While Not (KeyHit(1) And n < 40)` and never ends, and `a And Not b` does not compile. Write
  `While Not KeyHit(1)` alone and leave the loop with `If n >= 40 Then Exit`.
- Every `bb` block is compiled by the tests as a whole program, so it must stand alone.

### A page for a command that is not implemented

One or two sentences on what the command is for, then the sentence "Bolt does not have this command." and then "A
program that calls it stops at that line with the error "Command '<Name>' is not implemented yet", and the editor marks the call." Then, when there is one, what to use instead (as `code` names). Sections
allowed: `## Parameters` (optional here, when the signature has parameters) and `## See also` (optional, one to six
names). No `Returns`, no example, no `bb` block. The first-sentence rules above hold.

## The model page: `Rect`

The page below passes every rule. Match its register and length, not its words.

````markdown
Draws a rectangle in the current colour, either filled or as an outline, on the current drawing buffer.

## Parameters

- `x`: the left edge in pixels, counted from the left of the buffer (0 is the left-most pixel).
- `y`: the top edge in pixels, counted from the top of the buffer (0 is the top row).
- `width`: how many pixels wide the rectangle is.
- `height`: how many pixels high the rectangle is.
- `solid`: 1 fills the rectangle and 0 draws only its outline, one pixel thick. Any other value fills it too. Leave it out to fill.

## Things to know

- Open a window of your own size with `Graphics` first. Without a `Graphics` call the program draws in a 400 by 300 window.
- The colour is the one `Color` last set. The rectangle covers the pixels from `x` to `x + width - 1` and from `y` to `y + height - 1`, so a `width` of 10 is exactly 10 pixels wide.
- A `width` or `height` of 0 or less draws nothing, even for an outline.
- The outline stays inside that area, so a 3 by 3 outline is a ring of eight pixels around one empty pixel.
- `Origin` moves every coordinate, and `Viewport` cuts the drawing off at its edge. Parts outside the buffer are left out without an error.
- Drawing on the back buffer shows on screen only after `Flip`.

## See also

- `Color`
- `Oval`
- `Line`
- `Origin`
- `Viewport`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

x = 0
While Not KeyHit(1)
	Cls

	Color 40,60,120
	Rect 0,380,640,100
	Color 255,255,255
	Rect 40,40,200,120,False

	x = (x + 4) Mod 640
	Color 255,200,0
	Rect x,300,60,40,True

	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
````

Notice: the opening sentence stands alone; every claim in "Things to know" was checked against
`Raster.Rect` in `src/Bolt.Blitz/Runtime/Graphics/Raster.cs` and by running a probe program; the example draws its
own picture and ends on Esc.

## Where the facts come from, in this order

Every statement on a page is traced to one of these. If you cannot trace it, leave it out or run a program.

1. The implementing method and its XML comments in `src/Bolt.Blitz/Runtime/Commands/*.cs` (the class's category is
   the file's), and the engine code it calls (`src/Bolt.Blitz/Runtime/...`, `src/Bolt.Physics`, `src/Bolt.Audio`). The
   class doc comment often names the Blitz3D source file it follows.
2. The tests of that command: `tests/Bolt.Blitz.SmokeTests/` (search for the command's name).
3. `docs/blitz-differences.md` (differences from Blitz3D) and `docs/reports/command-coverage.md` (what is implemented).
4. A doubt about behaviour: a small program run on Bolt (next section).

The catalog (`tools/Bolt.Ide.Core/Catalog/`) gives each command's signature, whether it returns a value, its
category and whether it is implemented. `Bolt.Ide.Tests` checks your parameter names against it.
Never use Blitz3D's help text, nor memory of it, as a source: it is not ours and Bolt differs in places.

## How to check a doubt

Write the smallest program that shows the behaviour into the scratch folder the task names (never into the
repository, never under `Original/`, `External/` or `My Code/`). Print results with `Print`, or read pixels with
`ReadPixel`, and let the program end by itself. Run it with:

```
tools/Bolt.Cli/bin/Debug/net10.0/bolt.exe run <file.bb> --mute
```

The controller has built the command-line tool and the tests before the batch starts. Several writers work at once, so
never build: do not use `dotnet run` or `dotnet build`, and run the tests with `--no-build`:
`dotnet test tests/Bolt.Ide.Tests --no-build --filter "FullyQualifiedName~HelpContentTests"`.

Always `--mute`; set `BOLT_NO_WINDOW_TESTS=1` and `AVALONIA_TELEMETRY_OPTOUT=1` in the environment of every dotnet
command. `--no-wait` and `--release` exist; `bolt check <file.bb>` compiles without running. Do not run a program that
loops until Esc without an exit of its own: give a copy a frame counter. Do not move the mouse pointer; do not kill or
count processes by name.

## The media files that exist

`samples/blitz/media`: `checker.png`, `ripples-normal.png`, `sand.png`, `stones-normal.png`, `stones.png`.
`samples/blitz/sprites`: `orb.bmp`, `rover.bmp`, `ship.bmp`, `tile.bmp`.
In a block they are `"../media/<file>"` and `"../sprites/<file>"`. There is no model, sound or font file: a 3D
example makes its shapes with `CreateCube` and the like, a sound example is not run.

## What never to do

- Do not copy Blitz3D's help text or its wording; write your own from the code.
- Never open, read, run or search anything under `Original/`, `External/` or `My Code/`. No web.
- `src/` is read-only: you write only your batch's files under `docs/help/commands/`. Several batches are written at
  the same time in the same folder: never touch another batch's pages, never run `git add`, `git commit`, `git stash`
  or `git checkout`. The controller commits each batch.
- No sound in tests or `run` examples. No commit unless the task says so; nothing is pushed.
- Do not add a page for a name that is not a command, and do not edit `HelpContentTests.cs` (the controller deletes
  a category's line from `PendingCategoryList` when the category is done). To hold your pages to the strict rules,
  set the environment variable `BOLT_HELP_CHECK` to your categories' titles, separated by semicolons, for example
  `BOLT_HELP_CHECK="Draw;Text;Console"`, and run
  `dotnet test tests/Bolt.Ide.Tests --no-build --filter "FullyQualifiedName~HelpContentTests"`. For a category split between
  two batches, the first batch cannot pass `EveryWrittenCommandHasAPage` for the other half's pages: ignore exactly
  those messages, and say so in your report.
- Do not describe what Blitz3D does where Bolt differs: the page describes what Bolt does today.

## The writer's report

Leave a short report with: the pages written (names); every statement you could not confirm (and what you did
instead: left out or marked for the reviewer); every **fault** found, that is, a command that does not do what its code
comments, its tests or valid Blitz behaviour say, each with the program that shows it (the controller gathers them
into `docs/reports/command-reference.md`; do not edit that file). Do not fix faults; the page describes what Bolt
does today.

## The reviewer's checklist

The reviewer did not write the pages. For each page:

1. Trace every item of "Things to know", every parameter unit and range and every error message to code (method,
   engine, test, or a program you ran). Quote the line you found. Anything not traceable is a finding.
2. Read for copied or hollow text: Blitz3D wording, sentences that restate the command's name ("Rect draws a
   rect"), parameters described as "the value of x", the same sentence on many pages.
3. Run at least one example in five on Bolt with `--mute` (a copy that ends by itself) and check that it does what the
   page says; run every example that touches files.
4. Read each first sentence alone, as in the completion list: does it say what the command does?
5. Check the See also names are the useful neighbours, not just alphabetical ones.
6. Run `dotnet test tests/Bolt.Ide.Tests --no-build --filter "FullyQualifiedName~HelpContentTests"` with `BOLT_HELP_CHECK` set
   to the batch's categories; it must be green apart from the other half of a split category.
