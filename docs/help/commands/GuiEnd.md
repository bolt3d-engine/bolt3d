Ends the GUI's frame and draws the GUI into the back buffer, over what the frame drew before it.

## Things to know

- Call it after the last control of the frame and before `Flip`.
- Every block opened since `GuiBegin` must be closed first. A block still open stops the program and names it: `GuiPanel "options" is not closed`, or `GuiRow is not closed` for a block without an id.
- `GuiEnd` without `GuiBegin` stops the program with `GuiEnd without GuiBegin`.
- What is drawn after `GuiEnd` goes over the GUI.
- `GuiWantsMouse()`, `GuiWantsKeys()` and `GuiBack()` answer for the last `GuiEnd`.
- A theme image that cannot be loaded stops the program here, naming its key and its file: `Theme key "panel.image": the image "<path>" could not be loaded.`, followed by the reason.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiBegin`
- `GuiWantsMouse`
- `GuiWantsKeys`
- `GuiBack`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
While Not KeyHit(1)
	Cls
	GuiBegin
	GuiPanel "info", 20, 20, 240, 110
		GuiLabel "Score", "muted"
		GuiLabel "1200", "title"
	GuiEndPanel
	GuiEnd
	; Drawn after GuiEnd, so it is on top of the panel.
	Text 40, 120, "on top"
	Flip
Wend
```
