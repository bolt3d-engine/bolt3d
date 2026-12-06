# Report: the look of Bolt3D (the IDE)

Date: 2026-12-06. Branch `claude/bolt-ide-b6d852`, from commit `de01df7`. Design:
`docs/superpowers/specs/2026-12-06-bolt-ide-look-design.md`. User guide: `docs/ide.md` ("Theme and look").

The look was built and tested in headless tests. **No agent has seen the window on a real screen.** The pictures below
are drawn off-screen by the headless renderer. Read "What was not checked" before relying on how it looks.

## The name and the icon

The application is called **Bolt3D**: the window title (`prog.bb - Bolt3D`), the name at the left of the menu bar, the
dialogs, the About page, `README.md` and `docs/ide.md`. Bolt3D and Bolt are the same project: Bolt3D is the name of the
application, Bolt the short name the command and the code use. Projects, namespaces, the executable, the `bolt`
command, the settings folder (`%APPDATA%\Bolt`) and the engine's docs keep the name Bolt.

The icon is the letter B with a lightning bolt as its opening, amber (`#FFC83D`) on a rounded navy square (`#0F1E5A`).

- Source: `tools/Bolt.Ide/Assets/bolt3d.svg` (200 x 200). The same shapes are in `Look/Icons.axaml` (`Icon.Bolt3D`), drawn
  at 18 px beside the name in the menu bar; `BrandTests.IconInTheApp_MatchesTheSvg` checks the two agree.
- `bolt3d.png` (256 x 256) and `bolt3d.ico` (16, 24, 32, 48, 64 and 256 px, PNG entries) are drawn from `Icon.Bolt3D` by
  `BrandTests.Icon` with Avalonia's headless Skia renderer (`BOLT_IDE_ICON=<folder>`); the .ico container is written by
  the test itself. No package or tool was added.
- The .ico is the window icon of every window (a setter of the window style in `Look/Controls.axaml`, an
  `AvaloniaResource`) and the Windows executable's icon (`<ApplicationIcon>` in `Bolt.Ide.csproj`).
- At 256 px the icon reads as drawn. **At 16 px the B reads, but the bolt does not:** it is a dark notch of a few pixels
  in the middle of the letter, not a recognisable lightning bolt. Not redesigned, as asked.

## What was built

- **`help.css`** (`docs/help/help.css`, embedded in `Bolt.Ide.Core`, copied beside the application): the colours and
  fonts of the window, and the colours, fonts and sizes of the help pages, in a small subset of CSS, for a light and a
  dark theme. The window's own measures (bar heights, paddings, spacing) are not in it: they live in
  `tools/Bolt.Ide/Look/Controls.axaml`. A reader in `Bolt.Ide.Core` (`StyleSheet`) takes names, rules and properties,
  resolves `var()`, and gives a warning with a line number for anything outside the subset. The built-in copy fills
  what the file lacks, so a missing, unreadable or wrong file never stops the IDE; the status line says so.
- **The look through Avalonia styles.** `Look/AppLook.cs` turns the sheet into theme resources, Fluent's palettes and
  the help styles; `Look/Controls.axaml` gives the controls (toolbar, panes, tabs, completion list, status line,
  menus, dialogs) their style classes. Only the `Look` folder reads a colour or size from the sheet; tests guard the
  XAML and the C# outside it.
- **View > Theme:** System, Light or Dark, applied to the whole window at once and saved in `ide.json`.
- **The editor's syntax colours** come from the `--syntax-*`, `--error` and `--not-implemented` values.
- **The help pages** are drawn from the same sheet: headings, the category line and origin mark, signature box, code
  blocks with a Run button, links, lists and tables.
- **One fix in the build:** on a theme switch the help page was drawn twice; the window's call is removed.

## Fixes after the whole-branch review

- **Sizes are checked.** `font-size` 6-96 px, `line-height` 0.8-4, `padding`, `margin-top`, `gap` 0-200 px,
  `border-radius` 0-999 px, `letter-spacing` -5-20 px, `font-weight` 100-900. A value outside is warned about and the
  built-in value fills in, so `body { font-size: 0px }` no longer makes a page invisible. (Avalonia itself rejects a
  font size of 0 or less given through a binding and keeps 12; a negative size set directly by a style throws at
  layout.)
- **Names keep their kind.** A name the built-in sheet has must hold a value of the same kind: `--chrome: red`,
  `--text: 12px` and `--font-code: #fff` are warned about and the built-in value is used. `AppLook` also gives each
  resource the kind of the built-in value, so `Look.chrome` is always a brush.
- **"cannot be read"**: a `help.css` that exists but cannot be read now says so; "not found" is for a missing file.
- **Selection colours.** Fluent drew selected rows and selected text in its accent, amber in the dark theme, under light
  text (about 2.5 to 1). Now a selected row of any list (help search, output, completion), text selected in a text box
  and in the editor take `--selected` under `--text-strong`. In the editor the syntax colours give way to
  `--text-strong` on a selection: `--syntax-number`, `--syntax-comment`, `--syntax-label` and `--error` (light) and
  `--syntax-comment` and `--error` (dark) are below 4.5 on `--selected`. An error line in the output on the selected row
  is also drawn in `--text-strong` (`--error` on `--selected` is 3.8 in the dark theme).
- **Style blocks merged.** `Controls.axaml` had two or three blocks for the window, the pane border, the example bar, the
  close button of a tab, the text view, the output list and the parameter hint, and a dead tab block. Each is one block
  now, with the values that won before.
- **No look values in C# outside `Look/`.** The dialogs' spacing and widths are styles (`dialog`, `dialogBody`,
  `dialogText`, `dialogButtons`); the list marker's column is `Auto` with a minimum width in a style. A test lists the
  few lines allowed (syntax colouring, the bold parameter of a hint, the user's text size).
- **The first item of a list** sat 4 px lower than a paragraph would under a heading (the page's gap plus `li`'s
  `margin-top`). The first block of a container now takes no `margin-top`.
- **Dead code removed:** `HelpPane.Redraw` and the editor loop in `MainWindow.ApplyTheme` (the editors draw themselves
  again on a theme switch; a test checks a syntax colour after the switch).
- **More pinned by tests:** the contrast pairs left out before (links on the chrome, the Bolt syntax colour on the popup
  and the selection, muted text on the popup and the current line, "F5" at 85% on the Run button), and the colours of
  template parts (the active tab's top line, the chosen Debug/Release part, the chosen example, the completion list's
  outline).

## Before and after

Drawn at 1280 x 800 (window) and 900 x 1000 (help page) by `PictureTests` (`BOLT_IDE_PICTURES=<folder>`). The "after"
pictures are from the end of the review fixes, with the name and the icon.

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

No value of `help.css` changed in the review fixes; the selection colours above changed which values are used, not
the values. The "F5" on the Run button is drawn at 85% opacity for the same reason (4.5 or more in both themes, now
tested). `HelpCssTests` keeps every text pair the window and the help pages use at 4.5 or more in both themes.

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
- The menu bar shows the icon and "Bolt3D" where the drawings have "Bolt".

## Left as is

Known, and left on purpose:

- `PlainText` (the help view's text, for tests and search) has `h2` headings in capitals, as drawn.
- A theme switch may move the help page's scroll position (the page is drawn again).
- Only 2 of about 20 mappings onto Fluent's palette are tested.
- `services.Look` and `AppLook.Current` are two paths to the same object.
- `AppLook.Apply` a second time does not refresh brushes Fluent has already built (its doc comment says so); the app
  calls it once.
- The shadow colour `#50000000` of the completion list and the parameter hint, and the font of the completion mark, are
  not from `help.css`.
- Commit trailers on this branch name different models.
- The picture test leaves its windows open (headless; they end with the test session).
- A 3 MB malformed `help.css` keeps one warning per bad statement in memory.

## What was not checked

- **The window on a real screen.** All pictures are off-screen renders. Font smoothing, the system's own light or dark
  setting, window chrome, the taskbar and title-bar icon, the executable's icon in Explorer, and high-DPI scaling are
  not seen.
- **A selected row under the pointer, and an unfocused list.** The selected-row style covers every state of a selected
  row; the test reads a selected row without a pointer over it.
- **Linux and macOS.** Only Windows was built and tested here.
- **The full smoke projects** (`Bolt.Blitz.SmokeTests`, `Bolt.SmokeTests`) and `Bolt.Blitz.Tests`: not run in the review
  fixes; the engine is unchanged.
- The completion list and parameter hint, which need a popup, are tested by reading controls back, not by a picture.

## Tests

Run with `BOLT_NO_WINDOW_TESTS=1` and `AVALONIA_TELEMETRY_OPTOUT=1` on Windows, after `dotnet build` (0 warnings,
0 errors):

| Project | Passed | Skipped | Failed |
|---|---|---|---|
| `tests/Bolt.Ide.Tests` | 502 | 2 (the two run tests, by `BOLT_NO_WINDOW_TESTS=1`) | 0 |
| `tests/Bolt.Blitz.Tests` (before the review fixes) | 2493 | 18 | 0 |

`Bolt.Ide.Tests` had 306 passed at the start of this work and 444 before the review fixes.

## Concerns for the owner

- The bolt of the icon does not read at 16 px (above).
- The look was never seen on a real screen.
