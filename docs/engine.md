# The Bolt engine from C#

Bolt is a .NET game engine: easy 2D, and an equally easy 3D world on top, usable directly from C#. The Blitz BASIC
runtime is built on it, but nothing here needs Blitz. The [README](../README.md) introduces the whole project; this page
is the engine's reference, layer by layer. The small programs in `samples/` (`HelloWindow`, `Shapes`, `Sprite`, `Text`,
`Pixels`, `Mesh3D`, `World3D` and `Gui`) show each layer at work: `dotnet run --project samples/Shapes`.

## Hello window

```csharp
using Bolt;

using var window = new Window(1280, 720, "Hello");

while (window.IsOpen)
{
    if (window.Keyboard.WasPressed(Key.Escape)) window.Close();

    using var frame = window.BeginFrame(new Color(100, 149, 237));   // cornflower blue
}
```

Disposing the frame presents it.

## System fonts

`Font.LoadSystem("Arial", 24, bold: true, italic: false)` loads an installed font by family name, or returns null when
the family is not installed. Case and surrounding spaces in the name are ignored. If the family lacks the requested
style (bold italic of a family that only has regular), the nearest style is used, preferring regular.
`SystemFonts.Find` returns the matching file and `SystemFonts.All` lists every installed face; `Font.Load(path, size,
faceIndex)` loads one face of a `.ttc` collection. The font folders are scanned once, on first use, reading only the
font headers (about 40 ms for 600 faces); unreadable files are skipped. It looks in the font folders
of Windows, Linux and macOS.

## Preferences

`Preferences` keeps a game's settings: named text values in one file, read when the store is opened and written when
you call `Save`.

```csharp
using Bolt;

var prefs = Preferences.Open(Path.Combine(AppContext.BaseDirectory, ".prefs"));
var volume = prefs.GetFloat("volume", 0.8f);
prefs.Set("volume", 0.5f);
prefs.Set("player", "Ada");
prefs.SaveIfChanged();
```

- `Preferences.Open(path)` never throws for the file: a missing or unreadable file gives an empty store. It keeps the
  full path (`Path`); a null or empty path throws `ArgumentException`. Give it a full path, as above: a relative one is
  taken from the current directory, which is not always the program's folder. An installed game whose folder is
  read-only should use a save folder instead.
- `Get(key, fallback)` gives the text; `GetInt`, `GetFloat` and `GetBool` give a number or true/false, or the fallback
  when there is no value or it is not one. `GetBool` reads `1`/`true` and `0`/`false` (any case).
- `Set(key, value)` takes text, `int`, `float` (written with a dot whatever the system's language) or `bool` (`1` or
  `0`). Names are case-sensitive and cannot be empty or contain `=` or a line break; values cannot contain a line
  break. Either throws `ArgumentException`. Setting the value a name already has is not a change.
- `Contains`, `Remove`, `Clear` and `Keys` (sorted) do what they say. `IsDirty` is true after a change.
- `Save()` writes the file, making its folder if needed; an empty store deletes the file instead. It returns false when
  the file cannot be written: the values stay, `IsDirty` stays true and `LastError` says why. `SaveIfChanged()` saves
  only when something changed.
- The file has one `key = value` line per value, sorted by key, in UTF-8 without a byte order mark, with `\n` line ends.
  A value keeps spaces at either end and `=` inside. A line that cannot be read is skipped, and the next save leaves it
  out. A save writes a temporary file in the same folder and moves it into place, so a crash never leaves half a file.
- It is not thread-safe.

The Blitz commands `SetPref`, `Pref$` and the others use it, with the file `.prefs` in the program's start folder, or
in the save folder of an exported game ([Blitz differences](blitz-differences.md#saved-settings)).

## GUI

`Bolt.Ui` is an immediate-mode GUI drawn over whatever the game drew: menus, options and tools. There are no handles
and nothing to free. Each frame you call the controls you want; each is laid out where it is called and answers at
once. `samples/Gui` is a small options menu.

```csharp
using Bolt;
using Bolt.Ui;   // the namespace; the class is Gui

using var window = new Window(1280, 720, "Menu");
var gui = new Gui(window) { Theme = Theme.Dark };
var prefs = Preferences.Open(Path.Combine(AppContext.BaseDirectory, ".prefs"));
float volume = prefs.GetFloat("volume", 1f);
bool sound = prefs.GetBool("sound", true);
string name = prefs.Get("player.name", "Player 1");

while (window.IsOpen)
{
    using var frame = window.BeginFrame(Color.Black);
    gui.Begin(frame);
    using (gui.Panel("options", 0, 0, 420, 300, Anchor.Center))
    {
        gui.Label("Options", "title");
        if (gui.CheckBox("Sound", ref sound)) prefs.Set("sound", sound);
        if (gui.Slider("Volume", ref volume, 0, 1)) prefs.Set("volume", volume);
        if (gui.TextField("Name", ref name)) prefs.Set("player.name", name);
        using (gui.Row())
        {
            if (gui.Button("Quit", "danger")) window.Close();
        }
    }
    gui.End();
    if (gui.Back) window.Close();
    prefs.SaveIfChanged();
}
```

- `Begin(frame)` starts the GUI's frame and `End()` draws it, through the frame's 2D batches: a menu of eight controls
  takes a few draw calls. `new Gui(window)` reads that window's input; `Begin(frame, input)` takes a `GuiInput` instead
  (`GuiInput.From(window)`, or one made up in a test). Take one `GuiInput` per window per frame: typed text comes once.
- Sizes and positions are GUI units: pixels of a 720-pixel-high picture. `Scale` is the frame's height over 720 (at
  least 1) times the theme's `scale`, so the GUI grows with the window. `LastRect` is the last control's rectangle in
  GUI units, and `LastFocused` whether that control has the focus (false after a block or a label).
- Blocks are `using` scopes. `Panel(id, x, y, width, height, anchor)` places a rectangle of the screen; the `Anchor`
  says which point x and y measure from (on the right and bottom, inward). Inside it, controls stack as a column.
  `Row()` puts them side by side, `Column()` stacks them, `Grid(columns)` fills equal columns row by row, and
  `Scroll(id, height)` clips its contents and scrolls them with the wheel or the bar (pressed, dragged or tapped). It
  lays its contents out inside its `padding` (`scroll.padding`, 4 in the built-in themes) and draws a box in its
  `ground-color` behind them, with its `radius`, `border` and `border-color`; the built-in ground is the text field's,
  and a clear ground draws nothing. A global `padding` in a theme also pads scroll regions; set `scroll.padding = 0`
  to keep them flush. A control the keys move to is scrolled into sight inside that padding. Text wider than its
  panel is clipped to it.
- Controls take their value by `ref` and return true when it changed: `CheckBox`, `Slider(text, ref value, min, max)`,
  `TextField`. `Button` returns true when pressed. `Label`, `Progress(value)` (0 to 1), `Spinner`, `Image(texture,
  source)` and `AnimImage(texture, frames, fps)` only show. Every control and block takes an optional class for the
  theme, as `"danger"` above.
- Ids: a control's id is its text within its panel (`"options/Volume"`). Text after `##` is part of the id and is not
  shown: `"Play##2"`. Two controls with the same text in one panel are told apart by their order. Panels and scroll
  regions take an id of their own. The GUI keeps state (focus, caret, scroll, press) only per id, and drops the state
  of an id not seen for 120 frames.
- A text field takes the keys when clicked, or on Enter or the pad's A while it has the focus (Space does not give
  them). Held Left, Right, Backspace and Delete repeat after 0.5 s, 30 times a second. Ctrl+A selects all, Ctrl+C,
  Ctrl+X and Ctrl+V copy, cut and paste (Command on macOS), and Enter or Escape give the keys back. A line break in
  the value is kept but shows as a space; a paste keeps only its first line.
- Keys and the gamepad move between controls by default: Tab and Shift+Tab, Up and Down (or the pad's d-pad), Left
  and Right on a slider, Enter, Space or the pad's A to press. `KeysEnabled = false` leaves the keys and the gamepad to
  the game; a text field the player clicked still types. A HUD drawn over gameplay usually sets `KeysEnabled = false`,
  so the player's keys and pad stay the game's. The GUI reads `window.Gamepads[0]`. It never consumes input: the game
  sees the same keys and mouse.
- Only keys and the pad give a button, check box or slider the focus. Clicking one clears the focus, so a HUD button
  clicked once is not pressed again by the player's Space; clicking a text field gives it the focus and the keys.
- A panel shown for the first time (its id not among the last frame's panels) gives its first focusable control the
  focus at `End`, while `KeysEnabled` and `FocusNewPanels` (the default) are true: the first such panel in drawing
  order, and not in a frame where a key moved the focus or `Focus` gave it. `Hidden()` tells the GUI it was not drawn
  for a while: the next frame's panels all count as new, and the old focus is dropped (the Blitz `GuiBegin` calls it
  for a GUI that reappears; the tweaks overlay sets `FocusNewPanels = false`). It does not show the ring, which still
  needs a key. `FocusedId` is the focused control's id (or null); `Focus(id)` gives that control the focus when it is
  next drawn, this frame or the next (an id no control answers by then is dropped), and `Focus(null)` takes it away.
- `WantsMouse` and `WantsKeys` describe the last `End`. `WantsMouse`: the pointer was over a panel, an interactive
  control (a button, check box, slider or text field) or a scroll region, or held a press on a control; labels,
  progress bars, images and spinners outside a panel are click-through, as a HUD needs. `WantsKeys`: a text field had
  the keys, or let them go on Enter or Escape, or a key or the pad's A moved the focus or acted on a control. A key
  counts in the frame the GUI used it, so a game that reads its keys before `Begin` (and so reads a key that arrived
  after that read one frame late) still sees it as the GUI's. `Back` is not counted: a game that acts on `Back` knows
  the key was the GUI's, and one that reads Escape itself must still get it. Check them before the game takes a click
  or a key. `Back` is true in a frame where the player pressed the gamepad's second face button, or Escape when no text
  field has the keys (while one has them, Escape leaves the field instead). It is never true while `KeysEnabled` is
  false.
- `SoundRequested` is raised with the full path of a theme's `sound` when a button or check box that has one is
  clicked or pressed (other controls raise none). The GUI plays nothing itself; play it with `Bolt.Audio` or anything
  else.

### Themes

A `Theme` is a set of keys of the form `control.property` or `control.class.property`, and a few global ones. A lookup
tries `control.class.property`, `control.property`, then `property`, then the built-in values (in the same order), so
a key a theme sets, even a global one, wins over every built-in value.

```text
; a theme file: one key = value per line, ; starts a comment
scale = 1.25
font = myfont.ttf 18
button.color = #3a3f4b
button.danger.color = #e5484d
panel.image = panel.png 12
button.sound = click.wav
```

- Controls: `button`, `checkbox`, `slider`, `textfield`, `label`, `panel`, `progress`, `spinner`, `scroll`, `image`,
  `row`, `column`, `grid`.
- Properties: `color`, `text-color`, `hover-color`, `pressed-color`, `border-color`, `focus-color`, `fill-color` and
  `ground-color` (`#rgb`, `#rrggbb` or `#rrggbbaa`); `radius`, `border`, `padding` and `spacing` (GUI units); `font`
  (a name and a size: `builtin`, `gui` or `gui-semibold`, a font file, or an installed family); `image` (a path and
  the border in pixels that keeps its size when the image is stretched as a 9-slice); `sound` (a path). `fill-color`
  is the accent: a slider's fill, a progress bar's fill, a ticked check box and a text field's selection (at half its
  alpha when it comes from the global `fill-color`; see "Changing the accent" below). `ground-color` is the box a scroll
  region draws behind its contents (clear, `#00000000`, unless set; the built-ins set `scroll.ground-color`). The
  global keys are `scale` (0.25 to 4) and `font`, with the properties as defaults for every control.
- Font names: `builtin` is ProggyClean, Bolt's built-in pixel font; `gui` and `gui-semibold` are Inter, regular and
  semi-bold, embedded in Bolt (`Font.LoadGui(size, semibold)` loads it for drawing of your own). The family names
  `Inter` and `Inter SemiBold` mean the embedded font too, before a file or an installed font of that name. These
  names match in any case (`GUI 16`, `Gui-SemiBold 15`). Any other name is a font file in the theme's folder, else an
  installed family, else the built-in font. Both fonts' licences are in every exported game's `LICENSES.txt` (see
  `docs/third-party.md`, "Fonts"), and every build that references the Bolt project or package has them in its
  output folder as `licenses/Inter.LICENSE.txt` and `licenses/ProggyClean.LICENSE.txt`. Shipping a program built on
  Bolt yourself, include these licence files (`bolt export` writes them into `LICENSES.txt` for you).
- `Theme.Dark` (the default) and `Theme.Light` are the built-ins; each get is a fresh copy. Graphite or pale neutrals,
  one steel-blue accent (`fill-color`), 4-unit corners, 1-unit borders; text in `gui 16`, buttons in
  `gui-semibold 15`, panels padded 24 with rows 14 apart, controls padded 10 and 8 apart. Their classes: buttons
  `primary` (the accent) and `danger` (brick red); labels `title` (`gui-semibold 22`) and `muted` (secondary text and
  section labels, `gui-semibold 13` in grey; write the capitals yourself). Every text colour in them has a contrast of
  4.5:1 or more on its ground.

  The built-in themes' keys (`src/Bolt/Ui/ThemeValues.cs`; the GUI's picture tests, `GuiLookTests`, draw every
  control in both):

  | Key | Dark | Light |
  |---|---|---|
  | `color` | `#262b33` | `#ffffff` |
  | `text-color` | `#e6e8eb` | `#1c1f24` |
  | `hover-color` | `#2f3540` | `#eef0f3` |
  | `pressed-color` | `#1d2128` | `#e2e5ea` |
  | `border-color` | `#3a404b` | `#c9ced6` |
  | `focus-color` | `#7fa7d6` | `#2f5f96` |
  | `fill-color` | `#3f72ab` | `#2f5f96` |
  | `ground-color` | `#00000000` | same |
  | `radius` | `4` | same |
  | `border` | `1` | same |
  | `padding` | `10` | same |
  | `spacing` | `8` | same |
  | `font` | `gui 16` | same |
  | `scale` | `1` | same |
  | `panel.color` | `#16191ef0` | `#f4f5f7f5` |
  | `panel.border-color` | `#2c313a` | `#c9ced6` |
  | `panel.padding` | `24` | same |
  | `panel.spacing` | `14` | same |
  | `label.muted.text-color` | `#9aa3ad` | `#5a626d` |
  | `label.muted.font` | `gui-semibold 13` | same |
  | `label.title.font` | `gui-semibold 22` | same |
  | `button.font` | `gui-semibold 15` | same |
  | `button.primary.color` | `#3f72ab` | `#2f5f96` |
  | `button.primary.hover-color` | `#3a699d` | `#2a5687` |
  | `button.primary.pressed-color` | `#356090` | `#264d79` |
  | `button.primary.text-color` | `#ffffff` | same |
  | `button.danger.color` | `#a4433a` | `#a3392f` |
  | `button.danger.hover-color` | `#973e35` | `#96342b` |
  | `button.danger.pressed-color` | `#8a3831` | `#8a3028` |
  | `button.danger.text-color` | `#f2e9e7` | `#ffffff` |
  | `textfield.color` | `#0f1114` | `#ffffff` |
  | `textfield.fill-color` | `#3f72ab80` | `#2f5f9640` |
  | `slider.color` | `#2c313a` | `#d5d9df` |
  | `progress.color` | `#2c313a` | `#d5d9df` |
  | `spinner.color` | `#9aa3ad4d` | `#5a626d4d` |
  | `spinner.text-color` | `#9aa3ad` | `#5a626d` |
  | `scroll.color` | `#2c313a` | `#d5d9df` |
  | `scroll.hover-color` | `#9aa3ad` | `#5a626d` |
  | `scroll.ground-color` | `#0f1114` | `#ffffff` |
  | `scroll.border-color` | `#2c313a` | `#c9ced6` |
  | `scroll.padding` | `4` | same |
  | `scroll.radius` | `2` | same |

- `Theme.Load(path)` reads a file; paths in it are relative to its folder. `Theme.Parse(text)` reads text. Keys not set
  come from the dark theme. A bad line throws `FormatException` naming the file and the line: `theme.txt(3): ...`.
  As `;` starts a comment, a path in a theme file cannot contain `;`.
- `theme["button.danger.color"] = "#ff0000"` sets one key from code and checks it (`ArgumentException`); reading a key
  gives its value after the lookup. `Clone()` makes a copy to change on its own. `Clone(baseFolder)` makes one whose
  `font`, `image` and `sound` paths are found in `baseFolder` (`BaseFolder` gives it, as a full path; a relative
  `baseFolder` is taken from the process's current folder at the call): the Blitz commands give the built-in themes
  the program's folder this way. `Theme.Load` uses the file's folder; the built-in themes and `Theme.Parse` otherwise
  use the process's current folder. Either way the base folder is fixed when the theme is made: changing the current
  folder later (`ChangeDir` in Blitz) does not move it.

Changing the accent: the built-ins repeat the accent in several keys, so set these together: `fill-color`,
`focus-color`, `button.primary.color`, `button.primary.hover-color`, `button.primary.pressed-color`, and
`textfield.fill-color` with an alpha (the text selection, as `#3f72ab80`), so selected text stays readable. A theme
that sets only `fill-color` gets the selection in it at half its alpha. A theme restyling `color` or `text-color`
should also set `hover-color` and `pressed-color`, and the `button.primary.*` and `button.danger.*` keys.

```text
; a green accent
fill-color = #387d52
focus-color = #7fc49a
button.primary.color = #387d52
button.primary.hover-color = #34734b
button.primary.pressed-color = #2f6945
textfield.fill-color = #387d5280
```

## Engine API added in Milestone 1

These parts of the engine came with the Blitz BASIC runtime but are general: nothing in them is specific to Blitz.

**Input events.** Besides the polled state (`IsDown`, `WasPressed`), `window.Keyboard` raises `KeyPressed`, `KeyReleased`
and `CharTyped` (the characters the user's keyboard layout types), and `window.Mouse` raises `ButtonPressed`,
`ButtonReleased` and `Scrolled`, each in the order it happened, so two presses between two steps are not merged. The
events are raised on the window's thread while it processes events: in `window.PumpEvents()` (which also advances the
"pressed this step" state without presenting anything), at the end of a frame, and inside `SetClientSize`, `Center` and
`IsVisible`. A handler may throw: the exception is kept, the other handlers and events still run, and the first one is
rethrown from the next `PumpEvents` or frame end. The same holds for `Window.Resized`.

**Timing.** `Timing.WaitUntil(timestamp)` and `Timing.Wait(duration)` wait accurately without keeping a core busy (a
high-resolution timer on Windows 10 1803 and later, `nanosleep` on macOS and Linux, else `Thread.Sleep`; then a short
spin). `window.TargetFps` uses them. On macOS a process the system treats as a background one (a launchd agent with
`ProcessType` Background, such as a job runner, with the screen locked) has its timers delayed by up to 200 ms, so its
frames run late; started as an application (or under `taskpolicy -a`) they are on time.

**Window placement and content scale.** `new Window(w, h, title, visible: false)` creates the window hidden, so it can be
sized and placed before `IsVisible = true`. `SetClientSize(width, height)` sets the client area in physical pixels on
every platform, and `Center()` puts the window in the middle of its monitor. `ContentScale` is how much the desktop
scales content (1.5 at 150 %), read from GLFW when asked; lay a window out in logical pixels by passing the logical size
times `ContentScale` to `SetClientSize`. `CancelClose()` keeps the window open after the user's close request.

**Fullscreen.** `window.Fullscreen = true` covers the window's monitor at the resolution the desktop has; the monitor's
mode is never changed. `Width` and `Height` follow, and `false` puts the window back where it was. It stays false while no
monitor is awake, so read it back. The window is minimised when it loses the focus; on macOS other windows come in front of
it instead. `VisibleArea` is the part of the client area a Mac's camera housing leaves free (elsewhere all of it).

**No window restoration on macOS.** In an app bundle (an exported game) the first window registers the user default
`ApplePersistenceIgnoreState` = YES for the process before GLFW starts AppKit (`MacRestoration`): a game makes its own
windows, and with restoration on, a launch after the app quit unexpectedly can stop inside `glfwInit` on AppKit's alert
"quit unexpectedly while reopening windows" until somebody answers it. AppKit notes the setting with one line on
standard error. `bolt run` is not a bundle and is left alone.

**Cursor.** `window.CursorVisible` shows or hides the pointer over the window; `window.SetMousePosition(position)` moves
it (physical pixels, origin top-left) and `Mouse.Position` reports the new position at once.

**Drawing.** `frame.Flush()` sends the batched drawing to the GPU now (call it before disposing a texture the frame has
drawn with). `frame.DrawCalls` and `frame.QuadsDrawn` count what the frame has sent and queued, for measuring batching.
`frame.DrawGlyph(font, c, x, y, color)` draws one character at whole pixels, and `font.GetMetrics(c)` gives its
whole-pixel `Advance`, `Left` and `Right`, for laying text out yourself. For a character the font lacks, those two use
the font's own missing glyph, while `DrawText` and `MeasureText` use the glyph of `?`.

**Pixel read-back.** `frame.ReadPixels(x, y, width, height, destination)` reads a rectangle of the current
target (the window when none is set), and `renderTarget.ReadPixels()` reads a whole render target; the rows come top row
first. Reading waits for the GPU, so avoid it every frame.

**Fonts.** `Font.Load(path, size, faceIndex, monochrome)` loads a TrueType file at a pixel height (above 0, up to 2048);
`monochrome: true` gives hard-edged, unblurred text. `Font.LoadForCellHeight(path, cellHeight)` sizes it the way Windows
sizes a font asked for by cell height (VDMX and hdmx tables, whole-pixel advances), and `Font.LoadBitmapFont(path,
cellHeight)` loads a Windows bitmap font (`.fon`). `Font.LoadSystem` and `Font.LoadSystemForCellHeight` do the same for
an installed family and return null when it is not installed or cannot be baked. A font is baked into one atlas texture;
one that does not fit the device's `Texture.MaxSize` throws `InvalidDataException` (load it smaller). Every font has
whole-pixel `CellHeight`, `Ascent`, `UnderlineTop` and `UnderlineThickness`.

**Textures.** `Texture.LoadPixels(path, out width, out height)` decodes a BMP, PNG or JPG into pixels without a texture
or a window, and the overload with `maxSide` and `maxPixels` refuses an oversized file from its header before decoding.
`Texture.ReadSize(path)` reads the declared size alone. `Texture.MaxSize` is the largest texture side the GPU allows (it
needs a window to have been created).

**Engine tests.** `dotnet test tests/Bolt.Tests` runs without a window. Wall-clock assertions run only with
`BOLT_PERF_TESTS=1`. In `tests/Bolt.SmokeTests`, the tests that move the real mouse pointer or post key messages run only
with `BOLT_INPUT_TESTS=1`, and the system-font tests are skipped, with the family named, where it is not installed.

## Engine API added in Milestone 2

**Draw layer.** `RenderTarget.Create(width, height, depth, samples)` makes a multisampled target (2, 4 or 8 samples,
lowered to what the GPU supports) for antialiased edges; it is drawn into like any target but has no texture, so copy it
out with `frame.Blit(source, sourceRect, destination, destinationRect)`, which copies colour between render targets and
the window (null), resolving a multisampled source. Rectangles touching a multisampled target must be the same size;
plain-to-plain copies may stretch (nearest pixel); a target cannot be copied onto itself.
`geometry.ReadVertices<T>(destination)` and `geometry.ReadIndices(destination)` read a geometry's data back from the GPU
(inside or outside a frame; it waits for the GPU, so not every frame).
On OpenGL ES a multisampled target cannot be the destination of a blit, and a resolve needs the source and destination
rectangles at the same position as well as the same size; the portable pattern is to seed a multisampled target by
drawing the other target's texture into it as a quad, and to resolve into a plain target at the same rectangle. On
desktop OpenGL both sides of a blit must have the same pixel format when either is multisampled (the window and engine
targets are both RGBA8). `renderTarget.Samples` is the requested count after clamping to the device limit; the driver may
allocate more.
`frame.Target` is the render target being drawn into (null for the window). `Diagnostics.LiveGraphicsResources` counts
GPU resources created and not yet freed (textures, targets, shaders, geometry and so meshes): a number that keeps
growing frame after frame is a leak.

## Engine API added in Milestone 3

These are the lower layers' parts of the scene features described further down; they can be used on their own.

**Cube textures.** `CubeTexture.Create(size, mipmaps)` is a texture of six square faces (`CubeFace.Left`, `Forward`,
`Right`, `Backward`, `Up`, `Down`, numbered as Blitz3D's `SetCubeFace`), filled with `SetPixels(face, pixels)` and
read with `ReadPixels(face)`. `RenderTarget.CreateCubeFace(cube, face, depth: true)` draws into one face, and
`CubeTexture.GetFaceView(face)` is the rotation of a camera whose picture is that face. Edges between faces are filtered
seamlessly. A raw shader samples a cube with the functions in `CubeTexture.GlslLookup`, passing cubes to `Frame.Draw` in
its `cubeTextures` list.

**Cube layers, skinning and morphing in the mesh layer.** A `TextureLayer` can hold a `Cube` instead of a `Texture`,
looked up per pixel by its `CubeMode` (`Reflection`, `Normal`, `Refraction`). `Mesh.CreateSkinned(vertices, weights,
indices)` makes a mesh whose vertices follow up to four bones each (`BoneWeights`), and
`frame.DrawMesh(..., bones: matrices)` draws it with the bones' current matrices (at most `Mesh.MaxBones`, 128;
`Mesh.MaxBonesOnThisDevice` says how many the graphics card has room for). `Mesh.CreateMorphed(vertices, second,
indices)` gives each vertex a second position and normal (`MorphTarget`), and `DrawMesh(..., morph: t)` draws the blend
between the two. `camera.Mirrored` flips which faces are culled, for drawing a reflected view.

## Engine API added in Milestone 5

Each Blitz command of Milestone 5 is a thin layer over a C# property or method, usable from C# alone.

**Draw layer.** Render targets with a depth texture you can sample (`RenderTarget.DepthTexture`), texture formats
beside RGBA8 (`TextureFormat`), polygon offset and colour mask in `RenderState` (for depth-only passes), instanced
drawing (`InstanceBuffer`, `frame.DrawMeshInstanced`), a full-screen pass (`frame.DrawFullScreen`), `frame.BlitDepth`,
and `ShaderPrelude`, the one place the `#version` line and precision statements come from.

**World layer.**

- Rendering: `camera.RenderTo(frame, texture, textureFrame)` draws a camera into a texture; `world.SceneTexture` is
  the picture behind the surface being drawn; `camera.ClipSurface` draws nothing below an entity's XZ plane;
  `world.Lighting` switches per-pixel lighting.
- Placing: `entity.MirrorOf(source, plane)` (false when there is no mirror image) and `entity.Move(x, y, z, origin)`.
- Textures: `texture.Role` (`TextureRole.Color`, `NormalMap`, `SpecularMap`, `Distortion`), `Distortion`, `Fresnel`
  (`(facing, power)` or null) and `CoordSource` (`TextureCoordSource.Uv0`, `Uv1`, `Screen`, `WorldTop`);
  `model.Sway` as `(amount, speed)`.
- Shadows: `light.Shadows`, `ShadowSize`, `ShadowSoftness`, `ShadowDistance`; `entity.CastsShadows`,
  `ReceivesShadows`; `world.ShadowMapsRendered` and `world.DrawCallsLastRender` for measuring.
- Camera effects: `camera.Effects`, an ordered list of `Effect`s, each with `Enabled`: the classes `Glow`, `Blur`,
  `DepthOfField`, `ColorFilter`, `Wobble`, `GodRays` and `EdgeSmoothing` with typed properties, and `CustomEffect`
  (`CustomEffect.Load(path, out error)` or `FromSource`, then `SetFloat`, `SetVector`, `SetColor`, `SetTexture`).
- Instances: `entity.CopyInstance(parent)`.

The rules, limits and defaults are those of the Blitz commands, described in
[`docs/blitz-differences.md`](blitz-differences.md#commands-blitz3d-does-not-have), and in each member's XML
documentation.

## 3D: the mesh layer

The mesh layer draws lit, textured triangles with Blitz3D's lighting and texturing formulas, computed on the GPU. It is
small on purpose: you give it meshes, materials, a camera and lights, and it draws them. `samples/Mesh3D` is a spinning
textured cube and a sphere under a moving light (`dotnet run --project samples/Mesh3D`; L switches per-pixel lighting, W
wireframe, A antialiasing).

**Conventions.** Left-handed: X right, Y up, Z into the screen. Front faces are clockwise as the camera sees them; back
faces are not drawn unless the material is `TwoSided`. Angles are degrees. Vectors and matrices are `System.Numerics`
(row vectors, so a world matrix is built as scale, then rotation, then translation, left to right).

**Vertices and meshes.** A `Vertex3D` has a position, a normal, a colour and two sets of texture coordinates. A `Mesh`
is vertices plus three indices per triangle, kept on the GPU:

```csharp
Vertex3D V(float x, float y, float u, float v) => new() { Position = new(x, y, 2), Normal = new(0, 0, -1), Color = Color.White, TexCoord0 = new(u, v) };
using var quad = Mesh.Create([V(-1, 1, 0, 0), V(1, 1, 1, 0), V(1, -1, 1, 1), V(-1, -1, 0, 1)], [0u, 1u, 2u, 2u, 3u, 0u]);
```

That quad, two units in front of a camera at the origin, faces it (its normal points at the camera, and its triangles run clockwise). Pass
`dynamic: true` to `Mesh.Create` for a mesh you change often, and call `mesh.Update(vertices, indices)` to replace its
contents. A mesh is a shape only; the vertices are not kept in main memory, so keep your own copy if you want to edit.

**Materials and effects.** A `Material` is everything about looks except shape: `Color`, `Alpha`, `Shininess` (0 for no
highlight), a `Blend` (`Replace`, `Alpha`, `Multiply`, `Add`) and `Effects`, which can be combined: `FullBright` (no
lighting), `VertexColor` (use the vertices' colours and alphas instead of the material's), `FlatShaded`, `NoFog`,
`TwoSided` and `VertexAlpha` (blend the surface; as in Blitz3D the vertices' alphas are read only together with
`VertexColor`, the usual FX 34). A material
that must be blended (`material.IsTransparent`) has to be drawn after the opaque ones: the layer does not sort for you.

**Texture layers.** `material.Layers` holds up to 8 `TextureLayer`s, applied in order. Each has a `Texture`, a `Blend`
that says how it combines with what the earlier layers made (`Multiply`, the default, `Add`, `Alpha` which mixes by the
texel's alpha, `Dot3` for bump maps, `Multiply2x`, or `None` to skip it), a `CoordSet` (0 or 1), and `Scale`, `Offset` and
`RotationDegrees` that move the texture on the surface. `SphereMap` takes the coordinates from the normal instead, for
fake reflections; `Masked` cuts out texels by alpha. Set the texture's `Filter`, `Wrap` and `GenerateMipmaps()` yourself:
a repeating, mipmapped texture is `texture.Filter = TextureFilter.Linear; texture.Wrap = TextureWrap.Repeat;
texture.GenerateMipmaps();`.

**Cameras.** A `Camera` has a `View` matrix (the inverse of where it stands: a camera at (0, 0, -6) looking along +Z has
`Matrix4x4.CreateTranslation(0, 0, 6)`), a `Projection` (`Perspective`, `Orthographic`, or `None`, which draws nothing),
`Zoom` (1 is a 90 degree view across; bigger is narrower), `Near` and `Far` (the range that is drawn), a `Viewport`
rectangle on the target (null for all of it, so two cameras can share the screen), and linear fog (`Fog`, `FogColor`,
`FogNear`, `FogFar`).

**Lights and scene settings.** `SceneSettings` holds the `Ambient` colour and a list of `Light`s. A light is
`Directional` (a `Direction`, no position, no falloff), `Point` (a `Position` and a `Range` that scales how fast it fades;
it never cuts off) or `Spot` (position and direction, plus the `InnerConeDegrees` lit fully and the `OuterConeDegrees`
beyond which it gives nothing). `Lighting` is `PerVertex` (the default, like Blitz3D) or `PerPixel` (the same formulas,
smoother highlights). `MaxLights` limits how many are used (the first ones in the list; at most 32), and `Wireframe`
draws triangle edges instead of surfaces.

Colours that light things are floats underneath: `light.Rgb`, `material.Rgb` and `scene.AmbientRgb` (1 is full) take any
value, and only the final lit colour is clamped. A light of `new Vector3(2, 2, 2)` lights a surface twice as brightly, and
a light with a negative colour takes light away, a "dark light". The `Color` properties are the same values in 8 bits:
setting one sets the float, reading one clamps it to 0..255.

**Drawing.** `frame.DrawMesh(mesh, material, world, camera, scene)` draws one mesh with one draw call. 2D before and after
works as usual, since the frame is one stream of drawing: draw 2D, call `frame.ClearDepth()` (so the 3D starts with a fresh depth buffer), draw the meshes, then draw 2D text or a heads-up display on top. `Mesh3D` does exactly that:
a band before the 3D and the key help after it.

**Antialiasing.** Edges are smoothed by drawing into a multisampled target and copying it back:

```csharp
var all = new Rect(0, 0, width, height);
using var multisampled = RenderTarget.Create(width, height, depth: true, samples: 4);
using var plain = RenderTarget.Create(width, height);

frame.SetTarget(plain);
frame.Clear(Color.Black);                             // it still holds the last frame otherwise
// ... draw the 2D that goes underneath ...
frame.SetTarget(multisampled);
frame.DrawTexture(plain.Texture, all, all);           // seed the multisampled target from the plain one
frame.ClearDepth();
frame.DrawMesh(mesh, material, world, camera, scene);
frame.Blit(multisampled, all, plain, all);            // resolve: the samples are averaged
frame.SetTarget(null);
frame.Blit(plain, all, null, all);                    // to the window
```

(The rectangles must match in size and position for a multisampled side; see "Draw layer" above.) In a real program
create the targets once, not every frame.

**What the layer does not do.** There is no scene graph: you keep the transforms and call `DrawMesh` for each mesh
yourself; entities, parents and children come with the world layer, which is next. It does not load models, and does
not make shadow maps (it darkens by maps the world layer makes, `SceneSettings.Shadows`). It does not sort or cull for you either, and it makes no promise to look pixel for pixel like Blitz3D, only to
use its formulas.

## 3D: the world layer

The namespace `Bolt.Scene` is Blitz3D's scene model as C# objects on top of the mesh layer: a `World` of entities (pivots, models,
cameras, lights) in parent-child trees, models made of surfaces with brushes and textures, Blitz3D's primitives, and its
exact maths for everything a program can read back (positions, angles, projected points). Everything but drawing works
without a window. `samples/World3D` is four primitives circling on a spinning pivot, a textured floor and crate in a
glass ball, three kinds of light and a map camera in the corner (`dotnet run --project samples/World3D`; L switches
per-pixel lighting, W wireframe, A antialiasing).

```csharp
using Bolt.Scene;

using var window = new Window(800, 600, "World");
using var world = new World();                 // disposed before the window: frees its GPU objects
var camera = world.CreateCamera();             // fills the target, as no default viewport was set
camera.SetPosition(0, 2, -6);
camera.PointAt(Vector3.Zero);
var cube = world.CreateCube();
cube.Color = new Color(255, 128, 0);
world.CreateLight();                           // directional, shining along +Z
while (window.IsOpen)
{
    cube.Turn(0, 90 * window.DeltaTime, 0);    // degrees
    using var frame = window.BeginFrame(Color.Black);
    world.Render(frame);                       // 2D before and after works as usual
}
```

**Entities and hierarchy.** Every `Create...` method takes an optional parent. A child moves, turns and scales with
its parent: `SetPosition`, `SetRotation` (pitch, yaw, roll in degrees) and `SetScale` are relative to the parent unless
you pass `global: true`, `Move` goes along the entity's own axes, `Translate` along the world's, `Turn` adds to the
rotation, and `PointAt` turns an entity to face a point or another entity. `SetParent(newParent)` re-parents, keeping
the global position unless told otherwise. `Hidden` hides an entity and its children, `Copy()` copies one (a model's
copy shares its mesh), and `Free()` frees it and everything under it. `Entity.TFormPoint`, `TFormVector` and
`TFormNormal` move points between entities' spaces. A `Pivot` is an entity with no shape, for grouping and turning
things together:

```csharp
var spinner = world.CreatePivot();
var moon = world.CreateSphere(16, spinner);
moon.SetPosition(3, 0, 0);
// each frame: spinner.Turn(0, 1, 0) carries the moon round
```

**Primitives and hand-built meshes.** `CreateCube`, `CreateSphere(segments)`, `CreateCylinder(segments, solid)` and
`CreateCone(segments, solid)` give Blitz3D's meshes, vertex for vertex. For your own, `CreateModel()` gives an empty
model; add a surface, vertices and clockwise triangles, then normals:

```csharp
var model = world.CreateModel();
var surface = model.CreateSurface();
surface.AddVertex(-1, 1, 0, 0, 0); surface.AddVertex(1, 1, 0, 1, 0); surface.AddVertex(1, -1, 0, 1, 1);
surface.AddTriangle(0, 1, 2);
MeshOps.UpdateNormals(model);
```

`MeshOps` has the mesh-wide operations (`Scale`, `Rotate`, `Position`, `Fit`, `Flip`, `AddMesh`, `CopyMesh`,
`LightMesh`, `Width`/`Height`/`Depth`, `MeshesIntersect`). A surface can be edited at any time
(`SetCoords`, `SetColor`, `SetTexCoords`...); the next render picks the change up.

**Brushes and textures.** A model's look is its brush: `Color`, `Alpha`, `Shininess`, `Blend` (`Alpha`, `Multiply`,
`Add`) and `Effects` (`FullBright`, `VertexColor`, `FlatShaded`, `NoFog`, `TwoSided`, `VertexAlpha`) set it directly,
and a `Brush` painted on a surface (`surface.Paint(brush)`) or a whole model (`model.Paint(brush)`) sets several at once;
the surface's and the entity's brushes combine as in Blitz3D (colours multiply, the entity's textures win). As in the
mesh layer, `Rgb` is the colour as a `Vector3` that may go above 1 (`EntityColor 400,...` brightens) and `Color` the same
in 8 bits. Textures come from `WorldTexture.Load(path, flags)` or
`WorldTexture.Create(width, height, flags)` (then `texture.SetPixels(frame, pixels)`), go into a layer with
`model.SetTexture(texture, frame, layer)` or `brush.SetTexture`, and carry their own `Blend`, `Scale`, `Position` and
`RotationDegrees`. The flags are Blitz3D's, as the `TextureFlags` enum (`Alpha`, `Masked`, `ClampU`, `SphereMap`...). A texture
lives while anything uses it: `texture.Free()` drops your handle only.

**Cameras and viewports.** A camera draws into its `Viewport` on the target. One whose viewport was never set (and
none set with `world.SetDefaultViewport`) fills whatever target it is rendered into. `SetViewport(x, y, w, h)` gives
split screens and picture-in-picture; cameras are drawn by `Order`, highest first, then in creation order. Each has
`Zoom` (1 is 90 degrees across), `Near`/`Far`, `Projection` (`Perspective`, `Orthographic`, `None`), clear switches
(`ClearColorEnabled`, `ClearDepthEnabled`) and colour (`ClearColor`, or `ClearRgb` as floats) and linear fog (`Fog`,
`FogColor` or `FogRgb`, `FogNear`, `FogFar`). `camera.Project(point)` gives where a point lands in pixels (null behind the camera) and
`camera.IsInView(entity)` whether an entity is in sight.

**Lights.** `CreateLight(LightKind.Directional | Point | Spot)`: a light shines along its own +Z axis, so turn it to
aim it (`SetRotation(90, 0, 0)` shines down). Point and spot lights fade as `Range` / distance, and
`SetConeAngles(inner, outer)` shapes a spot. `Color` sets the colour in 8 bits; `Rgb` is the same as a `Vector3` that
may go above 1 (a light brighter than full) or below 0 (a light that darkens). `world.Ambient` (or `world.AmbientRgb`)
is the ambient light.

**Draw order.** For each camera: entities with `Order` above 0 first (highest first, without depth testing, so later
ones cover them), then opaque surfaces, then transparent ones (alpha below 1, an alpha texture, `Alpha`/`Add`/`Multiply`
blends) from far to near, then entities with `Order` below 0 (on top of everything). Within one model the surfaces go
last first, as in Blitz3D.

**Tweening.** For a smooth picture at a fixed update rate, call `world.Capture()` after each update and
`world.Render(frame, tween)` with `tween` between 0 (as captured) and 1 (as now): positions, rotations, scales and
alpha are interpolated.

**Rendering, lighting and antialiasing.** `world.Render(frame, tween)` draws into the frame's current target (the
window or a render target, which needs depth); 2D drawn before stays where a camera does not clear colour, and 2D drawn
after lands on top. `world.Lighting` is `PerVertex` (default, like Blitz3D) or `PerPixel` (same formulas, smoother),
`world.Wireframe` draws edges, and `world.TrianglesRendered` reports the last render. Each surface gets one engine mesh,
shared by copies of the model and rebuilt when the surface changes. `world.ReleaseGraphics()` frees the GPU objects
(they come back on the next render), for example before the window changes; at shutdown, dispose the world before the
window: `Dispose`, like `world.Clear()`, frees every entity and every GPU object the world made.

`world.Antialias = true` draws the whole render into one 4-sample target and copies it back, so cameras share depth
as they do without it. Into a render target, the target's pixels are copied in first, so 2D drawn before stays. The
window has no texture to copy from: a render there is antialiased only when every camera clears colour, and drawn
without antialiasing otherwise. An antialiased render starts with a cleared depth buffer.

**Compatibility settings.** Two things Blitz3D did for its hardware are settings here, off by default: `world.MaxLights`
(32; Blitz3D used the first 8) and power-of-two texture sizes (`WorldTexture.Load(path, flags, powerOfTwo: true)` and
`WorldTexture.Create(width, height, flags, frames, powerOfTwo: true)` stretch a texture up to power-of-two sides, as
Blitz3D did). The Blitz layer turns both on in its compatibility mode. World textures are always mipmapped and linear,
with anisotropic filtering 8 where the GPU has it, and repeat unless a clamp flag says otherwise.

**Updating.** `world.Update(elapsed)` (1 by default) is Blitz3D's `UpdateWorld`: it goes through the entities that
are not hidden, in tree order, and for each one advances its animation, then runs its collisions, then works out its
`Velocity` from how far it moved. Call it once per step, before `Capture` and `Render`.

## 3D: models, animation, collisions and the rest

Milestone 3 added the rest of what Blitz3D games are made of to `Bolt.Scene`. Everything below works as Blitz3D does,
number for number (the details are in [`docs/blitz-differences.md`](blitz-differences.md)), and everything but
drawing works without a window.

**Loading models.** `ModelLoader` (namespace `Bolt.Scene.Loading`) reads `.x` (text and binary), `.3ds` and `.b3d`
files with Bolt's own loaders, so a model has the same entities, names, surfaces and counts as in Blitz3D. It also reads
Wavefront `.obj` files with their `.mtl` materials, a Bolt addition (Blitz3D returns 0 for them): the model comes out
unmirrored and with its texture the right way up, through a default loader matrix for `"obj"` that mirrors Z. `Load`
merges the whole file into one model, as `LoadMesh`; `LoadAnimated` keeps the file's tree of entities, with its
animation on the root, as `LoadAnimMesh`. Both return null for a file that is missing or cannot be read. Textures are
looked for next to the model. `world.SetLoaderMatrix("x", matrix)` turns or mirrors every model loaded afterwards
from files with that extension (lower case, no dot); `.3ds` files swap Y and Z by default, and `.b3d` files ignore it,
as in Blitz3D.

```csharp
using Bolt.Scene.Loading;

var castle = ModelLoader.Load(world, "castle.x");               // one model, every frame's mesh merged in
var robot = ModelLoader.LoadAnimated(world, "robot.x");          // a tree of entities, posed at frame 0
var head = robot?.FindByName("bone_Head");                       // a node of the tree, by its name in the file
```

**glTF models.** `ModelLoader` also reads glTF 2.0 files, `.gltf` and `.glb`, a Bolt addition (Blitz3D returns 0 for
them), through the SharpGLTF.Core package. `LoadAnimated` gives the file's scene as a tree with the glTF node names;
skinned meshes bend with their joints on the graphics card, as `.b3d` bones do; animation *i* of the file is sequence
*i*, at 60 frames a second. X is negated to turn glTF's right-handed axes into Blitz3D's, so a model still faces +Z;
the loader matrix is not used. Materials become brushes (base colour, texture, alpha mode, double-sided, vertex
colours, unlit, normal map); metal and roughness, morph targets, cameras and lights in the file are not loaded. A
broken file gives null and, through `ModelLoader.Problem`, one sentence saying why; `World.Warning` gets one line per
command and file, as for an `.obj`. The details and the limits are
in [`docs/blitz-differences.md`](blitz-differences.md#gltf-models-gltf-and-glb), the report in
[`docs/reports/gltf-loader.md`](reports/gltf-loader.md).

**Animation.** An entity with an animation (`HasAnimation`: the root of a loaded tree, or any entity after
`AddAnimSeq`) plays sequences of frames. `Animate(mode, speed, sequence, transition)` plays one in mode 1 (loop),
2 (ping-pong) or 3 (once), blending from the current pose over `transition` frames; each `world.Update(elapsed)`
advances it by `elapsed * speed` frames. `LoadAnimSeq(path)` adds the sequences of another file, matched to the
entities by name; `AnimTime`, `AnimLength`, `AnimSeq` and `Animating` read the state, and `SetAnimTime` poses a frame.
Any entity can be given keys by hand with `SetAnimKey(frame)` and `AddAnimSeq(length)`. Bones of `.b3d` models bend
the mesh on the graphics card (a surface whose vertices use more bones than one draw allows, 128 or fewer on a small
graphics card, is drawn unbent instead), and MD2 models (`World.LoadMd2`, an `Md2Model` with its own clock:
`AnimateMd2(mode, speed, firstFrame, lastFrame, transition)`, `Md2AnimTime`, `Md2AnimLength`, `Md2Animating`, apart
from the entity animation every entity has) are blended between two frames there too. What a program reads back from
an animated mesh, and what collisions and picks test, is the mesh as loaded.

```csharp
robot!.Animate(mode: 1, speed: 0.5f);                    // loop the first sequence at half a frame per update
var run = robot.LoadAnimSeq("robot_running.x");          // the number of the sequence it added

var door = world.CreateCube();
door.SetAnimKey(0);                                      // closed at frame 0
door.SetRotation(0, 90, 0);
door.SetAnimKey(30);                                     // open at frame 30
var swing = door.AddAnimSeq(30);
door.Animate(mode: 3, sequence: swing);                  // swing open once

// each step:
world.Update();
// later, run, blending into it over 10 frames:
robot.Animate(1, 1, run, transition: 10);
```

**Collisions.** Give entities a collision type (0 to 999; 0 means none), a sphere (`SetRadius`, with an optional
second radius for an ellipsoid) or a box (`SetBox`), and tell the world which types collide and how:
`world.Collisions(sourceType, destinationType, method, response)`, with method 1 (sphere against sphere), 2 (sphere
against the destination's triangles) or 3 (sphere against its box), and response 1 (stop), 2 (slide) or 3 (slide
without sliding down slopes). `world.Update` then moves each entity back from whatever it ran into, using Blitz3D's
own rules, and lists what it hit.

```csharp
const int Player = 1, Scenery = 2;
var player = world.CreateSphere();
player.CollisionType = Player;
player.SetRadius(1);
var level = ModelLoader.Load(world, "level.x")!;
level.CollisionType = Scenery;
world.Collisions(Player, Scenery, method: 2, response: 2);   // the player slides along the level's triangles

// each step:
player.Move(0, -0.1f, 0.5f);                                 // walk forward and fall
world.Update();
foreach (var hit in player.Collisions)                       // what it ran into during this update
    Console.WriteLine($"{hit.Entity.Name} at {hit.Position}, normal {hit.Normal}");
```

**Picking.** An entity is pickable once it has a pick mode (`PickMode`: 1 sphere, 2 triangles, 3 box).
`camera.Pick(x, y)` picks along the ray through a point of the camera's viewport, `world.LinePick(origin, direction,
radius)` along a line, and `entity.Pick(range)` straight ahead of an entity; each returns a `PickResult` (entity,
position, normal, surface, triangle) or null, and `world.LastPick` keeps the last one as Blitz3D's `Picked...`
commands read it. `target.IsVisibleFrom(source)` tells whether pickable obscurers stand between two entities.

```csharp
level.PickMode = 2;
if (camera.Pick(mouseX, mouseY) is { Entity: { } what } hit)
    Console.WriteLine($"{what.Name} under the mouse, at {hit.Position}");
```

**Terrain.** `world.CreateTerrain(size)` makes a flat square terrain of `size` x `size` cells (a power of two),
`world.LoadTerrain(path)` one from a heightmap image (each pixel's brightest channel is its height). A terrain is one
unit a cell and one unit high before it is scaled; heights are 0 to 1, stored in a byte each, as in Blitz3D. It is
drawn at full detail in chunks, collides and picks like a model (method 2), and is textured and coloured like one.

```csharp
var ground = world.LoadTerrain("heightmap.png")!;        // null when the image cannot be read
ground.SetScale(4, 60, 4);                               // 4 units a cell, 60 units from lowest to highest
ground.Shading = true;                                   // lit by its slopes
ground.SetTexture(WorldTexture.Load("grass.png"));
ground.SetHeight(10, 20, 0.5f, realtime: true);          // grid point (10, 20) to half height
float y = ground.TerrainY(x, 0, z);                      // the ground's height in the world at (x, z)
```

**Sprites.** A sprite is a square picture in the world that turns to face the camera. `world.LoadSprite(path, flags)`
makes one from a picture (blended by the picture's alpha with `TextureFlags.Alpha`, cut out with `Masked`, added
otherwise) and `world.CreateSprite()` a plain one to texture yourself. `ViewMode` chooses how it faces the camera
(Blitz3D's modes 1 to 4: `Free` always faces it, `Fixed` keeps its own rotation, `Upright` and `UprightYaw` stay
upright, the second turning only with the camera's yaw); `Rotation`, `ScaleX`,
`ScaleY`, `HandleX` and `HandleY` turn, size and place it.

```csharp
var glow = world.LoadSprite("glow.png", TextureFlags.Color | TextureFlags.Alpha)!;
glow.SetPosition(0, 3, 0);
glow.ScaleX = glow.ScaleY = 0.5f;
glow.ViewMode = SpriteViewMode.Free;                     // always square on to the camera (the default)
```

**Planes and mirrors.** `world.CreatePlane()` is an endless flat ground at y = 0 of its own space, seen from above (its
texture repeats across it; move, turn or scale the plane to move the texture). `world.CreateMirror()` reflects the
world through its own y = 0 plane: the reflection is drawn first, at `world.MirrorScale` of the viewport's size (0.5 by
default, up to 1), and a half-transparent floor over the mirror shows it. In a file that also uses `System.Numerics`,
write `using Plane = Bolt.Scene.Plane;`.

```csharp
var floor = world.CreatePlane();
floor.SetTexture(WorldTexture.Load("tiles.png"));
floor.Alpha = 0.6f;                                      // the reflection shows through the floor
world.CreateMirror();                                    // reflects through y = 0, the floor's own plane
world.MirrorScale = 1;                                   // a sharp, full-resolution reflection
```

**Cube maps.** A texture made or loaded with `TextureFlags.CubeMap` is a cube map: six square faces (a loaded one holds
them side by side in one row), drawn as a reflection of the surroundings (`CubeMode.Reflection`), as the surface's
direction (`Normal`) or as the view straight through it (`Refraction`). `CubeFace` chooses which face `GetPixels` and
`SetPixels` address, and `SetFacePixels` fills any face. `world.RenderCubeMap(frame, cube, position, hide)` draws the six
views around a point into it in one call, for a live reflection:

```csharp
var surroundings = WorldTexture.Create(256, 256, TextureFlags.Color | TextureFlags.CubeMap);
var ball = world.CreateSphere(32);
ball.SetTexture(surroundings);                           // reflection is the default mode

// each frame, inside window.BeginFrame:
world.RenderCubeMap(frame, surroundings, ball.GetPosition(global: true), hide: ball);
world.Render(frame);
```

## Sound: Bolt.Audio

`Bolt.Audio` is a small library of its own (the graphics engine does not depend on it) that plays sound through
OpenAL. It reads WAV (8 or 16 bits, mono or stereo), MP3 and Ogg Vorbis files with managed decoders. The sound device
opens on first use; without one, or with `AudioDevice.Default.Mute = true`, everything plays silently and still ends on
time, and nothing throws.

```csharp
using Bolt.Audio;

using var shot = Sound.Load("shot.wav");                 // decoded into memory; null when missing or not a sound
var channel = shot?.Play();                              // as many at once as you like
channel?.Pause();
channel?.Resume();
if (channel is { IsPlaying: true }) channel.Volume = 0.5f;   // 0 to 1; Pan -1 to 1, Pitch in hertz

var music = Music.Play("theme.ogg", loop: true);         // streamed while it plays
if (music is null) Console.WriteLine(Music.LastError);   // why not, for example "MIDI is not supported"
```

**3D sound.** `sound.Play3D(position, velocity)` plays a sound at a place in the world (a stereo sound is mixed down to
one channel), and `channel.SetPosition` moves it. The device's one `Listener` is where it is heard from; its `Rolloff`
(how fast sound fades with distance), `Doppler` and `DistanceScale` (units to the metre, for doppler) follow FMOD 3, the
library Blitz3D used. Coordinates are the scene's: +X right, +Y up, +Z forward.

```csharp
var ears = AudioDevice.Default.Listener;
using var engine = Sound.Load("engine.ogg", forceMono: true)!;
engine.Loop = true;
var hum = engine.Play3D(new Vector3(10, 0, 5), Vector3.Zero);

// each frame, from the camera and the car:
ears.Set(camera.GetPosition(global: true), camera.Velocity, forward, up);
hum.SetPosition(car.GetPosition(global: true), car.Velocity);
```

## Printing a program as C#: Bolt.Export

`src/Bolt.Export` is the export path's printer. `BlitzPrinter.PrintFile(mainFile)` loads, binds and prints a program and
its Include files as one C# file and gives a `PrintedSource`: the code (a `BoltGame.P` class that builds against Bolt's
libraries and runs as `bolt run` runs the program), the source files it was printed from, named relative to the main
file's folder so that no path of the maker's computer is printed, and the commands it calls that Bolt does not
implement (`CommandsMissing`). Printing is always release: an exported program has no debugger. The printer binds the
program with the compiling half (below), so `PrintFile` carries the same two marks; the code it prints needs neither. `tests/Shared/RoslynBackend.cs`,
which compiles printed code in memory and loads it, is test-only: it lets the suites run through printed C#
(`docs/testing.md`, "Running the suites through printed C#").

The rest of `src/Bolt.Export` is `bolt export` (`docs/bolt-cli.md`), up to a ready C# project: `ExportCommand` (the
steps and exit codes; `ExportArguments` its options), `ExportJson` (`export.json`), `Packing/` (`MediaPacker`: what is
packed, links, limits, warnings; `FixedPaths`), `Tools/` (`SdkFinder`, `ExportTools`, `IToolInstaller`: the SDK, the
packages and the system's linker) and `ProjectWriter` (`Game.csproj`, `Game.cs`, `Program.cs`, `game/`, `LICENSES.txt`
made of the embedded `Licences/` texts and the repository's `LICENSE` and `NOTICE`, `icon.png`); `ExportPreview` is what
the export would do, read without building or writing anything, for the IDE's export window. The project then goes to an
`IAppPackager` (`Packaging/IAppPackager.cs`, with `ExportProject` and `ExportRequest`), which builds the app for the
system; `AppPackagers.ForThisSystem()` picks it: `MacPackager` on macOS, `WindowsPackager` on Windows, and on Linux, until one is built, `UnbuiltPackager`, which stops with code 3.

The exported game's `Program.cs` calls `ExportedGame.Run` (`src/Bolt.Blitz/Runtime/ExportedGame.cs`): the program runs
as `bolt run --release --no-wait` runs it, from the packed `game` folder, with the settings of its `export.json`; a
runtime error is shown in the window and written to `last-error.txt` in the player's save folder. With a save folder,
`BlitzPath` reads a name in the game folder from the save folder when it is there, else from the game folder, and
always writes it under the save folder, so the game folder is never written.

### Packing an app: `Bolt.Export.Packaging`

`IAppPackager.PackageAsync(project, request, log, ct)` turns an export project (the folder `bolt export` writes:
`Game.csproj`, `Game.cs`, `Program.cs`, `game/`, `LICENSES.txt`, `icon.png`) into an app and gives its path.
`MacPackager` (`Packaging/Mac`) makes `<out>/macos-arm64/<Name>.app` (or `macos-x64`):

- `dotnet publish` with every setting on the command line, so the project stays plain: native is `PublishAot` with
  `OptimizationPreference=Speed` and no `IlcInstructionSet` (the compiler's baseline, never the maker's processor);
  with .NET inside it is self-contained, trimmed and one file, with Aether.Physics2D rooted and copied unchanged (a
  targets file passed as `CustomAfterMicrosoftCommonTargets`, since items cannot be given on the command line). Both
  use `InvariantGlobalization`. Build servers and node reuse are off (a server left running holds the output pipes).
- `Contents/MacOS` holds only code: the executable, `libglfw.3.dylib` and `libopenal.dylib` (OpenAL Soft stays a file
  of its own). One-file publish keeps the assemblies out of it, because codesign takes every file there for code.
  `Contents/Resources` has `game/`, `icon.icns` (sips and iconutil), `LICENSES.txt` and the marker
  `made-with-bolt.txt`; `Info.plist` has `bolt3d.<id>`, the name, the version, the icon, `NSHighResolutionCapable` and
  the executable's own minimum macOS (read from its Mach-O header).
- Signed ad hoc; with `--sign <identity>`, with that identity under the hardened runtime, a secure timestamp, library
  validation off (a player may put in their own OpenAL Soft) and, with .NET inside, `allow-jit`. Then
  `codesign --verify --strict --deep`.
- Built in a hidden `.bolt-export-*` folder beside the result and swapped in when finished; a result without the marker
  is never replaced (`ExportException`, exit code 1). A tool that is missing or fails is an `ExportException` with exit code 3. Tools run through `Tools.ToolProcess`.

What both packagers share is `AppPublish` (`Packaging/AppPublish.cs`): the publish arguments of each kind, the
build's environment, the NuGet advisories, copying the media, refusing a result without the marker, and the swap.

`WindowsPackager` (`Packaging/Windows`) makes the folder `<out>/windows-x64/<Name>` (or `windows-arm64`):

- The shared publish arguments, plus `OutputType=WinExe` (no console window; standard output still reaches a pipe or
  file) and `ApplicationIcon`, an `.ico` that `WindowsIcon` makes from `icon.png` without any tool (fitted into a
  square, averaged down by alpha to 16 to 256 pixels, 32-bit bitmaps). The project's `Product`, `AssemblyTitle` and
  `Version` become the executable's version information; Native AOT keeps the managed assembly's Win32 resources.
- The native compiler finds the linker through Visual Studio's `vcvarsall.bat`, and Visual Studio 2026's calls
  `vswhere.exe` by name: its error text ended up in the linker's path. The build gets the Visual Studio Installer's
  folder first on its `PATH`. A packages folder with spaces needs nothing on Windows (link.exe takes quoted paths).
- `Game.exe` becomes `<Name>.exe` (a name with the characters Windows refuses made `-`, and device names such as `CON`
  given `-game`), with `glfw3.dll`, `soft_oal.dll`, `game/`, `LICENSES.txt` and `made-with-bolt.txt` beside it. Not
  signed.

## The compiling half and the runtime half

`Bolt`, `Bolt.Audio`, `Bolt.Video`, `Bolt.Physics`, `Bolt.Blitz` and `Bolt.Export` are built with `<IsAotCompatible>true</IsAotCompatible>`,
which turns on the .NET trimming and AOT analysers; with `TreatWarningsAsErrors`, anything that needs run-time code
generation and is not marked stops the build. An exported game is printed C# (`src/Bolt.Export`) that calls only the
runtime half of `Bolt.Blitz`, so it can be built with Native AOT.

- **The compiling half** turns Blitz source into expression trees and delegates: binding (`ProgramBinder`, `Context`),
  the program's storage classes emitted with Reflection.Emit (`ProgramStorage`), the tree compiler (`ProgramCompiler`),
  the reflection over the command classes (`CommandRegistry`), the generic runtime methods closed over emitted classes
  (`RuntimeMembers.NewArray`, `EmptyArray`, `ObjectGeneric`) and the CLR type of a Blitz array (`BlitzType.ClrType`).
  These, and the entry points `BlitzProgram.Load`, `LoadFromText`, `LoadWith`, `Bind` and the default of the
  tests' `BlitzProgram.Backend`, carry `[RequiresDynamicCode]` and `[RequiresUnreferencedCode]` with the message
  "Compiling a Blitz program needs run-time code generation; exported apps use printed C#." (`CompilingHalf.Message`).
  `bolt run`, the IDE and the tests use it; they are not analysed, so they call it without warnings.
- **The runtime half** is everything printed code calls (`PrintedCode`, `PrintedProgram`, `ExportedGame`, `ProgramRunner`,
  `ProgramState`, `DebugState`, `BlitzMath`, `BlitzObjects`, `BlitzArrays`, `BlitzData`, `BlitzConvert`, `BlitzRuntime`,
  the command classes) and carries neither mark. The analysers keep it so: a call from it into the compiling half is a
  build error. Which runtime method each tree call stands for is `RuntimeMembers.PrintedTargets`, on the compiling side,
  so that `PrintedCode` holds no reflection.
- The parser and the code builders the grammar calls (`ObjectCode`, `ArrayElement`, `CommandCall`, `FunctionCall`,
  `Conversions`) are not marked: what they do that needs code generation goes through an instance of `Context`, which
  only the marked compiling half can make.
- Reflection lookups of known members (`RuntimeMembers`, `Conversions`) carry `[DynamicallyAccessedMembers]` on the
  looked-up type, so they need no mark. There is one `[UnconditionalSuppressMessage]`, on `ExportCommand.LibrariesFolder`
  in `Bolt.Export` (IL3000: `Assembly.Location` is empty in a single-file app, and an empty location falls back to the
  app's folder); one added later must carry a `Justification`, and the same reason belongs in this list.
- Two fixes outside `Bolt.Blitz`: `GltfLoader` makes its empty "no bytes" arrays with `new byte[0]` (a fresh array each
  call, so they can still be told apart) instead of `Array.CreateInstance`; and `Window` registers GLFW for windows and
  input by hand (`GlfwWindowing.RegisterPlatform`, `GlfwInput.RegisterPlatform`, from the packages
  `Silk.NET.Windowing.Glfw` and `Silk.NET.Input.Glfw`) before the first window, instead of Silk.NET's scan of the loaded
  assemblies, which trimming cannot see.
- `tests/Bolt.Export.Tests/AotTests.cs` reads the IL of a compiled printed game (Cargo Hill: Types and Data) and fails
  if anything it names carries either mark, since Roslyn does not warn about them. It also walks what `ExportedGame.Run`
  (the exported game's start: settings, the `game` and save folders, the error screen) reaches in Bolt's libraries.
