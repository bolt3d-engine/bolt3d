# How Bolt differs from Blitz3D

Bolt runs Blitz BASIC programs the way Blitz3D 1.98 does, and its tests compare the two on the same programs. This page
lists what is still different, so that a program that behaves differently here is not a surprise.

**The policy.**

1. **Documented behaviour is matched.** What Blitz3D's manual describes (or plainly intends), Bolt does the same way; a
   difference there is a bug.
2. **The compiler is lenient.** Syntax that real Blitz3D's compiler accepts with a well-defined result is accepted
   here with the same result, even where the manual does not document it. These cases are listed under
   [Undocumented but tolerated](#undocumented-but-tolerated). A `--strict` mode that rejects them is planned for a
   future version; it is not available yet.
3. **Runtime memory accidents are not imitated.** Code that only works on real Blitz3D because an invalid memory access
   happens not to crash stops here with a Blitz runtime error. These cases are listed under
   [Where real Blitz3D tolerates invalid code](#where-real-blitz3d-tolerates-invalid-code), each with the fix to make in
   the program.

## Display

- **Always a window.** Every `Graphics` mode opens a window; mode 0 (fullscreen in Blitz3D's release builds) and modes
  1 and 3 are windows too. The window cannot be resized by the user.
- **A fixed list of modes.** `CountGfxModes` and the commands that read the list report the same modes on every
  machine: 640x480, 800x600, 1024x768, 1280x720 and 1920x1080, each at 16 and 32 bits. `Graphics` accepts any size from
  1 to 16384 a side (and no more than the graphics card's largest texture); `GraphicsDepth()` is always 32.
- **Front and back buffer are one surface.** As in Blitz3D's windowed mode, `FrontBuffer()` and `BackBuffer()` show the
  same pixels; `Flip` presents and waits, it copies nothing.
- **60 frames a second.** `Flip` and `VWait` wait for the next tick of a 60 Hz clock, whatever the monitor's rate.
  `bolt run --refresh <hz>` changes the rate; `--refresh 0` follows the monitor instead.
- **Scaled desktops.** On a desktop scaled above 100 %, the window is the program's size in logical pixels and the
  display is stretched to it with nearest filtering (no blur; some rows and columns are doubled).
- **Gamma.** `SetGamma` stores its values (`GammaRed` and the others read them back) but has no visible effect.
- **Video memory.** `TotalVidMem()` and `AvailVidMem()` always answer 256 MB.
- **3D queries.** `GfxMode3D`, `GfxMode3DExists` and `Windowed3D` answer as for 2D modes.

## 3D

- **`Graphics3D` opens a window** like `Graphics`, in every mode, with the back buffer current as in Blitz3D.
  `RenderWorld` always renders into the back buffer, whatever `SetBuffer` chose, as in Blitz3D (whose manual says
  rendering to other buffers is not supported); 2D drawn after it lands on top.
- **Pictures are not Blitz3D's.** The world is drawn by a modern renderer with Blitz3D's formulas; colours and edges
  can differ by a few levels or pixels. Numbers a program reads back (positions, angles, projected points and so on)
  are Blitz3D's exactly.
- **Compatibility mode** (on by default) keeps two Blitz3D limits that change what a program reads or how bright a
  scene is: textures stretched up to power-of-two sizes, and at most 8 lights. `bolt run --no-compat-3d` turns both
  off (textures keep their size, up to 32 lights). `bolt run --pixel-lighting` lights per pixel instead of per vertex.
- **`AntiAlias`** turns real multisampling on or off.
- **Kept, doing nothing:** `HWMultiTex`, `Dither` and `WBuffer`. In debug mode each writes
  `<Command> has no effect in Bolt` to the debug log (standard error with `bolt run`) the first time it is used in a
  run.
- **Driver queries.** `HWTexUnits()` answers 8 and `GfxDriverCaps3D()` answers 100 ("standard" operations) on every
  machine. Real Blitz3D 1.98 answered 8 and 110 on the reference machine; 110 means cube maps are supported, which
  Bolt does not have yet.
- **3D before `Graphics3D`.** A 3D command run without a 3D display (before `Graphics3D`, or after `Graphics` or
  `EndGraphics` closed it) stops with `3D Graphics mode not set`, in release mode too. Blitz3D's release build crashes
  for most such commands and lets a few (such as `CreateCube`) run by accident. Entity handles from before `Graphics`,
  `Graphics3D`, `EndGraphics` or `ClearWorld` stop with `Entity does not exist`, as in Blitz3D's debug build.

## Program lifetime

- **The close prompt** set with `AppTitle title$, prompt$` is drawn inside the window (the question and "Y / N") rather
  than in a message box. Y or Enter quits; N or Esc goes back to the program, with the display restored.
- **"Program has ended".** In debug mode (`bolt run` without `--release`) a program that runs off its end prints
  "Program has ended" in the window and waits for a key, as Blitz3D's debugger does. `End` closes at once.
- **Closing the window always ends the program**, at its next command that touches the window (after the close prompt,
  if one is set). Ctrl+C in the console ends it without the prompt.

## Text

- **The default font** (Blitz3D's bitmap Courier, 13 pixels high, 8 wide) is reproduced exactly.
- **TrueType fonts** (`LoadFont`) are drawn by Bolt's own rasteriser, without hinting: a single glyph may sit up to 2-3
  pixels away from where Windows puts it; strings stay within about 1 pixel per character of Blitz3D's.
- **`FontWidth()`** is the widest advance of the font's 256 characters. Blitz3D returns a Windows metric that is far
  wider for TrueType fonts (Arial 24: 56 there, 21 here).
- **Large fonts.** `LoadFont` heights above 200 pixels are drawn at 200 (and `FontHeight` says 200).
- **Unknown families** fall back to Arial at the asked height, as Windows substitutes a face.
  Windows does not always pick Arial: `LoadFont("blitz")` gives an 8x13 bitmap face there, so a program that
  relies on such a name looks different here (pxGUI's Font Image Creator does).
- **Tahoma widths.** At size 20 a 30-character sentence measures 171 pixels here and 194 in Blitz3D; Tahoma bold
  has the same widths but thicker stems (3 pixels against 2), because Windows hints the glyphs.
- **Arial 48 and Tahoma** come out 1-2 pixels per em smaller than in Blitz3D, which renders them at a slightly larger
  size than its own height rule gives.

## Images and pixels

- **Colour-keyed only.** Images have a mask colour (black by default); alpha in loaded files is ignored.
- **Size limits.** An image of more than 2^28 pixels (all frames together), more than 2^20 frames, or larger than one
  texture of the graphics card cannot be made: `CreateImage`, `LoadImage` and `LoadAnimImage` give 0.
- **Locks are hints.** Every pixel command works with or without `LockBuffer`; in Blitz3D the fast commands outside a
  lock read garbage or crash.

## Undocumented but tolerated

Accepted as real Blitz3D accepts them, with the same result (a future `--strict` mode will reject them):

- **`Field name = value` in a Type.** The manual documents only `Field variable`; real Blitz3D also accepts a value
  after it and silently ignores it. Bolt accepts it and ignores the value too: the field starts at 0, 0.0, "" or Null
  after `New`, as every field does. To set a starting value, assign the field after `New`.
  The value is still compiled, in the main program's scope and before the functions exist, exactly as in Blitz3D:
  a call to one of the program's own functions in it is "Function not found", and an unknown name in it becomes a
  main-program variable. `Field v[3] = 1` is an error.

## Where real Blitz3D tolerates invalid code

- **Fast pixel coordinates outside the buffer.** The manual requires valid coordinates for `ReadPixelFast`,
  `WritePixelFast` and `CopyPixelFast` (otherwise "you will end up reading garbage values" or overwrite other memory).
  Real Blitz3D reads or writes whatever memory the coordinates land on: one past the end of a row is the first pixel of
  the next row. Bolt stops with **"Pixel out of range"**. The examples `LockBuffer.bb` and `ReadPixelFast.bb` in
  Blitz3D's own help are off by one (`For x = 1 To 640` on a 640-wide screen; `For x = 0 To GraphicsWidth()`) and
  therefore stop here. The fix in the program: `For x = 0 To 639` (or `To GraphicsWidth() - 1`).

## Errors

- **Checks are always on.** Bad image, font, buffer, entity, texture and brush handles, frame numbers, array
  subscripts and fast pixel coordinates stop the program with Blitz3D's debug-mode messages (`Image does not exist`,
  `Image frame out of range`, `Buffer does not exist`, `Font does not exist`, `Entity does not exist`,
  `Parent entity does not exist`, `Entity is not a model` and the like, `Texture does not exist`,
  `Brush does not exist`, `3D Graphics mode not set`, `Array index out of bounds`, `Pixel out of range`), in release
  mode too. Blitz3D's release builds skip these checks and crash or misbehave instead.
- **Messages of Bolt's own,** where Blitz3D crashes, hangs or has no message:
  - `Memory access violation`: an image transform (`ScaleImage`, `ResizeImage`, `RotateImage`, `TFormImage`) whose
    result is empty (a zero scale) or too big; a negative `Dim` size; a freed or invalid timer handle.
  - `Out of memory`: a string longer than 256 MB, a file read of a length that cannot be allocated, a huge bank.
  - `Illegal bank size`: `CreateBank` or `ResizeBank` with a negative size.
  - `Illegal buffer size`: `CopyStream` with a buffer size below 1 or above 1 MB.
  - `Timer frequency must be positive`: `CreateTimer` with 0 or less.
  - `Too many objects of one Type (no room left in the list's order)`: an extreme number of `Insert` operations.
  - `This command needs a window`: a graphics command run on a host without a window (tests and tools only).
  - `Surface does not exist`: a bad surface handle (Blitz3D does not check surfaces).
  - `ExecFile is not supported`.
  - `Stack overflow!` (Blitz3D's own text) for runaway recursion or more than a million pending `Gosub`s, where Blitz3D
    crashes.
- **Compile errors** are found at the same line as Blitz3D's, but a few are worded differently (for example a `Next`
  without `For` inside an unclosed `If` reports the missing `EndIf`; unbalanced brackets report `Expecting ')'` at the
  end of the expression instead of `Mismatched brackets`).

## Not implemented

Most 3D commands (milestone 2 brings them in; models loaded from files, animation, collisions and picking, terrain,
sprites, planes, mirrors and 3D sound come later: [`reports/m2-command-scope.md`](reports/m2-command-scope.md)), audio,
networking, movies (`OpenMovie` and the others), `CallDLL` and DirectInput switches. Programs that use them still
compile; they stop with `Command 'LoadMesh' is not implemented yet` (with the command's name) at the first such call.
`bolt check program.bb` lists them in advance. The full list is in
[`reports/command-coverage.md`](reports/command-coverage.md).

## Language

- **Compiled to .NET expression trees.** The program is compiled once when loaded and runs at native speed; only one
  Blitz program runs at a time in one process.
- **Debug mode costs.** Debug mode (the default for `bolt run`) keeps every statement's position for errors and the
  debugger, and checks each array subscript as Blitz3D's debugger does; `--release` runs faster and still stops with
  the same error for a bad subscript. The output is the same.
- **Three details of Blitz3D's tokenizer are matched** so that programs read the same: a string with no closing quote
  loses its last character (`Print "abc` prints `ab`); two-word keywords take exactly one space or tab between the words
  (`End If`, but `End  If` is two words); a lone carriage return is a blank, not a line end.
