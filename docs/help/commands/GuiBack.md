Tells whether the player asked to go back in this frame, with Escape or the gamepad.

## Returns

1 in a frame where the player pressed Escape, or the gamepad's second button, while the GUI was shown. Otherwise 0. While a text field has the keys, Escape leaves the field instead, and `GuiBack()` is 0.

## Things to know

- Ask it after the panels of a screen, to leave that screen: `If GuiBack() Then mode = TITLE`.
- It answers for this frame's GUI, from `GuiBegin` on.
- A GUI that has just appeared takes no key presses in its first frame. So the Escape that opens a pause menu does not also close it at once.
- With `GuiKeys 0` it is always 0.
- Once it has given 1, `GuiWantsKeys()` is 1 for that frame, so a `KeyHit(1)` that reads the same Escape a frame later does not act on it again.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiKeys`
- `GuiWantsKeys`
- `GuiButton`
- `KeyHit`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
options = False
quit = False
While Not quit
	Cls
	GuiBegin
	If options
		GuiPanel "options", 0, 0, 300, 140, "center"
			GuiLabel "Options", "title"
			GuiLabel "Esc goes back.", "muted"
		GuiEndPanel
	Else
		GuiPanel "title", 0, 0, 260, 170, "center"
			If GuiButton("Options", "primary") Then options = True
			If GuiButton("Quit") Then quit = True
		GuiEndPanel
	EndIf
	GuiEnd
	If GuiBack()
		If options Then options = False Else quit = True
	EndIf
	Flip
Wend
```
