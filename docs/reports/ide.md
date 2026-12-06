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
- **A help page's Run button** writes the code to `help/help-example.bb` in the scratch folder and copies the examples'
  `media` and `sprites` folders beside `help`, so tutorials 4, 5 and 6, which load `../media` and `../sprites`, find
  their files from the page too (changed in the final review).
- **Graphics3D in tutorial pages.** `HelpContentTests` allowed no `Graphics3D` in pages; it now allows it in the two 3D
  tutorial pages.

## Tests

Run with `BOLT_NO_WINDOW_TESTS=1` and `AVALONIA_TELEMETRY_OPTOUT=1` on Windows, after `dotnet build` (0 warnings,
0 errors):

| Project | Passed | Skipped | Failed |
|---|---|---|---|
| `tests/Bolt.Ide.Tests` | 306 | 2 (the two run tests, by `BOLT_NO_WINDOW_TESTS=1`) | 0 |
| `tests/Bolt.Tests` | 2240 | 2 | 0 |
| `tests/Bolt.Audio.Tests` | 217 | 3 (the real sound device) | 0 |
| `tests/Bolt.Blitz.Tests` | 2486 | 18 | 0 |

`Bolt.Blitz.Tests` is unchanged from before this branch (2486 passed, 18 skipped).

Smoke tests: the six tutorial programs were run once each in a short window through `DemoTests` (`Bolt.Blitz.SmokeTests`, filter `DemoTests` and `Tutorial`): six passed, and their pictures were looked at. The rest of `Bolt.Blitz.SmokeTests` and all of `Bolt.SmokeTests` were not run on this branch, to keep windows on the desktop few: the engine (`src/Bolt`) is unchanged, and the one change under `src/Bolt.Blitz` (the loader overload) is covered by `Bolt.Blitz.Tests` (2486 passed, 18 skipped, as before the branch). The two IDE run tests (`RunIntegrationTests`) last ran in the task that wrote them (both passed); later runs skipped them with `BOLT_NO_WINDOW_TESTS=1`.

The two run tests of `Bolt.Ide.Tests` (a program that prints and ends, and Stop on a program that loops) were skipped
in this run, so they were last run by the task that wrote them, not in this final check.

## What was not checked

- **The window was never seen on screen by an agent.** The layout, the colours, the positions of the completion list,
  the hint and the tips, the margin marks, the look of the help pane and the Markdown drawing, the examples tree, and
  how the window behaves when resized are all untested by eye. The headless tests read controls back; they cannot show
  how anything looks.
- **The tutorials were each run once, for a few frames,** in the smoke test above, and one picture of each was looked at (the rover and the orb in tutorial 4; the cube, the ball and their shadows on the floor in tutorial 6). Nobody has played them: moving with the keys and the mouse, the collision in tutorial 4 and the turning in tutorials 5 and 6 were not watched.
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

- Help and examples: links are not reachable by keyboard; the click wiring and Enter in the examples tree are untested; a written command page is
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

## Final review

A review of the whole branch found the items below; one fix round made these changes, each with a headless test that
fails without it (except where said):

- Save As, and Save a copy of an example, onto a file that another tab has open now write nothing and say "<file> is
  open in another tab. Close it or choose another name." Before, the other tab's file was overwritten (and, for the
  copy, the tab dropped with its unsaved edits), or two tabs were left on one file.
- Saving writes `<file>.tmp` beside the file and moves it into place, so a failed write leaves the file as it was; the
  temporary file is deleted on failure. (A failure half-way through a write cannot be made in a test: the tests show
  that a refused or failed write leaves the file and no temporary file.)
- Tests added for behaviour that was right but untested: opening a missing or unreadable file, closing all with several
  modified tabs (a Cancel closes none), Save on a read-only file with a byte order mark.
- Ctrl shortcuts no longer fire with Alt held (AltGr is Ctrl+Alt on Windows).
- Follow the cursor keeps a page the user opened in the history (Back returns to it), replaces only a page it showed
  itself, and does nothing while the search box has text. Its switch is kept in the settings (`FollowCursor`, written
  but never read before).
- A help page's Run runs from `<scratch>/help`, with the examples' `media` and `sprites` copied beside it when missing
  or older; the three tutorial pages no longer say their Run button cannot find the files.
- F5 saves every modified tab of the program it runs, not only the active one (an open include was compiled from disk
  while the check used the tab's text). A failed save runs nothing.
- An error link into the copy of a help page's code opens it read-only.
- Every way of opening a file (File > Open, recent files, the command line, error links) opens a file inside the
  examples folder as a built-in example; nothing can be saved inside that folder.
- A file named on the command line that does not exist is named in the status line; a recent file that no longer
  exists is taken off the list when it fails to open.
- Opening or closing a tab schedules a check, so closing an include that is not the active tab checks the program
  against the disk again.
- Help text: `TextureDistortion` and `TextureFresnel` say exactly which values are refused (non-finite, and NaN for
  `facing`); `arrays.md` says the size rule for one dimension and for several (the code checks the product of each size
  plus one, so `Dim a(-3, -3)` makes four elements); `docs/third-party.md` records that the Inter typeface in
  `Avalonia.Fonts.Inter` is under the SIL Open Font License 1.1, as the embedded font files say.
- The six tutorials run in `Bolt.Blitz.SmokeTests`' `DemoTests` as the samples do (a short window run, muted, the
  real mouse ignored, input injected by the host script). The pictures are saved as `TutorialPictures/<name>.png` in
  that project's output folder and were looked at; all six draw what their pages describe, and none needed a change.

Left as they are: the minor findings listed above (keyboard access to help links, the per-keystroke work of the
outline and the catalog's signatures, the output pane's rebuilds, the scanner's small differences from the compiler's
lexer, the status line and fire-and-forget details, the compile check's duplicated disk reading), and the questions
below for the owner.

## Open for the owner

- **The debugger in the window** (breakpoints, stepping, variables): left out by decision. A program run from the IDE
  has its standard input closed, so a `Stop` statement continues and no debugger prompt appears.
- **Written help for Blitz3D's own 536 commands.** They have generated pages (signature, category, not implemented
  where true). The written pages are separate work, in batches by category.
- Whether the IDE should be the documented way to start programs in the README (it is described, not recommended over
  `bolt`).
- Whether `Avalonia.Fonts.Inter` stays (the design marked it as open to the owner's choice).
- The telemetry decision above.
