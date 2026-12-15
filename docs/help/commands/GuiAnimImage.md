Shows the frames of an anim image one after another, as a small animation in the GUI.

## Parameters

- `image`: the image, from `LoadAnimImage` or `CreateImage` with several frames.
- `fps#`: how many frames to show a second.
- `class$`: a class for the theme. Images take no theme keys yet. Empty for none.

## Things to know

- The frames are shown at their own size in GUI units, as `GuiImage` shows one. After the last frame it starts again from the first.
- The animation follows the GUI's clock, so it plays at the same speed at any frame rate, as long as it is shown in every frame.
- It only shows. A click goes through it, as through a label.
- A handle that is no image, or an image already freed, stops the program with `Image does not exist`. Outside `GuiBegin` and `GuiEnd` it stops with `Gui commands need GuiBegin first`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiImage`
- `LoadAnimImage`
- `CreateImage`
- `GuiSpinner`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
; Eight frames of a dot going round, drawn by the program.
dots = CreateImage(40, 40, 8)
For f = 0 To 7
	SetBuffer ImageBuffer(dots, f)
	Color 90, 200, 255
	Oval 16 + 14 * Sin(f * 45), 16 - 14 * Cos(f * 45), 8, 8
Next
SetBuffer BackBuffer()
While Not KeyHit(1)
	Cls
	GuiBegin
	GuiPanel "wait", 0, 0, 200, 130, "center"
		GuiLabel "Loading", "muted"
		GuiAnimImage dots, 8
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
