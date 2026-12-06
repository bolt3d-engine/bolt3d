# Bolt IDE Look Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Give the IDE window and its help pages the dark ("Turbo") and light ("Daylight") looks of the drawings, with every colour, font, size and spacing held in one shipped `help.css`.

**Architecture:** A UI-free reader in `Bolt.Ide.Core` turns a small CSS subset into named values per theme and rules per selector. The Avalonia app puts those values into theme resource dictionaries, restyles the window against them, and `MarkdownView` draws help pages from the rules. A built-in copy of the style sheet backs a missing or wrong file.

**Tech Stack:** C#, .NET 10, Avalonia 11.3.23 (Fluent theme), AvaloniaEdit 11.4.1, xUnit 2.9.3, Avalonia.Headless.XUnit. No new packages.

**Spec:** `docs/superpowers/specs/2026-12-06-bolt-ide-look-design.md`. Drawings: `docs/superpowers/specs/2026-12-06-bolt-ide-look/*.dc.html` (plain HTML with inline styles; read them for sizes, radii, paddings and layout).

## Global Constraints

- No new NuGet package, no web view, no browser, nothing fetched from the network. If something seems to need a package, stop and ask.
- `Bolt.Ide.Core` has no Avalonia reference.
- `TreatWarningsAsErrors` is on. `using` directives go after the `namespace Bolt.Ide…;` line (the engine's `Bolt.Window`, `Bolt.Key`, `Bolt.Color` win otherwise).
- Run tests with `BOLT_NO_WINDOW_TESTS=1` and `AVALONIA_TELEMETRY_OPTOUT=1` set: `dotnet test tests/Bolt.Ide.Tests`. Baseline before this plan: 306 passed, 2 skipped. Tests open no window on the desktop and make no sound.
- No text below a contrast of 4.5 to 1 against the background it is drawn on, in either theme.
- The app starts and stays readable with `help.css` missing, unreadable or wrong.
- Behaviour of editing, help, examples and running does not change. New behaviour is only: View › Theme, the status line's key hints, and the start-up message about `help.css`.
- Never touch `Original/`, `External/`, `My Code/`, `.superpowers/`; never push; never merge into `main`. Never kill or count processes by name.
- Commits end with `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>`.
- The spec wins over the drawings where they differ.
- **Styles, not values on controls (the owner's rule).** The look is applied through Avalonia styles: a default lives in a `Style` (selected by control type or style class), and a control carries a property value itself only when that value is unique to that one control. `help.css` is translated once into Avalonia resources and `Style` objects; no code or XAML outside `tools/Bolt.Ide/Look/` reads a colour, size or spacing from the style sheet or sets one for the look. Controls get style classes.

## Review Focus

1. `help.css` saved with CRLF line ends, a UTF-8 byte order mark, or a `/* comment with { braces } */`: it reads the same as the clean file. (Task 2)
2. Colours written `#abc` or in lower case: accepted and equal to their six-digit upper-case form. (Task 2)
3. `var(--missing)` or `--a: var(--b); --b: var(--a)`: a warning, the built-in value, no hang and no exception. (Task 2)
4. The theme is switched while a help page and a document are showing: the page, the editor and its syntax colours redraw in the new theme without reopening anything. (Tasks 3 and 5)
5. A 480-pixel-wide window (the minimum) with the largest text size: the caret position and Debug/Release stay visible; the key hints are what gets cut. (Task 4)

## File Structure

| File | Responsibility |
|---|---|
| `docs/help/help.css` (new) | The look: named values for both themes, rules for help pages. |
| `tools/Bolt.Ide.Core/Look/StyleSheet.cs` (new) | Reader and the style sheet object. |
| `tools/Bolt.Ide.Core/Look/StyleTypes.cs` (new) | `LookTheme`, `Rgb`, `Box`, `StyleRule`, `StyleWarning`, `Contrast`. |
| `tools/Bolt.Ide.Core/Bolt.Ide.Core.csproj` | Embeds `docs/help/help.css` as resource `help.css`. |
| `tools/Bolt.Ide.Core/Settings.cs` | `Theme` setting. |
| `tools/Bolt.Ide.Core/Help/HelpPage.cs`, `HelpLibrary.cs` | A page carries its category and origin as data. |
| `tools/Bolt.Ide/Look/AppLook.cs` (new) | Style sheet → Avalonia brushes and resources; theme choice. |
| `tools/Bolt.Ide/Look/Icons.axaml` (new) | The toolbar's vector icons. |
| `tools/Bolt.Ide/Look/Controls.axaml` (new) | Styles for toolbar buttons, switch, pane headings, tabs, popups, status line. |
| `tools/Bolt.Ide/App.axaml(.cs)`, `MainWindow.axaml(.cs)`, `Help/*`, `Editing/Palette.cs`, `Editing/CompletionController.cs`, `Editing/ParameterHint.cs`, `Running/OutputPane.axaml(.cs)`, `Documents/DocumentTab.cs`, `IdeServices.cs` | Use the look. |
| `tests/Bolt.Ide.Tests/Core/StyleSheetTests.cs`, `HelpCssTests.cs` (new) | Reader and shipped file. |
| `tests/Bolt.Ide.Tests/Ui/LookTests.cs`, `PictureTests.cs` (new) | Look in the window; picture helper. |
| `docs/reports/ide-look.md`, `docs/reports/pictures/ide-look/` (new), `docs/ide.md` | Report, pictures, user guide. |

---

### Task 1: Picture helper and the "before" pictures

**Files:**
- Create: `tests/Bolt.Ide.Tests/Ui/PictureTests.cs`
- Create: `docs/reports/pictures/ide-look/before/{window-light,window-dark,help-light,help-dark}.png`

**Interfaces:**
- Produces: test `PictureTests.Pictures` and the static helper `PictureTests.Save(Avalonia.Controls.TopLevel window, string file)` (captures the last rendered frame with the headless API and writes a PNG).

- [ ] **Step 1: Write `PictureTests.Pictures`** as an `[AvaloniaFact]` that returns at once unless the environment variable `BOLT_IDE_PICTURES` names a folder. Otherwise, for each of `ThemeVariant.Light` and `ThemeVariant.Dark` (set `Application.Current.RequestedThemeVariant`): show a 1280×800 `MainWindow` over services whose help and examples come from the repository (`docs/help`, `samples/blitz`; find the repository root by walking up from `AppContext.BaseDirectory` to the folder holding `Bolt.sln` or `.git`), open `samples/blitz/tutorials/05-first-3d.bb`, put the caret on a line with `CreateCamera`, show the help page `command:LightShadows`, pump, and save `window-<theme>.png`. Then show a 900×1000 window whose content is only a `HelpPane` on `command:CreateGlow` and save `help-<theme>.png`. Use `window.CaptureRenderedFrame()` from `Avalonia.Headless`.
- [ ] **Step 2: Run it** with `BOLT_IDE_PICTURES` set to a scratch folder: `dotnet test tests/Bolt.Ide.Tests --filter FullyQualifiedName~PictureTests`. Expected: 1 passed, four PNG files of the stated sizes. Look at each picture: text must be readable (not boxes). If Inter did not load, note which font shows.
- [ ] **Step 3: Copy the four files** to `docs/reports/pictures/ide-look/before/`.
- [ ] **Step 4: Run the whole IDE test project** without `BOLT_IDE_PICTURES`. Expected: 307 passed, 2 skipped.
- [ ] **Step 5: Commit** `IDE look: picture helper and the pictures before the restyle`.

### Task 2: The style sheet and its reader

**Files:**
- Create: `docs/help/help.css`, `tools/Bolt.Ide.Core/Look/StyleSheet.cs`, `tools/Bolt.Ide.Core/Look/StyleTypes.cs`
- Modify: `tools/Bolt.Ide.Core/Bolt.Ide.Core.csproj` (`<EmbeddedResource Include="..\..\docs\help\help.css" LogicalName="help.css" />`)
- Test: `tests/Bolt.Ide.Tests/Core/StyleSheetTests.cs`, `tests/Bolt.Ide.Tests/Core/HelpCssTests.cs`

**Interfaces:**
- Produces (namespace `Bolt.Ide.Core`):

```csharp
public enum LookTheme { Light, Dark }
public readonly record struct Rgb(byte R, byte G, byte B);
public readonly record struct Box(double Top, double Right, double Bottom, double Left);
public sealed record StyleWarning(int Line, string Text);
public sealed record StyleRule(Rgb? Color, Rgb? Background, Rgb? BorderColor, double? BorderRadius,
    string? FontFamily, double? FontSize, int? FontWeight, double? LineHeight, double? LetterSpacing,
    bool? Uppercase, Box? Padding, double? MarginTop, double? Gap);
public static class Contrast { public static double Ratio(Rgb a, Rgb b); }   // WCAG 2 relative luminance ratio

public sealed class StyleSheet
{
    public static StyleSheet Parse(string css);               // never throws
    public static string BuiltInText { get; }                 // the embedded help.css
    public static StyleSheet BuiltIn { get; }
    /// File if readable, each missing name or rule property filled from BuiltIn. problem: null when all is well,
    /// else one line: "help.css: not found, built-in values used" / "help.css: N problems, built-in values used where needed".
    public static StyleSheet Load(string? path, out string? problem);
    public IReadOnlyList<StyleWarning> Warnings { get; }
    public IReadOnlyCollection<string> Names { get; }          // "--chrome", …
    public bool Has(string name, LookTheme theme);
    public Rgb Color(string name, LookTheme theme);            // unknown or not a colour: BuiltIn's; still unknown: mid grey #808080
    public string Text(string name, LookTheme theme);          // font lists; unknown: ""
    public StyleRule Rule(string selector, LookTheme theme);   // var() resolved; unknown selector: all nulls
    public StyleSheet WithFallback(StyleSheet fallback);
}
```

- The subset, exactly: comments `/* */`; `:root { --name: value; … }`; `@media (prefers-color-scheme: dark) { :root { … } }`; rules `selector { property: value; … }` where selector is one of `body h1 h2 h3 p a code pre li table th td .crumbs .mark .signature .run` and the properties are those of `StyleRule` (`color background border-color border-radius font-family font-size font-weight line-height letter-spacing text-transform padding margin-top gap`). Values: `#RGB`/`#RRGGBB` in any case, `Npx`, plain numbers (`line-height`, `font-weight`), `uppercase`/`none`, font lists, `padding` with 1, 2 or 4 px values, and `var(--name)`. A rule inside the dark `@media` block overrides the light rule's properties for the dark theme. Anything else is skipped with a `StyleWarning` at its line.

- [ ] **Step 1: Write `StyleSheetTests`** (all fail first). One test per line:
  - `NamedValues_LightAndDark`: `:root{--a:#112233} @media (prefers-color-scheme: dark){:root{--a:#445566}}` → `Color("--a", Light) == new Rgb(0x11,0x22,0x33)`, Dark `== new Rgb(0x44,0x55,0x66)`.
  - `Dark_FallsBackToLight` for a name only in `:root`.
  - `Rule_ReadsEveryProperty`: an `h2` rule setting all thirteen properties; assert each member (`padding: 4px 8px` → `new Box(4,8,4,8)`; `text-transform: uppercase` → `Uppercase == true`; `font-family: var(--f)`).
  - `Rule_DarkOverride`.
  - `Var_ResolvesAcrossNames`, `Var_Missing_WarnsAndUsesBuiltIn`, `Var_Cycle_WarnsAndReturns` (Review Focus 3).
  - `ShortAndLowerCaseHex` (`#abc` equals `#AABBCC`) (Review Focus 2).
  - `CrlfBomAndBracesInComments_ReadTheSame` (Review Focus 1): the clean text and the mangled text give equal `Color`/`Rule` results and no warnings.
  - `[Theory] BadInput_WarnsNeverThrows` over: unknown selector `div`, unknown property `float: left`, `color: red`, `font-size: 2em`, unclosed `{`, `@import url(x)`, `h1, h2 { }`, empty text, 1 MB of `{`. Each: no exception; a warning where there is content.
  - `Load_MissingFile`, `Load_PartialFile_FilledFromBuiltIn` (file with only `:root{--chrome:#000000}` → `Color("--chrome")` is black, `Color("--accent")` equals BuiltIn's, `problem` null), `Load_FileWithWarnings_SaysHowMany`.
  - `Contrast_Ratio`: black on white is 21 (±0.01); `#777777` on white is 4.48 (±0.01).
- [ ] **Step 2: Run** `dotnet test tests/Bolt.Ide.Tests --filter FullyQualifiedName~StyleSheetTests`. Expected: compile failure (types missing).
- [ ] **Step 3: Write `StyleTypes.cs` and `StyleSheet.cs`.** A hand-written scanner over the text (track line numbers; strip comments first, keeping line ends). `var()` resolution with a depth limit of 8.
- [ ] **Step 4: Write `docs/help/help.css`.** Top comment documenting the subset. `:root` and the dark block with every name and value of the spec's table (dark `--code` is `#0F1E5A`). Rules, from the help page drawings: `body { color: var(--text); background: var(--panel); font-family: var(--font-text); font-size: 14px; line-height: 1.55; padding: 16px 18px; gap: 12px; }`, `h1 { color: var(--text-strong); font-size: 24px; font-weight: 700; }`, `h2 { color: var(--text-muted); font-size: 12px; font-weight: 600; letter-spacing: 1px; text-transform: uppercase; margin-top: 4px; }`, `h3 { color: var(--text-strong); font-size: 15px; font-weight: 600; }`, `a { color: var(--link); }`, `code { font-family: var(--font-code); color: var(--editor-text); }`, `pre { font-family: var(--font-code); font-size: 13px; line-height: 1.55; color: var(--editor-text); background: var(--code); border-color: var(--line); border-radius: 6px; padding: 9px 12px; }`, `th { color: var(--text-strong); font-weight: 600; }`, `td { padding: 4px 16px 4px 0px; }`, `li { margin-top: 4px; }`, `.crumbs { color: var(--text-muted); font-size: 12px; }`, `.mark { color: var(--text-muted); border-color: var(--line); border-radius: 999px; font-size: 12px; font-weight: 600; padding: 2px 10px; }`, `.signature { font-family: var(--font-code); font-size: 13.5px; color: var(--editor-text); background: var(--code); border-color: var(--line); border-radius: 6px; padding: 9px 12px; }`, `.run { color: var(--on-accent); background: var(--accent); border-radius: 6px; font-weight: 600; padding: 3px 12px; }`.
- [ ] **Step 5: Write `HelpCssTests`:** `ShippedFile_HasNoWarnings`; `ShippedFile_HasEveryName` (the 29 names of the spec's table, both themes); `EmbeddedCopy_EqualsFile` (compare `StyleSheet.BuiltInText` with `docs/help/help.css` from the repository root, line ends normalised); `[Theory] Contrast_AtLeast4_5` over both themes and these pairs (text, background): `--text`/`--chrome`, `--text`/`--panel`, `--text-muted`/`--chrome`, `--text-muted`/`--panel`, `--text-strong`/`--panel`, `--text-strong`/`--selected`, `--text`/`--popup`, `--editor-text`/`--editor`, `--editor-text`/`--code`, `--editor-text`/`--current-line`, `--line-number`/`--editor`, `--on-accent`/`--accent`, `--link`/`--panel`, `--key`/`--chrome`, `--error`/`--panel`, and each `--syntax-*`, `--error`, `--not-implemented` on `--editor`, on `--current-line` and (syntax only) on `--code`.
- [ ] **Step 6: Run both test classes.** Where a contrast pair fails, change that value in `help.css` by the smallest step in lightness that passes, keeping the hue, and list each change in the commit message (the report repeats them). Expected: all pass.
- [ ] **Step 7: Commit** `IDE look: help.css and its reader`.

### Task 3: The app takes its colours from the style sheet; the theme choice

**Files:**
- Create: `tools/Bolt.Ide/Look/AppLook.cs`
- Modify: `tools/Bolt.Ide/App.axaml(.cs)`, `IdeServices.cs`, `MainWindow.axaml(.cs)`, `Editing/Palette.cs`, `Running/OutputPane.axaml.cs`, `Editing/ErrorMarkers.cs`, `Documents/DocumentTab.cs`, `tools/Bolt.Ide.Core/Settings.cs`
- Test: `tests/Bolt.Ide.Tests/Ui/LookTests.cs`, `tests/Bolt.Ide.Tests/Core/SettingsTests.cs`

**Interfaces:**
- Consumes: Task 2's `StyleSheet`, `LookTheme`, `Rgb`.
- Produces (namespace `Bolt.Ide`):

```csharp
public sealed class AppLook
{
    public AppLook(StyleSheet sheet, string? problem = null);
    public static AppLook Current { get; set; }                 // defaults to new AppLook(StyleSheet.BuiltIn)
    public StyleSheet Sheet { get; }
    public string? Problem { get; }                             // Load's message, shown once at start
    public static LookTheme ThemeOf(ThemeVariant? variant);     // Dark → Dark, everything else → Light
    public IBrush Brush(string name, ThemeVariant? variant);    // immutable solid brush, cached
    public FontFamily Font(string name);                        // "--font-text" / "--font-code"
    public void Apply(Application app);                         // theme resources + the generated styles, replacing its earlier ones
    public Styles HelpStyles { get; }                           // one Style per help.css rule, see below
    public static ThemeVariant VariantFor(string setting);      // "Light" → Light, "Dark" → Dark, else Default
}
```

- `Apply` puts, per theme, a brush under the key `Look.<name without -->` for every colour name (`Look.chrome`, `Look.syntax-keyword`, …), and maps the values onto Fluent so standard controls follow: a `ColorPaletteResources` per theme with `Accent = --accent`, `RegionColor = --panel`, `AltHigh = --editor`, `AltMedium`/`AltMediumHigh`/`AltMediumLow`/`AltLow` and `ChromeLow`/`ChromeMedium`/`ChromeMediumLow = --chrome`, `ChromeHigh`/`BaseLow`/`ListLow = --line`, `ListMedium = --selected`, `BaseHigh`/`BaseMediumHigh = --text`, `BaseMedium`/`BaseMediumLow = --text-muted`, `ChromeAltLow = --text`, `ChromeWhite`/`ChromeBlackHigh` left alone, `ErrorText = --error`.
- `Apply` also adds `HelpStyles` to `app.Styles`: for each `help.css` rule one `Style` whose selector is the style class `help-<selector>` (`body` → `.help-body`, `h1` → `.help-h1`, `.crumbs` → `.help-crumbs`, …) on the control kinds a page is drawn with (`TextBlock`, `SelectableTextBlock`, `Border`, `Button`, `StackPanel`), with a setter per property the rule sets and the control kind has (`color` → `Foreground`, `background` → `Background`, `border-color` → `BorderBrush` with a 1px `BorderThickness`, `border-radius` → `CornerRadius`, `font-family`, `font-size`, `font-weight`, `line-height` → `LineHeight` as size × factor, `letter-spacing`, `padding`, `margin-top` → `Margin`, `gap` → `Spacing`). Each rule value is stored per theme in the theme dictionaries under `Look.rule.<selector>.<property>` and the setters refer to it as a dynamic resource, so a theme switch needs no code. `text-transform: uppercase` has no Avalonia property: `AppLook.Uppercase(string selector, ThemeVariant?)` tells the view to upper-case the text it puts in.
- `Settings` gets `public string Theme = "System";`; `Normalised()` turns anything but `Light`/`Dark` into `System`.
- `IdeServices` gets `public AppLook Look { get; init; } = AppLook.Current;`. `IdeServices.CreateDefault()` loads `StyleSheet.Load(Path.Combine(AppContext.BaseDirectory, "help", "help.css"), out var problem)`.
- `Palette` keeps its members and `Palette.For(ThemeVariant?)`, but both sets are built from `AppLook.Current` (`--syntax-keyword` → `Keyword`, `--syntax-command` → `Command`, `--syntax-bolt` → `BoltCommand`, `--syntax-name` → `ProgramName`, `--syntax-string` → `String`, `--syntax-number` → `Number`, `--syntax-comment` → `Comment`, `--syntax-label` → `Label`, `--error` → `Error`, `--not-implemented` → `NotImplemented`).
- `MainWindow`: View menu gets a `Theme` submenu with radio items named `ThemeSystemItem`, `ThemeLightItem`, `ThemeDarkItem`; choosing one sets `Application.Current.RequestedThemeVariant`, saves the setting, and redraws the editors and the help page. At start the saved theme is applied and `Look.Problem`, when not null, goes to `SetStatus`.

- [ ] **Step 1: Write the tests** (fail first):
  - `SettingsTests.Theme_RoundTripsAndUnknownIsSystem`.
  - `LookTests.Resources_FollowTheTheme`: after `AppLook.Current.Apply(Application.Current)`, with the variant Dark the resource `Look.editor` found from a shown window is a brush of `#0F1E5A`; with Light, `#FFFFFF`.
  - `LookTests.Editor_UsesTheSheet`: the active tab's editor background equals `Look.editor`, and `Palette.For(ThemeVariant.Dark).Command` has the colour of `--syntax-command` (dark).
  - `LookTests.ThemeMenu_SwitchesSavesAndRedraws` (Review Focus 4): open a file and a help page, click `ThemeDarkItem`; `window.ActualThemeVariant == Dark`, the settings file says `"Theme": "Dark"`, the editor background is the dark value; a new window over reloaded settings starts dark.
  - `LookTests.HelpStyles_OnePerRule`: `AppLook.Current.HelpStyles` has a style for each of the sixteen selectors; a `TextBlock` with class `help-h1` in a shown window has `FontSize` 24 and the foreground of `--text-strong` for the window's theme, and after switching the theme the other theme's, with nothing set on the control.
  - `LookTests.BrokenFile_StillWorks`: `new AppLook(StyleSheet.Load(pathToFileContaining("}}} nonsense"), out var p), p)` → `p` not null; a window over services with that look shows, its status message equals `p`, and `Brush("--accent", Light)` equals the built-in's.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~LookTests|FullyQualifiedName~SettingsTests"`. Expected: compile failure.
- [ ] **Step 3: Implement** `AppLook`, the `Settings` member, the services wiring, `Palette`, and the menu. In `App.OnFrameworkInitializationCompleted` call `AppLook.Current.Apply(this)` before the window is made; `TestAppBuilder` gets the same through `App`. Create `tools/Bolt.Ide/Look/Controls.axaml` (included from `App.axaml`) and move the window's styles there: `Border.pane` → `Look.panel`, `Border.exampleBar` → `Look.chrome`, `Window` background → `Look.chrome`, and a style for the editor (`TextEditor`: background `Look.editor`, foreground `Look.editor-text`, line numbers `Look.line-number`; the current line colour is set where AvaloniaEdit needs it in code, from the resource). `MainWindow.axaml` keeps no `Window.Styles` block.
- [ ] **Step 4: Run the whole IDE test project.** Fix tests that pinned a colour through `Palette` constants so that they compare with the style sheet's value. Expected: all pass, 2 skipped.
- [ ] **Step 5: Commit** `IDE look: colours from help.css, theme choice in the View menu`.

### Task 4: The window matches the drawings

**Files:**
- Create: `tools/Bolt.Ide/Look/Icons.axaml`, `tools/Bolt.Ide/Look/Controls.axaml`
- Modify: `tools/Bolt.Ide/App.axaml`, `MainWindow.axaml(.cs)`, `Help/ExamplesPane.axaml`, `Help/HelpPane.axaml`, `Running/OutputPane.axaml`, `Editing/CompletionController.cs`, `Editing/ParameterHint.cs`, `Documents/DocumentTab.cs`
- Test: `tests/Bolt.Ide.Tests/Ui/LookTests.cs`, existing `ShellTests.cs`, `RunTests.cs`

**Interfaces:**
- Consumes: `Look.*` resources from Task 3.
- Produces: `MainWindow` members `RunButton`, `StopButton` (kept), `DebugButton`, `ReleaseButton` (two `RadioButton`s in one group, styled as one switch; they replace `ReleaseToggle`), `SoundToggle` (kept; content "Sound on"/"Sound off" with an icon), `KeyHints` (the status line's hints panel), `StatusMessage` (kept). Style classes in `Controls.axaml`: `Button.tool`, `Button.run`, `RadioButton.segment`, `TextBlock.paneHeading`, `TextBlock.key`.

Read `Main.dc.html` and `WindowDaylight.dc.html` for the measures. The ones that must hold: toolbar buttons have a 1px `Look.line` border, radius 6, padding 5×10, an icon of 15px and a word; Run is filled `Look.accent` with `Look.on-accent` text, semibold, showing "Run" and a lighter "F5"; separators are 1px lines 20px tall; pane headings are 11px, semibold, upper-case, `Look.text-muted`, padding 10,12,6,12; the selected tree row is `Look.selected` with radius 5 and `Look.text-strong`; the active tab has `Look.editor` as background, a 2px `Look.accent` line on top, radius 6 at the top; inactive tabs are `Look.text-muted`; the completion list is `Look.popup` with a 1px `Look.line` border, radius 8, a shadow, the code font, the chosen row `Look.selected`; the status line is 26px tall, 12px text, `Look.text-muted`, key names bold in `Look.key`.

- [ ] **Step 1: Write the tests** (fail first) in `LookTests`:
  - `Xaml_OutsideLook_CarriesNoLookValues`: every `.axaml` file under `tools/Bolt.Ide` outside `Look/` contains no `Look.` resource reference, no `#RRGGBB` colour and no `<Style`; and no attribute among `Background`, `Foreground`, `BorderBrush`, `FontSize`, `FontWeight`, `CornerRadius`, `Padding` appears with the same value on more than one element of one file (a repeated value belongs in a style).
  - `Toolbar_HasIconsAndFilledRun`: `RunButton` has the class `run`, its background is `Look.accent`, its text holds "Run" and "F5"; New, Open, Save each contain a `PathIcon` or `Path` and their word.
  - `DebugReleaseSwitch_MatchesMenuAndSettings`: `ReleaseButton.IsChecked = true` → `ReleaseMenuItem.IsChecked`, the status `ModeText` is "Release", the setting is saved; unticking the menu item checks `DebugButton`.
  - `StatusLine_ShowsKeyHints_MessageReplacesThem`: at start `KeyHints.IsVisible` and its text holds `F1 Help`, `F5 Run`, `Shift+F5 Stop`, `Ctrl+Space Complete`; after `SetStatus("x")` the hints are hidden and the message shows; after `SetStatus("")` the hints are back.
  - `NarrowWindow_KeepsPositionAndMode` (Review Focus 5): at width 480 with `FontSize` 40, after layout `CaretPosition` and `ModeText` have bounds inside the window and are not clipped to zero width.
  - `CompletionList_ShowsBoltMark`: type `CreateC` in an editor; the completion row for `CreateColorFilter` shows the text "Bolt"; the row for `CreateCube` does not.
  - `PaneHeadings_Present`: the texts "EXAMPLES", "HELP" (or the pane bar), "OUTPUT" exist as `TextBlock.paneHeading` (the text may be stored in mixed case and drawn upper-case; assert on the class and the words case-insensitively).
- [ ] **Step 2: Run** `--filter FullyQualifiedName~LookTests`. Expected: the new tests fail.
- [ ] **Step 3: Implement.** `Icons.axaml`: `StreamGeometry` resources `Icon.New`, `Icon.Open`, `Icon.Save`, `Icon.Run`, `Icon.Stop`, `Icon.SoundOn`, `Icon.SoundOff`, drawn by us as simple 16×16 stroke shapes like the drawings' SVG paths. `Controls.axaml`: every measure and colour listed above as style setters, selected by control type inside a named parent or by the style classes above; elements in the window's XAML carry classes and layout (grid cells, docking, names, handlers) only. Include both from `App.axaml`. Rework the toolbar, pane hosts (heading above each pane's content), tab style, completion window and parameter hint, and status line in the XAML and code named above. Update `ShellTests`/`RunTests` where they used `ReleaseToggle`.
- [ ] **Step 4: Run the whole IDE test project.** Expected: all pass, 2 skipped.
- [ ] **Step 5: Commit** `IDE look: toolbar, panes, tabs, completion list and status line as drawn`.

### Task 5: Help pages drawn from the style sheet

**Files:**
- Modify: `tools/Bolt.Ide.Core/Help/HelpPage.cs`, `tools/Bolt.Ide.Core/Help/HelpLibrary.cs`, `tools/Bolt.Ide/Help/MarkdownView.cs`, `tools/Bolt.Ide/Help/HelpPane.axaml(.cs)`
- Test: `tests/Bolt.Ide.Tests/Core/HelpLibraryTests.cs`, `tests/Bolt.Ide.Tests/Ui/HelpTests.cs`, `tests/Bolt.Ide.Tests/Ui/LookTests.cs`

**Interfaces:**
- Consumes: `StyleSheet.Rule`, `AppLook`.
- Produces: `public sealed record HelpPage(string Id, string Title, string? Signature, IReadOnlyList<Block> Blocks, string? Category = null, HelpOrigin Origin = HelpOrigin.None);` and `public enum HelpOrigin { None, Blitz3D, Bolt }`. `MarkdownView.Look` (an `AppLook`, default `AppLook.Current`).

- [ ] **Step 1: Change the tests** (fail first):
  - `HelpLibraryTests`: a command page has `Category` equal to the catalog's category and `Origin` `Bolt` for `RenderCamera`, `Blitz3D` for `Cls`; the page's blocks no longer contain the lines "Category: …" or "Bolt's own command" / "Blitz3D command"; a not-implemented command's page still says it is not implemented; non-command pages have `Category == null`, `Origin == None`.
  - `HelpTests`/`LookTests`: for `command:RenderCamera` the view's `PlainText` starts with `Help › <category>` then the title, and contains `Bolt`; for `command:Cls` it contains `Same as Blitz3D`. The title's font size equals `Rule("h1").FontSize` (24); an `h2` is drawn upper-case at 12px in `--text-muted`; the signature sits in a `Border` whose background is `--code`; a `bb run` block has its Run button (class `run`) and "Open in a new tab" in a row above the code and no button row below; a link's colour is `--link`.
  - `LookTests.HelpPage_RedrawsOnThemeSwitch` (Review Focus 4): with a page showing, switch to Dark; the title's foreground becomes dark `--text-strong` without calling `Render` from the test.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~Help|FullyQualifiedName~LookTests"`. Expected: the changed and new tests fail.
- [ ] **Step 3: Implement.** `HelpLibrary` fills `Category` and `Origin` and stops adding the two text lines. `MarkdownView` gives each control it makes the style class of its rule (`help-body` on the page's panel, `help-h1`, `help-h2`, `help-h3`, `help-p`, `help-a`, `help-code`, `help-pre`, `help-li`, `help-th`, `help-td`, `help-crumbs`, `help-mark`, `help-signature`, `help-run`) and sets no font, size, weight, colour, padding, margin, radius or spacing itself; Task 3's generated styles do that. Add to the tests a source check: `MarkdownView.cs` contains none of `FontSize =`, `FontWeight =`, `Foreground =`, `Background`, `Padding =`, `Margin =`, `CornerRadius`, `Spacing =`. Syntax colours inside code blocks stay runs coloured from `Palette`, which follows the theme, so the view re-renders its current page when `ActualThemeVariant` changes. `HelpPane.axaml`: the bar as drawn (28px square back/forward buttons, search box, Follow as a toggle that is `Look.selected` when on).
- [ ] **Step 4: Run the whole IDE test project.** Expected: all pass, 2 skipped.
- [ ] **Step 5: Commit** `IDE look: help pages drawn from help.css, category line and origin mark`.

### Task 6: Pictures after, the guide and the report

**Files:**
- Create: `docs/reports/pictures/ide-look/after/*.png`, `docs/reports/ide-look.md`
- Modify: `docs/ide.md`, `docs/third-party.md` only if something changed there (expected: nothing)

- [ ] **Step 1: Run the picture helper** (Task 1) with `BOLT_IDE_PICTURES` set; copy the four files to `docs/reports/pictures/ide-look/after/`. Look at every picture next to its drawing and its "before"; list what differs from the drawing.
- [ ] **Step 2: Fix** differences that break a line of the spec; leave and list the rest.
- [ ] **Step 3: Write `docs/ide.md` additions:** View › Theme; what `help.css` is, where it lies beside the app, the subset (names table, selectors, properties), and what happens when it is wrong.
- [ ] **Step 4: Write `docs/reports/ide-look.md`:** what was built, the four before/after pairs as images, colours changed for contrast, differences from the drawings left in, what was not checked (the window on a real screen, Linux and macOS), test counts.
- [ ] **Step 5: Run** `dotnet build` (0 warnings, 0 errors) and the whole IDE test project; also `dotnet test tests/Bolt.Blitz.Tests` (expected: the same counts as on the commit this plan starts from).
- [ ] **Step 6: Commit** `IDE look: pictures after, guide and report`.
