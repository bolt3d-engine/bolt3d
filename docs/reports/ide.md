# Report: the Bolt IDE

Date: 2026-12-05. Branch `claude/bolt-ide-b6d852`, built from `main` at `f297211`. Design:
`docs/superpowers/specs/2026-12-05-bolt-ide-design.md`. User guide: `docs/ide.md`.

The IDE was built and tested in headless and unit tests. **No agent has seen it on screen.** Read "What was not
checked" before relying on how it looks.

## What was built, by design section

| Design section | Built |
|---|---|
| 1. Projects | `tools/Bolt.Ide.Core` (no Avalonia), `tools/Bolt.Ide` (Avalonia, `WinExe`), `tests/Bolt.Ide.Tests`, all in `Bolt.sln`. `Bolt.Blitz` has `InternalsVisibleTo` lines for the core and the tests. |
| 2. The window | Menus, toolbar, examples pane, editor tabs, help pane, output pane, status line, splitters, panes hidden and shown from View, system light or dark theme, settings in `ide.json`. |
| 3. Command catalog | One list from `CommandTable.Blitz3D` merged with the built-in registry, with categories, origin, implemented or not, and one function that writes signatures. |
| 4. Source scanner | A tolerant scanner and an outline (functions, types and fields, globals, constants, arrays, labels, locals), following `Include`, with open tabs standing in for files, and the "main file of a tab" rule. Highlighting uses the same tokens. |
| 5. Completion and hints | Automatic and Ctrl+Space completion by context (fields after `\`, types after `New` and friends, labels after `Goto`), ordering and shadowing as designed, parameter hints for both call shapes, the signature in the status line. |
| 6. Errors as you type | Background compile after a pause, through an additive internal loader in the engine. Underline, tip, status line, margin mark, error in an included file shown in its tab, "not implemented yet" in a second colour. |
| 7. Running | F5 and Shift+F5, a child process that is the IDE's own executable in run mode, output pane with clickable errors, scratch folder for untitled tabs, one program at a time. |
| 8. Help | Written pages for all 53 of Bolt's own commands, ten language pages and the index; generated pages for every other command and for the program's own names; the Markdown subset; link kinds; `bb run` buttons; F1; follow the cursor; search; back and forward. |
| 9. Examples, tutorials, demos | `docs/help/examples.md` read into a tree of three groups; six tutorials with pages and programs in `samples/blitz/tutorials/`; examples and the island open read-only with "Save a copy to edit". |
| 10. The editor | Tabs, Latin-1 files, recent files, undo and redo, find and replace, go to line, font size by key and wheel, indentation kept, files named on the command line opened. |
| 11. Tests | Core, headless window and two run tests; see the counts below. |
| 12. Documents | `docs/ide.md`, the README section, `docs/third-party.md`, `docs/testing.md` and this report. |

## What differs from the design

- **Build telemetry is off.** `Avalonia.BuildServices` (a package the design names) would send usage statistics from
  the build. Since nothing may go to an outside service, both project files that use Avalonia empty
  `UsedAvaloniaProducts`, which makes the package skip its target. `BuildTelemetryTests` guards it. The package's own
  switch, `AVALONIA_TELEMETRY_OPTOUT=1`, is not needed. This was the builder's decision during Task 6; the owner should
  know about it.
- **`Diagnostics` is called `CompileCheck`.** The engine has a `Bolt.Diagnostics` type that hides a core type of the
  same name from every `Bolt.*` namespace.
- **The help pane's `RunRequested` takes only the code**, not a second, unused flag.
- **An example link written as a plain relative `.bb` path** (as `examples.md` lists them) opens as an example, as well
  as `example:` links.
- **Wrong-case main file.** The new loader first checks the exact path, as `ProgramLoader.Load` does, so no existing
  path in the engine changed behaviour (a reviewer found that the first version did).
- **Stop in the window** is covered by one run test only (`Stop_EndsLoopingProgram`); a finer test of a stop while a
  save or write is pending found no stock program that blocks without opening a window.
- **Tutorial 4 to 6 and the page's Run button.** The button on a help page writes the code to a scratch folder and runs
  it there, so tutorials 4, 5 and 6, which load `../media` and `../sprites`, cannot find their files from it. The pages
  say so and link to the finished program, which runs from the examples pane.
- **Graphics3D in tutorial pages.** `HelpContentTests` allowed no `Graphics3D` in pages; it now allows it in the two 3D
  tutorial pages.

## Tests

Run with `BOLT_NO_WINDOW_TESTS=1` and `AVALONIA_TELEMETRY_OPTOUT=1` on Windows, after `dotnet build` (0 warnings,
0 errors):

| Project | Passed | Skipped | Failed |
|---|---|---|---|
| `tests/Bolt.Ide.Tests` | 283 | 2 (the two run tests, by `BOLT_NO_WINDOW_TESTS=1`) | 0 |
| `tests/Bolt.Tests` | 2240 | 2 | 0 |
| `tests/Bolt.Audio.Tests` | 217 | 3 (the real sound device) | 0 |
| `tests/Bolt.Blitz.Tests` | 2486 | 18 | 0 |

`Bolt.Blitz.Tests` is unchanged from before this branch (2486 passed, 18 skipped).

Smoke tests: (to be filled in by the controller)

The two run tests of `Bolt.Ide.Tests` (a program that prints and ends, and Stop on a program that loops) were skipped
in this run, so they were last run by the task that wrote them, not in this final check.

## What was not checked

- **The window was never seen on screen by an agent.** The layout, the colours, the positions of the completion list,
  the hint and the tips, the margin marks, the look of the help pane and the Markdown drawing, the examples tree, and
  how the window behaves when resized are all untested by eye. The headless tests read controls back; they cannot show
  how anything looks.
- **The tutorials were compiled but not seen running** (unless the controller has added a run to this report). Camera
  positions, light directions, the place of the shadows in tutorial 6, and the picture of every tutorial were
  reasoned from the commands, not observed.
- **Linux and macOS were not run.** The IDE has no Windows-only calls by design, but nothing was tried there.
- **Tests that do not run on Windows:** the wrong-case main file test, and the POSIX path tests of the help and output
  parsing code. They are in the project and run only off Windows.
- **Real input.** Mouse clicks, drag of the splitters, Ctrl+wheel and the file pickers (Open, Save As) were not driven
  by a person or by the real pointer; the headless tests call the same code paths.
- **A save while the disk is full or the file is locked** was tested only through a read-only file, and that test fails
  as root on Linux and macOS.
- **Sound.** Every test run passes `--mute`; the sound switch was never heard.

### Minor findings left open

These came out of the task reviews and were left, mostly because they are small. The last group is of more weight.

- Help and examples: following the cursor clears a typed search and replaces the page at the history cursor; links are
  not reachable by keyboard; the click wiring and Enter in the examples tree are untested; a written command page is
  parsed again on each request; `page.md#anchor` links do not resolve; the page id keeps the caller's case.
- Completion and scanner: the whole catalog's signature text is built on each keystroke; a label definition `.st|`
  offers commands; `IsWordChar` is written twice; `a$ff` and `n%1` are treated slightly differently from the compiler's
  lexer; form feed, vertical tab and no-break space count as blanks; the outline re-reads unopened includes from disk on
  each change; a hint dismissed with Esc stays dismissed for the same call; `End<tab>Function` is not closed in the
  outline.
- Compile check: it duplicates `ProgramLoader.ReadDisk`; it does not check for cancel between loading and compiling;
  catching `FileNotFoundException` is wider than the main file; no test for the "Internal compiler error" mapping.
- Output pane: it rebuilds on each batch of lines once past its limit (a flood of output is slow); a theme change
  rebuilds it and loses the scroll position; the pane always scrolls to the end.
- Status and tasks: the status message is never cleared; fire-and-forget tasks drop exceptions; the status text is
  restored by string comparison.
- **Text could be lost** (against the design's "an editor that loses text"), left for a final fix round that has not
  happened: Save a copy of an example onto a path that another tab holds drops that tab even with unsaved edits; Save As
  onto a path another tab holds gives two tabs on one file; Ctrl shortcuts also fire on AltGr (Ctrl+Alt); saving
  truncates the file in place instead of writing a temporary file and replacing it.

## Open for the owner

- **The debugger in the window** (breakpoints, stepping, variables): left out by decision. A program run from the IDE
  has its standard input closed, so a `Stop` statement continues and no debugger prompt appears.
- **Written help for Blitz3D's own 536 commands.** They have generated pages (signature, category, not implemented
  where true). The written pages are separate work, in batches by category.
- **Should a tutorial page's Run button run the tutorial's own file in place?** Today it runs a copy in a scratch folder,
  so tutorials 4 to 6 cannot find their media from it.
- Whether the IDE should be the documented way to start programs in the README (it is described, not recommended over
  `bolt`).
- Whether `Avalonia.Fonts.Inter` stays (the design marked it as open to the owner's choice).
- The telemetry decision above.
