# Bolt IDE: the look of the window and the help pages

Date: 2026-12-06. Status: waiting for the owner's approval.

This is the first of four follow-up projects to the IDE (`2026-12-05-bolt-ide-design.md`). The other three each get
their own design later: the full command reference, the app's own examples with OpenGameArt media, and an installer.

## Intent

The IDE works but looks like an unstyled Fluent sample: text buttons, default panes, help pages with sizes written
into the code. The owner wants the window to look good and the help pages to share that look, with the look held in
"some tiny css" that ships with the app. The owner picked the look from two drawn directions and chose both: the dark
one when the system is dark, the light one when it is light.

The drawings are the reference for everything visual here: the Claude design canvas "Bolt IDE: window and help
pages" (https://claude.ai/artifact/JZJWTmwz2THUHQN6RXf4qd, private to the owner), artboards "Window: Turbo (dark)",
"Window: Daylight (light)", "Help page: Turbo" and "Help page: Daylight". Their source files are kept in
`docs/superpowers/specs/2026-12-06-bolt-ide-look/` so a builder can read them without the canvas.

## Goals

1. One style sheet, `docs/help/help.css`, holds the colours, fonts, sizes and spacing of both themes. It is copied
   beside the application with the other help files.
2. The help pane draws every page from that style sheet. No colour, size or spacing of a help page stays in C#.
3. The window (menu, toolbar, panes, tabs, editor, completion list, output, status line) takes its colours from the
   same style sheet, so the window and the pages cannot drift apart.
4. The window matches the drawings: toolbar buttons with icons, a filled Run button, a Debug/Release switch, pane
   headings, the active tab marked with the accent, the styled completion list, and key hints in the status line
   (F1 Help, F5 Run, Shift+F5 Stop, Ctrl+Space Complete).
5. A command's help page matches the drawing as far as today's content allows: a line saying where the page sits
   (category), the title, a "Bolt" or "Same as Blitz3D" mark, the signature in a box, small upper-case section
   headings, code blocks in the editor's colours with the Run button in the block's heading row.
6. The theme follows the system. View › Theme offers System, Light and Dark, and the choice is saved in `ide.json`.
7. Pictures of the window and of one help page before and after, in both themes, are made without opening a window
   on the desktop, and are shown in the report.

## Non-goals

- New help content, the "see also" chips, and the previous/next links at the foot of a page. They belong to the
  command reference project, which decides the page template's data.
- An HTML build of the help pages. `help.css` is written as valid CSS so such a build could link it later.
- Dockable or floating panes, custom themes chosen by the user, a settings window.
- New fonts. The app keeps Inter (already shipped with Avalonia.Fonts.Inter) and the editor's font list.

## Anti-goals

- No new package, no web view, no browser, nothing fetched from the network at build time or run time.
- The app must start and stay readable when `help.css` is missing, unreadable or wrong: it then uses a copy built
  into the application and says so once in the status line.
- No text below a contrast of 4.5 to 1 against its background, in either theme.
- No change to what the editor, help, examples or running do. This project changes how things look, plus the theme
  menu and the status line hints.

## Constraints

- The owner's standing rules hold: nothing sent to outside services, no new NuGet package without approval, tests
  make no sound and open no windows on the desktop beyond the two existing opt-out run tests.
- `Bolt.Ide.Core` stays free of Avalonia.
- Warnings are errors; the existing 306 IDE tests keep passing (tests that pin a hard-coded size or colour are
  changed to read the style sheet's value).

## Approaches

1. **Our own reader for a small CSS subset (chosen).** `help.css` is real CSS, but only a fixed, documented subset
   has meaning. A reader in `Bolt.Ide.Core` turns it into named values. No package; the subset is small enough to
   test fully. It cannot use CSS features outside the subset, which is acceptable because we write the file.
2. **The ExCSS package.** A complete CSS parser (MIT, already in the local package cache). It would parse anything,
   but we would still have to map CSS onto Avalonia controls ourselves, so it saves little and adds a dependency
   that needs approval.
3. **Avalonia styles only (XAML), no CSS.** The simplest for the window, but the owner asked for CSS, and the help
   pages' look would not be a file that an HTML build could reuse.

The owner agreed to approach 1 with the words "we can use some tiny css to style our documentation and follow the
look in the Avalonia app".

## Design

### The style sheet

`docs/help/help.css` has three parts.

**Named values.** `:root { --name: value; }` holds the light theme. `@media (prefers-color-scheme: dark) { :root { … } }`
holds the dark theme; a name not repeated there keeps its light value. The names and their values, from the
drawings:

| Name | Light | Dark | Used for |
|---|---|---|---|
| `--chrome` | `#F1F3F6` | `#161C2E` | menu, toolbar, tab strip, status line |
| `--panel` | `#FAFBFC` | `#1B2440` | examples, help and output panes |
| `--editor` | `#FFFFFF` | `#0F1E5A` | editor background |
| `--code` | `#F3F4F7` | `#0F1E5A` | code blocks and the signature box in help |
| `--popup` | `#FFFFFD` | `#222C4D` | completion list, parameter hint |
| `--line` | `#D5D9E0` | `#2A3350` | borders and separators |
| `--text` | `#1E2430` | `#D7DCEA` | text on chrome and panels |
| `--text-strong` | `#111827` | `#FFFFFE` | titles, selected items |
| `--text-muted` | `#5A6474` | `#9AA6C4` | pane headings, hints, section headings |
| `--editor-text` | `#1E2430` | `#E6EAF7` | plain code |
| `--line-number` | `#6B7480` | `#7F93D1` | line numbers |
| `--current-line` | `#F3F6FC` | `#17297A` | the caret's line |
| `--selected` | `#E3ECFB` | `#2A3A78` | selected row, pressed switch |
| `--accent` | `#1F5FD0` | `#FFC83D` | Run button, active tab mark, caret |
| `--on-accent` | `#FFFFFE` | `#1A1400` | text on the accent |
| `--link` | `#1F5FD0` | `#FFCF5C` | links |
| `--key` | `#B3261E` | `#FF7A6B` | key names in the status line |
| `--syntax-keyword` | `#0033B3` | `#FFFFFF` | |
| `--syntax-command` | `#006E7A` | `#FFD866` | |
| `--syntax-bolt` | `#8A3FB8` | `#F0A6FF` | Bolt's own commands |
| `--syntax-name` | `#795E26` | `#DCDCAA` | the program's own names |
| `--syntax-string` | `#A31515` | `#7FE7E0` | |
| `--syntax-number` | `#098658` | `#B7F0A0` | |
| `--syntax-comment` | `#6A737D` | `#93A5DD` | |
| `--syntax-label` | `#B05A00` | `#FFB86C` | |
| `--error` | `#E01B1B` | `#F44747` | |
| `--not-implemented` | `#D98E04` | `#FFC107` | |
| `--font-text` | `Inter, system-ui, sans-serif` | same | |
| `--font-code` | `Cascadia Mono, Consolas, Menlo, DejaVu Sans Mono, monospace` | same | |

A value that fails the contrast rule against the background it is used on is corrected in the file, and the report
says which.

**Rules for help pages.** Plain rules with one simple selector each, for the parts a page is drawn from:
`body`, `h1`, `h2`, `h3`, `p`, `a`, `code`, `pre`, `li`, `table`, `th`, `td`, and the classes `.crumbs`, `.mark`,
`.signature`, `.run`. The properties with meaning are `color`, `background`, `border-color`, `border-radius`,
`font-family`, `font-size`, `font-weight`, `line-height`, `letter-spacing`, `text-transform` (`uppercase` or
`none`), `padding`, `margin-top` and `gap` (on `body`: the space between blocks). Values are hex colours, `px`
numbers, plain numbers, font lists, keywords of those properties, and `var(--name)`.

**Everything else** is skipped by the reader and listed as a warning with its line number. A test requires the
shipped file to produce no warnings, which keeps the file inside the subset.

The subset and the names are documented in a comment at the top of `help.css` and in `docs/ide.md`.

### Reading it

`Bolt.Ide.Core` gets a reader: text in, a style sheet object out (named values per theme, rules by selector,
warnings). It never throws on bad input. Colours come out as numbers and sizes as doubles, with no Avalonia types.
A copy of `help.css` is embedded in `Bolt.Ide.Core` as the fallback, from the same source file, so the two cannot
differ.

### Styles, not values on controls

The owner's rule, given on reading the plan: "Implement in avalonia as styles, not as parameters for each control.
Use default in style and override/unique in control parameters."

So `help.css` is translated once, at start, into Avalonia theme resources and Avalonia styles. Each help rule
becomes a style selected by a style class (`h2` → `.help-h2`); the window's own defaults are styles in XAML files
under `tools/Bolt.Ide/Look/`. Controls, in XAML and in code, carry style classes. A control sets a look property
itself only when the value is unique to that one control. The help view sets none.

### The window

- The app keeps `FluentTheme`. At start, and whenever the theme changes, the app puts the style sheet's named
  values into the application's resources as brushes, and the window's XAML refers to those resources. `Palette`
  (the editor's colours) is filled from the `--syntax-*`, `--error` and `--not-implemented` values instead of its
  own constants.
- Layout stays as built (examples left, editor centre, help right, output below, all resizable and hideable).
- Toolbar: New, Open, Save with icons and words; Run as the filled accent button showing "F5"; Stop; a two-part
  Debug/Release switch in place of the Release toggle; a Sound on/off button with an icon. Icons are vector shapes
  drawn in XAML, ours, in the simple stroke style of the drawings.
- Examples, Help and Output panes get a small upper-case heading. The examples tree's selected row and the
  description under it follow the drawing.
- Tabs: the active tab has the editor's background and an accent line on top; a modified file keeps its mark.
- Completion list and parameter hint use `--popup`, `--selected` and the code font; Bolt's own commands show a
  small "Bolt" mark at the right.
- Status line: caret position, then the key hints, then the message area when there is a message (the message
  replaces the hints while shown), then Debug/Release and Sound.
- View › Theme: System, Light, Dark. Saved as `theme` in `ide.json`; an unknown value means System.

### The help pane

`MarkdownView` gives each control the style class of its rule and sets no size, colour, margin or font itself. A command's page gets, above the
title, the line "Help › category", and beside the title the mark "Bolt" or "Same as Blitz3D" from the catalog's
origin. Section headings (`h2`) are small, upper-case and muted, as drawn. A runnable code block shows Run and
"Open in a new tab" in a row above the code, at the right. The pane's own bar (back, forward, search, Follow)
follows the drawing.

### Pictures

A small test-side helper draws the main window and the help pane into PNG files with Avalonia's headless platform
and the Skia renderer, at 1280×800, in both themes, showing the tutorial "A first 3D scene" and the page of a
command. "Before" pictures are taken first, from the commit this work starts at, and kept. Pictures go in
`docs/reports/pictures/ide-look/` and the report shows before and after side by side. If the headless Skia renderer
needs a package that is not already a dependency of the app, the builder stops and asks.

### Tests

- Reader: named values in both themes, the fallback to light, `var()`, each property, each kind of bad input giving
  a warning and no exception.
- The shipped `help.css`: no warnings; every name in the table present; every text and background pair used
  together meets 4.5 to 1 in both themes; the embedded copy equals the file.
- Headless UI: after a theme switch the editor background, a syntax colour, a help heading and the Run button have
  the style sheet's values; a broken `help.css` beside the app leaves the window working with the built-in copy;
  the theme choice survives a restart of the settings.
- The existing IDE tests pass.

## Calls made by the designer (not asked of the owner)

- The view menu gets a theme choice; the default is System.
- The Release toggle becomes a Debug/Release switch with the same meaning.
- While a status message shows, it takes the place of the key hints.
- The drawings' source files are committed under `docs/superpowers/specs/2026-12-06-bolt-ide-look/`.
- The pictures are committed (eight PNG files) so the report can show them.

Settled after a reviewer read this document as a builder:

- **How deep the restyle goes.** The surfaces and controls named under "The window" and "The help pane" match the
  drawings. Everything else (menus' drop-downs, scroll bars, dialogs, text boxes, the tree's arrows) stays Fluent,
  but takes its colours from the style sheet: the named values are mapped onto Fluent's own palette for each theme
  (`ColorPaletteResources` or the matching resource keys), so no standard control keeps a stock grey or blue. No
  control template is rewritten unless a named item cannot be reached with styles.
- **Themes and the reader.** The reader returns both sets of values at once; the caller asks for a value by name
  and theme (light or dark). The app decides the theme from `ActualThemeVariant`, so a user's choice of Dark on a
  light system works. `Palette.For` and `Palette` may be kept, changed or removed; tests that pin them are
  rewritten to check the same colours through the style sheet.
- **Where the category line and the mark come from.** `HelpLibrary` already knows a command's origin and category
  and today adds them as text lines ("Bolt's own command / Blitz3D command", "Category: X"). Those lines are
  replaced: the page carries the category and the origin as data, and the view draws the line and the mark. The
  mark reads "Bolt" for Bolt's own commands and "Same as Blitz3D" for the others. A generated page of a command
  that is not implemented keeps saying so. Tests that pin the old lines are rewritten. Whether the page object gets
  new members or new block kinds is the builder's choice.
- **The Debug/Release switch.** The menu items stay as they are and stay in step with the toolbar. `Settings`
  keeps `Release` and `Mute`. The control names tests use may change; the tests change with them.
- **Pictures.** The test project already runs Avalonia headless with Skia, so no package is expected. The helper
  is a test that does nothing unless `BOLT_IDE_PICTURES` names an output folder; it draws to memory and opens no
  window. Pictures are made on request only and committed once. "Before" pictures: the helper is the first thing
  built, on top of the starting commit, before any restyling, and run there. If Inter does not load in the
  headless run the pictures are still taken, and the report says which font they show.
- **A wrong `help.css`.** The app reads `help/help.css` beside the executable only. Missing or unreadable: the
  built-in copy is used. Readable: it is used, each name it lacks comes from the built-in copy, and unknown content
  is skipped. In all three cases with a problem, one status message at start says so ("help.css: 3 problems,
  built-in values used where needed"); it behaves like every other status message.
- **Drawings against this document.** This document wins where they differ; the drawings rule on anything visual
  it does not mention. `--editor` and `--code` differ by one digit in the dark theme only because the drawings were
  made that way; both are `#0F1E5A`. Colours may be corrected for contrast.
- **Run buttons.** One filled accent style for the toolbar's Run and the help block's Run; "Open in a new tab" is
  an ordinary outlined button. The old button row under the code is removed.

## Left to the builder

The reader's class and member names, how resources are named and refreshed, the XAML structure and style classes,
the exact icon shapes, and the helper that draws the pictures.
