# Bolt IDE: a simple editor with autocomplete, in-place help, examples and tutorials

Date: 2026-12-05. Builds on `main` at `6d6f2a0` (Milestone 5 plus the Linux and macOS fixes), on branch
`claude/bolt-ide-b6d852`. Things marked **(decided)** are the owner's; **(my call)** are mine and open to correction.

## Intent

The owner's request: "a simple autocomplete environment, like original blitz3d with built in examples, tutorials,
demos and help system. I would inspire from duality2d and borland turbopascal ide, where you get help right where you
need, not in some browser. I think avalonia is a right tool for that."

Today a Blitz program is written in some other editor and started with `dotnet run --project tools/Bolt.Cli -- run
file.bb`; what a command takes is looked up in `docs/blitz-differences.md` or remembered. The IDE makes Bolt usable
the way Blitz3D was: open the program, type, get the command's parameters as you type, press F1 and read about the
word under the cursor in the same window, press F5 and see it run, and learn from examples that open with one click.

## Goals

1. **Edit and run (decided).** A desktop application that opens, edits and saves `.bb` files in tabs and runs the
   active one through Bolt, showing the program's output and errors in the window.
2. **Autocomplete (decided).** Command names, keywords and the program's own names complete as you type; a command's
   parameters are shown while its arguments are typed.
3. **Help in place (decided).** F1 on a word shows its help in a pane of the same window. A web browser is never
   opened, for anything.
4. **Built-in examples, tutorials and demos (decided),** listed in the window and opened with one click.
5. **Our own text (decided).** Help and tutorials are written for this project. Nothing is copied from the Blitz3D
   product's help or samples, or from the open-source Blitz3D repository's help.
6. **Avalonia (decided)** is the UI toolkit; approach A below **(decided)**.

## Non-goals (first version)

- A step-by-step debugger in the window (breakpoints, stepping, variables). **(decided: second round)**
- Written descriptions for Blitz3D's own 536 commands: they get generated signature pages now and written pages later,
  in batches by category, as separate work. **(decided)**
- Projects or workspaces: a program is its main file plus whatever it includes.
- More than one compile error at a time: the compiler stops at the first.
- Go to definition, rename, auto-formatting, automatic re-casing of typed words, code folding.
- Building a standalone `.exe` from a program; installers or packaging of the IDE itself.
- Checking the IDE on Linux and macOS. Nothing may be Windows-only by design (see Constraints), but only Windows is
  tested in this round. **(decided)**

## Anti-goals

- Opening a browser or any other program to show help, a link or a licence.
- Completion or help that disagrees with the compiler: a signature shown anywhere must come from the same command
  table the compiler binds against, never from a hand-written copy.
- Any change in how programs compile or run. The IDE adds projects; it changes nothing under `src/` except
  `InternalsVisibleTo` lines and small additive internal entry points (read-only accessors, and the include-aware
  text loader of section 6); no existing path through the compiler changes behaviour.
- An editor that loses text: closing a modified tab or the window asks first; a failed save leaves the tab modified.
- Sound or stray windows from tests: every test run of a program is muted, and only one test starts programs: two short runs, each with a small window
  for a moment.

## Constraints

- The owner's standing rules: the compiler stays on expression trees; nothing under `Original/`, `My Code/`,
  `External/` or `.superpowers/` is touched or read for content; no downloads; no Blitz3D files from the web; nothing
  pushed; no process is killed, signalled or counted by name (the IDE and its tests only ever end child processes they
  started themselves, by handle); tests never move the real mouse pointer and never make sound.
- .NET 10, C#, xUnit, warnings as errors, as the rest of the solution (`Directory.Build.props`).
- Only one Blitz program runs per process, and its window must be created on the thread that runs it
  (`BlitzProgram.Run`). So a program never runs inside the IDE's process.
- Source files are bytes 0 to 255, read by the compiler as Latin-1 (`ProgramLoader`). The editor reads and writes
  `.bb` files as Latin-1 so that what is saved is what compiles.
- Portability: no Win32 calls, no registry, no backslash-only paths; user settings go in the platform's application
  data folder (`Environment.SpecialFolder.ApplicationData`, subfolder `Bolt`).

### Packages (approved by the owner on 2026-12-05)

All are in the local NuGet cache already; licences are as each package's nuspec declares.

| Package | Version | Licence | Used by | What for |
|---|---|---|---|---|
| Avalonia | 11.3.23 | MIT | `Bolt.Ide` | the UI toolkit |
| Avalonia.Desktop | 11.3.23 | MIT | `Bolt.Ide` | Windows, macOS and Linux back ends |
| Avalonia.Themes.Fluent | 11.3.23 | MIT | `Bolt.Ide` | the control theme |
| Avalonia.Fonts.Inter | 11.3.23 | MIT | `Bolt.Ide` | the UI font, the same on every system **(my call; drop it if the owner prefers system fonts)** |
| Avalonia.AvaloniaEdit | 11.4.1 | MIT | `Bolt.Ide` | the text editor control (needs Avalonia 11.0.0 or later) |
| Avalonia.Headless.XUnit | 11.3.23 | MIT | `Bolt.Ide.Tests` only | UI tests with no window on screen |

They bring, transitively: Avalonia.Skia, Avalonia.Win32, Avalonia.X11, Avalonia.Native, Avalonia.FreeDesktop,
Avalonia.Remote.Protocol, Avalonia.BuildServices, Avalonia.Angle.Windows.Natives, MicroCom.Runtime, SkiaSharp 2.88.9
and HarfBuzzSharp 8.3.1.1 with their native assets, Tmds.DBus.Protocol and System.Collections.Immutable. The builder
records every shipped package, direct and transitive, with the licence read from its nuspec, in
`docs/third-party.md`, under a new heading for the IDE. If restore asks for a package or version that is not in the
local cache, the builder stops and asks: nothing is downloaded without the owner's word. No other package is added
(no Markdown package, no TextMate, no MVVM framework, no docking library) without asking.

## Approaches

**A. An Avalonia application with AvaloniaEdit, using the compiler directly (chosen by the owner).** The editor
control brings the text area, the completion window and the insight (parameter) window. Completion and help read the
compiler's own command table through `InternalsVisibleTo`. Errors come from calling the compiler on the text in the
background. Programs run in a child process. Help is Markdown in the repository drawn by a small renderer of our own.
Trade-off: the language features serve only this editor.

**B. A language server plus a thin Avalonia client.** The same features would also serve VS Code. About twice the
work (protocol, a second process, synchronising documents), and the Turbo Pascal kind of help (a pane that follows
the cursor, links that open examples) does not fit the protocol well. Not "simple".

**C. A text-mode IDE drawn by the Bolt engine itself.** Closest to Turbo Pascal's look and no new packages, but it
means writing a text editor, menus and dialogs from nothing, and the owner named Avalonia.

## The design

### 1. Projects

| Project | Kind | Holds |
|---|---|---|
| `tools/Bolt.Ide.Core` | library, no Avalonia reference | everything that can be tested without a UI: the command catalog, the source scanner, completion, call context, diagnostics, the help library and Markdown parser, the examples list, the run launcher and the output parser, settings |
| `tools/Bolt.Ide` | Avalonia application (`WinExe`), assembly `Bolt.Ide` | windows, panes, the editor glue, the Markdown view, commands and keys; also the `run` mode of section 7 |
| `tests/Bolt.Ide.Tests` | xUnit | unit tests of the core, headless UI tests, one opt-out-able run test |

`Bolt.Ide.Core` references `src/Bolt.Blitz`; `Bolt.Blitz` gets `InternalsVisibleTo` for `Bolt.Ide.Core` and
`Bolt.Ide.Tests`. `Bolt.Ide` references `Bolt.Ide.Core` and `tools/Bolt.Cli` (for `BoltCli.Run`). All three are added
to `Bolt.sln`. Code-behind with plain view-model classes; no MVVM framework **(my call)**.

### 2. The window

```
┌ File  Edit  Run  Help ──────────────────────────────────────────────┐
│ [New][Open][Save] [▶ Run F5][■ Stop] [Debug|Release] [Sound on/off]  │
├───────────────┬───────────────────────────────┬──────────────────────┤
│ Examples      │ bounce.bb × │ lake.bb ×       │ Help   [search…] ← → │
│ ▸ Tutorials   │  1 Graphics 640,480,0,2       │ Graphics             │
│ ▸ Examples    │  2 While Not KeyHit(1)        │ Graphics width,      │
│ ▾ Demos       │  3   Cls : Oval x,y,20,20     │   height[,depth,mode]│
│    island     │  4   Fli▌ ┌ Flip [vwait]    ┐ │ Opens the display …  │
│               │           └ FlushKeys       ┘ │ See also: EndGraphics│
├───────────────┴───────────────────────────────┴──────────────────────┤
│ Output │ bounce.bb(12,5): Expected 'Wend'                             │
├──────────────────────────────────────────────────────────────────────┤
│ Ln 4, Col 6 │ Flip [vwait]                               │ Debug │ ♪ │
└──────────────────────────────────────────────────────────────────────┘
```

Three columns with draggable splitters (examples, editor tabs, help) over an output pane and a status line. Each side
pane and the output pane can be hidden and shown from the View entries of the menu and by key (F1 shows help; Esc in
the help pane returns to the editor). No docking or floating panes. The theme follows the system's light or dark
setting. Window size, splitter positions, hidden panes, font size, the sound and debug switches and the recent files
are remembered in `ide.json` in the application data folder; a missing or broken file means defaults, never an error.

### 3. The command catalog

One list built at start from the compiler: `CommandTable.Blitz3D` merged with the built-in `CommandRegistry`, exactly
as `BlitzProgram.Compile` merges them. For each command: its name as declared, return type, parameters (name, type,
default text), whether it is Bolt's own (an extension), and whether it is implemented (a Blitz3D command without an
implementation is listed, marked "not implemented yet"). A category comes from the implementing class
(`StringCommands` gives "String"; a fixed table in the core maps class names to category titles), "Not implemented"
for the rest. The Blitz keywords come from `Lexical.Keywords`.

A signature is always written by one function, in the manual's form: `Graphics width,height[,depth,mode]`,
`name# = Sin#(angle#)` style markers `#` and `$` for float and string, optional parameters in `[ ]` with their
defaults shown where the table has them. A command that returns a value is shown with parentheses, as it must be
called in an expression.

### 4. The source scanner

A tolerant scanner of our own in the core (not the Sprache grammar, which stops at the first error and is too slow
per keystroke). Line by line it yields tokens: comment (`;` to the line end), string, number (decimal, `$hex`,
`%binary`, float), keyword, identifier with its optional type tag, operator, label (`.name` at a statement start). It
never throws, whatever the text. It follows the rules of `Parsing/Lexical.cs` for what a word, a string and a comment
are.

On top of it, an outline of what the program declares: functions (name, return tag, parameter list as written),
types and their fields, globals, constants, `Dim` arrays, labels, and inside a function its parameters and locals.
`Include "file"` statements are followed (found as `ProgramLoader` finds them: the main file's folder, then the
including file's), with open tabs' text taking the place of the file on disk. **The main file of a tab (my call):** the tab's own file, unless another program includes it. An open tab that
includes it (directly or through other includes) is its main file; failing that, a `.bb` file in the same folder that
includes it (found as `ProgramLoader.IncludedFilesOf` finds includes; the first by name); failing that, itself.
Completion, the outline and the errors of section 6 all use this main file, so `island/world.bb` opened alone is
checked as part of `island.bb` and gets no false error. F5 still runs the active tab's own file, as `bolt run` would.

Highlighting uses the same tokens: keywords, commands (Bolt's own in a second shade), strings, numbers, comments,
and the program's own functions and types.

### 5. Completion and parameter hints

- **When.** After the first letter of a word, automatically, and on Ctrl+Space anywhere. Never inside a string or a
  comment.
- **What.** Keywords, commands, and the outline's names that are in scope (globals, functions, types, and the
  current function's parameters and locals). After `\`: the fields of all types (no type inference in this round).
  After `New`, `Each`, `First`, `Last` and after `.` following a variable name: type names. After `Goto`, `Gosub`,
  `Restore`: labels.
- **Matching.** Case-insensitive prefix first, then names that contain the typed letters as a substring; commands the
  program's own names shadow are not listed twice. Unimplemented commands are listed last, marked.
- **Each entry** shows the name, a kind marker (keyword, command, Bolt command, function, type, variable…) and, in the
  description beside the list, the signature and the first sentence of its help page when one is written.
- **Accepting** (Tab or Enter) inserts the name in its declared case. Nothing else is inserted (no parentheses, no
  parameter placeholders) **(my call)**.
- **Parameter hint.** While the caret is in the arguments of a command or of one of the program's functions, a small
  window above the line shows the signature with the current parameter in bold. Blitz calls come in two shapes and
  both count: `Color 255,0,0` (statement, no parentheses) and `x = Rnd(1,6)`. Commas inside nested parentheses and
  strings do not advance the parameter. The status line shows the same signature. Esc hides the hint until the next
  call.

### 6. Errors as you type

About half a second after the last change, the active tab's program is compiled on a background thread with the tab
texts standing in for files. `BlitzProgram.LoadFromText` cannot do this as it is: its `readInclude` is given only the
path as written, not the including file, so nested includes are not found as `ProgramLoader.Load` finds them, and
positions carry the raw path. The builder adds one internal entry point to `ProgramLoader` (and, if the full compile
is used, to `BlitzProgram`) that loads from a full main file path with a `Func<string, string?>` that reads a full
path (an open tab's text, else the file on disk as Latin-1), using the same candidate rule and the same file names in
positions as `Load`. `Load` itself may be rewritten on top of it only if its tests pass unchanged. Whether the check
stops after binding or compiles fully is the builder's choice, if it reports exactly the same errors. A
`BlitzCompileException` becomes one red underline at its line and column (the word there, or the rest of the line
when there is no word), its text as a tooltip and in the status line, and a mark in the margin. An error in an
included file is shown in that file's tab if open, and in the status line always. A newer change cancels or discards
an older compile's result. Commands in `CommandsMissing` are underlined in a second colour: "not implemented yet".
The compile must never run the program, open a window or touch the sound device.

### 7. Running

- **F5** saves the active tab if modified, then runs it. A tab that has never been saved is written to a scratch
  folder in the user's temp directory and run from there **(my call: no Save As dialog in the way of a first run)**.
  A read-only example runs from where it is.
- **The child process is the IDE's own executable in run mode:** `Bolt.Ide run <file> [options]` calls
  `BoltCli.Run` and exits with its exit code, without starting Avalonia. So there is no second tool to locate, and
  running means exactly what `bolt run` means **(my call)**. Standard output and error are piped back; standard input
  is closed at once, so a `Stop` statement continues instead of waiting at the console debugger's prompt.
- **Options** come from the toolbar: Debug (default) or Release (`--release`), Sound off (`--mute`). `--no-wait`
  is not passed **(my call)**: as in Blitz3D, a program that runs to its end keeps its window with "Program has
  ended" until a key is pressed, so its last picture can be read; the IDE shows it as running until then, and Stop
  closes it. The working
  directory is the program's folder, as with `bolt`.
- **Output pane.** What the program prints, in order; errors in red. A line of the form `file(line,column): text` or
  `file(line): text`, and the `at function (file(line))` lines of a runtime error's stack, are clickable: the file
  opens (or its tab is selected) with the caret on that line. The first error of a run is jumped to automatically.
  The pane is cleared at the start of each run and ends with one line saying how the program ended (ended, compile
  error, runtime error, stopped).
- **One program at a time.** While one runs, Run is disabled and Stop is enabled. **Stop** (Shift+F5) ends the child
  process and its descendants through the process handle the IDE holds. Closing the IDE stops a running program.
- The IDE window stays usable while a program runs.

### 8. Help

**Content** is Markdown under `docs/help/`, copied beside the application at build (`help/`):

```
docs/help/
  index.md                    the start page: tutorials, language, command categories
  language/*.md               keywords and language topics (first version: a short page per topic, see below)
  commands/<Name>.md          one page per command that has written help
  tutorials/<nn>-<name>.md    the tutorials' pages; their programs are in samples/blitz/tutorials/<nn>-<name>.bb
```

- **A command page** holds prose only: what the command does, each parameter, what it returns, things to know, see
  also, and an optional example. Its heading and signature are not written in the file: the viewer puts them above
  the page from the catalog. A command without a file gets a generated page: signature, category, "Bolt's own command"
  or "Blitz3D command", "not implemented yet" where true, and other commands of the category.
- **First version's written pages:** all 53 of Bolt's own commands (rewritten per command from our own text in
  `docs/blitz-differences.md` and the XML comments in `Runtime/Commands/Extensions/`), the index, about ten language
  pages (variables and types, operators, `If`/`Select`, loops, functions, `Type` and objects, arrays, `Data`,
  `Include`, `Goto`/`Gosub`) and the tutorials. Each keyword is mapped to its language page by a small table.
- **The Markdown subset** our renderer draws: headings, paragraphs, bold, italic, inline code, fenced code blocks,
  bulleted and numbered lists, tables, and links. Anything else is shown as plain text. A parser in the core turns a
  page into a small block tree; the view in `Bolt.Ide` turns the tree into Avalonia text controls. Code blocks use the
  editor's highlighting.
- **Links** are relative page paths (`../commands/LightShadows.md`), `command:Name` (the written or generated page of
  a command) and `example:<path>` (opens that program in a tab). A link to anything else (`http:`…) is drawn as plain
  text with its address; it is never opened. In backticks, a word that is a command name becomes a link to it
  automatically.
- **A fenced code block marked `bb run`** gets two buttons: Open in a new tab, and Run.

**Behaviour.**

- **F1** shows the page for the word at the caret: a command's page, a keyword's language page, or, for one of the
  program's own functions or types, a small generated page with its declaration and the file and line it is in (a
  link that goes there). With no word at the caret, the index. Focus stays in the editor, so typing continues.
- **Follow the cursor** (a toggle in the help pane's header, on by default): while the caret is in a command's
  arguments the pane shows that command's page, without stealing focus; it changes only when the command changes.
- **Search box:** filters command names, keywords and page titles as you type (prefix, then substring); Enter opens
  the first; an empty box shows the index.
- **Back and forward** through the pages visited, as buttons and Alt+Left/Alt+Right in the pane.

### 9. Examples, tutorials and demos

The left pane is a tree with three groups, read from `docs/help/examples.md`, a plain list the builder defines
(group, title, path, one line of description):

- **Tutorials:** six original ones written for this project **(my call on the topics)**: 1 a first window and
  `Print`; 2 drawing shapes and colours in a loop; 3 keyboard and mouse; 4 images and sprites; 5 a first 3D scene
  (camera, light, a turning cube); 6 one of Bolt's own effects (shadows on that scene). Each is a help page that
  builds the program step by step, with the finished program in `samples/blitz/tutorials/` (so it is copied with the examples and reaches
  `../media` the same way in the repository and beside the application). They use only media already in
  `samples/blitz/media` or drawn by the program itself. Tutorial programs open read-only, like examples.
- **Examples:** `bounce.bb`, `sprites.bb` and the six samples of Bolt's own commands in `samples/blitz`.
- **Demos:** the island (`samples/blitz/island/island.bb`).

Selecting an entry shows its description (a tutorial's page opens in the help pane); a double click or Enter opens the
program in a tab. Examples and demos open **read-only** from the copy beside the application, with a bar above the
text: "This is a built-in example. [Save a copy to edit]". Run works on them as they are. `samples/blitz` is copied
beside the application at build (`examples/`), media included, so relative paths in the programs keep working.

### 10. The editor itself

Tabs with the file name and a mark when modified; New, Open, Save, Save As, Close, recent files; undo and redo, cut,
copy, paste, select all; find and replace (AvaloniaEdit's own search panel); go to line; line numbers; the current
line highlighted; a monospaced font whose size changes with Ctrl+wheel and Ctrl+Plus/Minus; tabs kept as typed
**(my call: no conversion between tabs and spaces)**; Enter keeps the previous line's indentation. A file changed on
disk while open is not watched in this round. Opening a file that is already open selects its tab. Files given on the
IDE's command line are opened at start. Characters that Latin-1 cannot hold are refused at paste or typing time with
a note in the status line **(my call)**.

Keys: F5 run, Shift+F5 stop, F1 help, Ctrl+Space complete, Ctrl+N/O/S, Ctrl+Shift+S save as, Ctrl+W close tab,
Ctrl+F find, Ctrl+H replace, Ctrl+G go to line, Ctrl+Tab next tab.

### 11. Tests

- **Core, no UI:** the catalog matches the compiler's merged table (same names and parameter counts; every extension
  command is marked); signature text for a fixed list of commands; the scanner on valid programs (every `.bb` under
  `samples/blitz` and the tutorials scans without an "unknown" token), on broken text (unterminated strings, random
  bytes: never throws) and its outline; completion lists at given caret positions (inside a string: none; after `\`:
  fields; shadowing); call context for both call shapes, nested calls and strings with commas; diagnostics equal to
  `BlitzProgram.Load`'s error (text, file, line, column) for a list of broken programs written to a temp folder,
  including an error inside a nested include, and none for every sample and tutorial (include-only files, told apart
  with `ProgramLoader.IncludedFilesOf`, are checked through their main file); the Markdown parser
  per construct; every file under `docs/help/commands` names a command in the catalog, every one of the 53 extension
  commands has a page, every link in every page resolves, every `example:` path exists; every tutorial and example
  program that is not include-only compiles (`bolt check` reports ok and nothing missing); the output parser on real compile and runtime error
  text; the run launcher's argument list for each toolbar state; settings round trip and a broken settings file.
- **Headless UI (Avalonia.Headless.XUnit), no window on screen:** the main window constructs; typing `Gra` offers
  `Graphics`; accepting inserts it; typing `Color ` shows the hint with the first parameter bold and a comma moves it;
  F1 on `Flip` shows the Flip page; a link click navigates and Back returns; the examples tree lists all three groups;
  opening an example gives a read-only tab; a modified tab asks before closing; an error underline appears for a
  broken program and goes when fixed.
- **One run test** that starts a real child process: a program that prints a line and ends, run muted with
  `--no-wait`, asserting the output pane's text and the "ended" line; and Stop on a program that loops, asserting the
  child process is gone. It opens one small program window for a moment; it is skipped when `BOLT_NO_WINDOW_TESTS=1`
  is set **(my call)**.
- The existing test projects still pass unchanged.

### 12. Documents

`README.md` gets a short "The IDE" section (what it is, how to start it: `dotnet run --project tools/Bolt.Ide`);
`docs/ide.md` describes the window, the keys and how help pages and examples are added; `docs/third-party.md` gets
the IDE's packages; `docs/reports/ide.md` reports what was built, what differs from this design and what was not
checked.

## Left to the builder

The class and file layout inside the three projects; how highlighting is fed to AvaloniaEdit (a colourising
transformer over scanner tokens, or a generated highlighting definition); the exact colours; the settings file's
field names; the format of `docs/help/examples.md`; debounce times; whether diagnostics use the full compile or a
bind-only path (same errors either way); the wording of the tutorials and help pages (plain, short sentences, in the
style of `docs/blitz-differences.md`; British spelling as elsewhere in the docs).

## Open after this round

The debugger in the window; written help for Blitz3D's commands, by category; Linux and macOS checks on the `mac`
and `fedora` nodes; whether the IDE should be the documented way to start programs in `README.md`.
