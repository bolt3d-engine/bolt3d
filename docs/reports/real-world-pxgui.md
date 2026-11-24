# Real-world test: pxGUI

## What pxGUI is and why it was used

pxGUI (https://github.com/mscansian/b3d-pxGUI, LGPLv3, by Matheus Cansian) is a small GUI library for Blitz3D: text and
password fields, buttons, check boxes, progress bars, labels and images, drawn with bitmap fonts and skin images, plus four
example programs and a tool that turns a Windows font into a pxGUI font image. Nobody on this project wrote it, it was
written for real Blitz3D and never for us, and it uses a wide slice of the 2D command set (images, anim images, masks,
resizing, buffers, `SaveBuffer`, fonts, `Text`, keyboard and mouse input, files) and of the language (types, `Each`,
`Select`, `Goto` into a loop, default parameters, implicit string/number conversions, Include across folders). That makes
it a fair test of whether the compiler and runtime are ready for other people's code.

The library is not part of this repository (it is cloned, git-ignored, at `External/b3d-pxGUI`). The tests that use it
copy it to a temporary folder and are skipped when it is absent.

## The programs

"Pixels differing" compares a screenshot of each example taken on real Blitz3D 1.98 and on ours, after the same number of
frames with no input (details below). All differences are explained under "What still differs".

| Program | Compiles on real Blitz3D | Compiles here | Runs here | Pixels differing from real Blitz3D |
|---|---|---|---|---|
| `pxGUI.bb` (the library) | yes | yes (after fix 1) | yes (nothing to show) | - |
| `gui.bb` (`Include "pxGUI.bb"`) | yes | yes | yes (nothing to show) | - |
| `Examples/Example 1.bb` (form, 300x430) | yes | yes | yes | 1653, all in the "Frames Per Second" bar and number (timing) |
| `Examples/Example 2.bb` (menus, 300x280) | yes | yes | yes | **0** |
| `Examples/Performance Test.bb` (90 fields, 640x480) | yes | yes | yes | 70, all in the "FPS" and "Time to load" numbers (timing) |
| `Examples/Virtual Font Example.bb` (640x480) | yes | yes | yes | 882, all in the line "It tooks N milliseconds" (timing); the first line is identical |
| `Tools/FontCreator/Font Image Creator.bb` (320x240) | yes | yes | yes | 585, all in the Tahoma 20 bold preview line (font rasterising) |
| `example.bb` (outdated) | no: "Function 'px_dropdown' not found" (line 5) | no: same message, same line | - | - |

Before the fix every program failed to compile here (all of them include `pxGUI.bb`). After it, every program that real
Blitz3D compiles also compiles and runs here. The only command any of them names that this milestone lacks is
`PlaySound` (audio); pxGUI calls it only when a program attached sounds with `PX_SetSounds`, which none of the bundled
programs does.

Each example was also run unchanged in a real window by a smoke test (`tests/Bolt.Blitz.SmokeTests/PxGuiTests.cs`) that
plays a user's mouse moves, clicks and keys: typing into the password field, copying it to the text field and clearing
both with the buttons, disabling the form with a check box and closing with the Close button (Example 1); opening the high
scores and going back, typing a nickname (which enables Play), playing until the progress bar's "Loading Error!" and
exiting with its button (Example 2); pausing with Space and going on, deleting a character with Backspace (Performance
Test); drawing with the two fonts made at run time (Virtual Font Example); and replacing the font name, pressing the button
and saving the font image (Font Image Creator, which writes a 1128x16 BMP). All five run without a runtime error and end
cleanly. pxGUI has no drop-down gadget; only the outdated `example.bb` names one.

## Findings

### Defects in our compiler or runtime (fixed)

1. **A `Field` written with a value.** `pxGUI.bb` line 37 says `Field Enabled% = False` (and eleven more like it, among
   them `Field Show%=1`). Real Blitz3D compiles this and ignores the value: a new object's fields are 0, "" and 0.0 all the
   same, so `Show` starts at 0 even though the author wrote 1 (harmless here: every gadget constructor sets `Show = 1`).
   We stopped with a syntax error. The manual only documents `Field variable`, but Blitz3D's parser reads a field exactly
   like a `Local` (`parseVarDecl`), and the owner's rule is that what real Blitz3D compiles with a fixed result we compile
   with the same result. Probes on real Blitz3D showed what it does with the ignored value, and we now do the same: it is
   compiled as an expression of the main program, converted to the field's type (`Field a% = "text"` is fine,
   `Field p.T = 5` is "Illegal type conversion"), at the moment Blitz3D checks the types, which is after the constants and
   before the functions and any statement. So a constant declared anywhere may be used; a command call such as `Rand(3)`
   is compiled but never run; a user function is "Function 'f' not found"; an unknown name quietly becomes an integer
   local of the main program (so a later `Global` of that name is "Duplicate variable name", even if it is written above
   the Type); `Field v[3] = 1` is "Expecting 'Field' or 'End Type'"; errors are reported at the field's name. The grammar
   place is marked `lenient: accepted as in Blitz3D`. Tests: `TypeTests` (field values; their compile errors are checked
   against real Blitz3D when `BOLT_ORACLE=1`) and a parser text test.

No other incompatibility turned up. In particular `Example 2`, which exercises labels, images (including a JPEG with a
mask colour), progress bars, hidden gadgets and the bitmap fonts, matches real Blitz3D pixel for pixel.

### Undocumented Blitz3D behaviour pxGUI relies on (tolerated in lenient mode)

- **`Field name = value`** (fix 1 above): accepted and the value ignored, as in Blitz3D. A future strict mode would reject
  it. No patched copy of pxGUI is needed any more.
- **Font substitution for an unknown family** (not tolerated; a remaining difference, see below): the Font Image Creator
  calls `LoadFont("blitz")`, a family that does not exist. Windows' font mapper then substitutes a face of its choosing
  (on this machine a bitmap face 8 pixels wide and 13 high); we substitute Arial. The manual says nothing about unknown
  names. Not changed.

### Problems in pxGUI itself

- `example.bb` calls `PX_DropDown` and `PX_AddItem`, which the library does not have: real Blitz3D rejects it too
  ("Function 'px_dropdown' not found"), and so do we, on the same line.
- `PX_Button`'s default caption is `"Botão"` (Latin-1 `ã`, code 227). `PX_Write` refuses any character above code 126 and
  calls `RuntimeError`, so a button created without a caption stops the program with "Characterer ã (227) is Not
  suportet by this font" on real Blitz3D and here alike. The examples always pass a caption.
- The `Field ... = value` lines suggest the author expected the values to be used (`Show%=1`); Blitz3D ignores them.
- Example 1 and the Performance Test compute `1000/(MilliSecs()-LastFrame)`: two frames in the same millisecond would be
  an integer division by zero. It does not happen at 60 frames per second (Flip waits for the next frame on both).
- `PX_TimingEnd` subtracts the wrong values and never delays; no example uses it.

## How the screens were compared

For each example a copy was made outside the repository in which only the main loop changed: `While Not KeyHit(…)`
became a loop of a fixed number of frames (60; 3 for the Performance Test, which real Blitz3D draws at about one frame a
second on this machine), and after the loop `SaveBuffer(BackBuffer(),"…bmp") : End` (every example draws to the back
buffer and flips). The copy ran on real Blitz3D through the oracle tool, which can now copy a folder of files and run the
program in a subfolder of it (`BlitzOracle --files <folder> --in Examples program.bb`, so `Include "../pxGUI.bb"` and
`PX_SetRoot("../")` work), and here with `bolt run --no-wait` from the program's folder. The two BMP files were compared
pixel by pixel, and both images were looked at side by side. Running the unmodified library and a copy with the
`= value` parts deleted gave the same screens on real Blitz3D (apart from the timing numbers), which confirms that Blitz3D
ignores the values.

## What still differs, and why

- **Timing.** Example 1 shows its frame rate as a number and a bar, the Performance Test shows "FPS" and "Time to load",
  the Virtual Font Example shows how long making its fonts took. Real Blitz3D runs these examples slowly on this machine
  (Example 1 at about 7 frames per second, the Performance Test at under one; its 16-bit windowed DirectDraw path is
  emulated on modern Windows), we run them at 58-60, so those numbers and the bar differ. Nothing else on those screens
  does.
- **TrueType text.** The Font Image Creator's preview line uses `LoadFont("Tahoma",20,1)`. Windows draws Tahoma Bold with
  hinting (2-pixel stems); our rasteriser is unhinted and draws 3-pixel stems. The string widths agree (226 pixels on
  both) and the text is in the same place: this is the known, accepted limit.
- **Small TrueType text and the font tool's output.** After its loop the Font Image Creator draws the characters of the
  new font with the font from `LoadFont("blitz")`. Two things differ there, neither visible in the screenshots above:
  Windows substitutes a different face than we do for the unknown name, and our 12-pixel monochrome rendering of Arial
  (our substitute, and also what `LoadFont("Arial",12)` gives) loses thin strokes, so several glyphs come out broken
  where Windows' hinted rendering is clean. So the font image the tool saves here is not usable, while it is on real
  Blitz3D. Both are in the font layer, which this work did not change; they are listed for the owner.
- **Metrics of Tahoma regular.** Not used by pxGUI's screens, but found on the way: `StringWidth` with
  `LoadFont("Tahoma",20)` is 171 here and 194 on real Blitz3D for the font tool's sentence (single glyphs one or two
  pixels narrower); the bold face agrees exactly.
- **Compile error columns.** For `example.bb` real Blitz3D reports column 1 (the statement), we report column 6 (the call):
  the same, known difference in where an error inside a statement is reported as listed for the bundled examples.

## What this says about readiness for other people's code

A library and five programs written by someone else for real Blitz3D, never adapted to this project, needed one
compiler fix (an undocumented but accepted syntax) and then compiled, ran and behaved like the original: every screen
matches real Blitz3D except where it shows a timing number or TrueType text, and every interactive path tried (fields,
buttons, check boxes, hiding and showing gadgets, run-time fonts, saving a BMP) works. The weak spot this test found is
text: small or bold TrueType fonts rasterised without hinting, and the choice of substitute face for an unknown font name.
Programs that use Blitz's default font or bitmap fonts (as pxGUI itself does) look the same as on Blitz3D.
