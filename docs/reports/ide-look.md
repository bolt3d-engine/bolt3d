# Report: the look of the Bolt IDE

Date: 2026-12-06. Branch `claude/bolt-ide-b6d852`, from commit `de01df7`. Design:
`docs/superpowers/specs/2026-12-06-bolt-ide-look-design.md`. User guide: `docs/ide.md` ("Theme and look").

The look was built and tested in headless tests. **No agent has seen the window on a real screen.** The pictures below
are drawn off-screen by the headless renderer. Read "What was not checked" before relying on how it looks.

## What was built

- **`help.css`** (`docs/help/help.css`, embedded in `Bolt.Ide.Core`, copied beside the application): the colours, fonts
  and sizes of the window and of the help pages, in a small subset of CSS, for a light and a dark theme. A reader in
  `Bolt.Ide.Core` (`StyleSheet`) takes names, rules and properties, resolves `var()`, and gives a warning with a line
  number for anything outside the subset. The built-in copy fills what the file lacks, so a missing or wrong file
  never stops the IDE; the status line says so.
- **The look through Avalonia styles.** `Look/AppLook.cs` turns the sheet into theme resources, Fluent's palettes and
  the help styles; `Look/Controls.axaml` gives the controls (toolbar, panes, tabs, completion list, status line,
  menus) their style classes. Only the `Look` folder reads a colour or size from the sheet.
- **View > Theme:** System, Light or Dark, applied to the whole window at once and saved in `ide.json`.
- **The editor's syntax colours** come from the `--syntax-*`, `--error` and `--not-implemented` values.
- **The help pages** are drawn from the same sheet: headings, the category line and origin mark, signature box, code
  blocks with a Run button, links, lists and tables.
- **One fix in this task:** on a theme switch the help page was drawn twice, because the main window asked the help pane
  to draw again and the Markdown view now draws itself again when its theme changes. The window's call is removed
  (`MainWindow.ApplyTheme`); the editors are still redrawn there.

## Before and after

Drawn at 1280 x 800 (window) and 900 x 1000 (help page) by `PictureTests` (`BOLT_IDE_PICTURES=<folder>`).

| | Before | After |
|---|---|---|
| Window, light | ![before](pictures/ide-look/before/window-light.png) | ![after](pictures/ide-look/after/window-light.png) |
| Window, dark | ![before](pictures/ide-look/before/window-dark.png) | ![after](pictures/ide-look/after/window-dark.png) |
| Help page, light | ![before](pictures/ide-look/before/help-light.png) | ![after](pictures/ide-look/after/help-light.png) |
| Help page, dark | ![before](pictures/ide-look/before/help-dark.png) | ![after](pictures/ide-look/after/help-dark.png) |

## Colours changed for contrast

The drawings had some colours below 4.5 to 1 on their background. These values differ from the drawings:

| Name | Theme | Drawing | Now |
|---|---|---|---|
| `--not-implemented` | light | `#D98E04` | `#9A6503` (visibly darker amber; the owner was told) |
| `--error` | light | | `#DF1B1B` |
| `--syntax-comment` | light | | `#68717B` |
| `--syntax-label` | light | | `#AD5900` |
| `--syntax-number` | light | | `#098054` |
| `--error` | dark | | `#F66F6F` |

The "F5" on the Run button is drawn at 85% opacity for the same reason. Contrast checks in
`HelpCssTests` keep the text pairs of both themes at 4.5 or more; a few pairs listed under "Concerns" are not pinned.

## Differences from the drawings, left in

Seen in the pictures or known from the tasks:

- The completion list's "Bolt" mark sits beside the name, and the list is narrower than drawn. The list keeps
  AvaloniaEdit's own template; the design avoids rewriting it. (The completion list is not in the pictures.)
- "F5" on the Run button is at 85% opacity (above).
- A help code block has no "Example" heading on its button row and the Run button has no triangle.
- "See also" entries are underlined links, not chips. Chips and previous/next links are non-goals of the design.
- The dark editor background is `#0F1E5A`, a strong blue, as the design says. It is the biggest change from the plain
  dark editor of before.
- The empty output pane leaves a large blank area above the status line in the window picture. The layout is as it was
  built before this work.
- The examples list is cut off at the bottom of the picture (the Demos group is below the fold); it scrolls.
- Light "--not-implemented" differs in colour (above).
- The first `#` heading of a written page is no longer repeated under the title; the page title was shown twice.

Nothing in the four pictures breaks a line of the spec, so no product code was changed for the pictures.

## What was not checked

- **The window on a real screen.** All pictures are off-screen renders. Font smoothing, the system's own light or dark
  setting, window chrome and high-DPI scaling are not seen.
- **Linux and macOS.** Only Windows was built and tested here.
- **The full smoke projects** (`Bolt.Blitz.SmokeTests`, `Bolt.SmokeTests`): not run; the engine is unchanged.
- The completion list and parameter hint, which need a popup, are tested by reading controls back, not by a picture.

## Tests

Run with `BOLT_NO_WINDOW_TESTS=1` and `AVALONIA_TELEMETRY_OPTOUT=1` on Windows, after `dotnet build` (0 warnings,
0 errors):

| Project | Passed | Skipped | Failed |
|---|---|---|---|
| `tests/Bolt.Ide.Tests` | 444 | 2 (the two run tests, by `BOLT_NO_WINDOW_TESTS=1`) | 0 |
| `tests/Bolt.Blitz.Tests` | 2493 | 18 | 0 |

`Bolt.Ide.Tests` had 306 passed at the start of this work. `Bolt.Blitz.Tests` is 2493 passed, where the first IDE
report (`docs/reports/ide.md`) says 2486; the 7 extra tests are not from this work (nothing under `src/` or in that
project changed here), and the difference was not looked into.

## Concerns for the owner

- A few contrast pairs are not pinned by a test: links on the chrome colour, the Bolt syntax colour on the popup and
  the selected row, muted text on the popup and the current line, and the Run button's "F5".
- Tests do not assert the syntax colours or the help redraw after a theme switch, and only a few of Fluent's brush
  mappings are tested.
- `Controls.axaml` repeats a few style blocks (the window, the pane border, the parameter hint).
- A value such as `--chrome: red` (a colour name, not hex) is not warned about.
