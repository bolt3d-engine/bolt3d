Gives the keys' focus to a control, so Enter, Space and the gamepad's first button press it.

## Parameters

- `id$`: the control's id, as `GuiFocused$()` gives it: its text after the ids of the panels around it, joined by `/`, such as `"levels/Level 3"`. `""` takes the focus away.

## Things to know

- The control takes the focus when it is next drawn: later in this frame if it is drawn after `GuiFocus`, else in the next frame. Called before `GuiBegin`, it takes effect in that frame.
- An id that no control has by the end of the next frame is let go of, without an error, as the focus of a control that is no longer drawn is. Check the id with `GuiFocused$()` if a choice seems not to take it.
- It wins over the focus a newly shown panel gives its first control: a level select can open on the level last played.
- The focus ring shows only after the player used a key, as for a focus the keys gave.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiFocused`
- `GuiKeys`
- `GuiButton`
- `GuiPanel`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
played = 2   ; the level played last
GuiFocus "levels/Level " + played
While Not KeyHit(1)
	Cls
	GuiBegin
	GuiPanel "levels", 0, 0, 300, 220, "center"
		For i = 1 To 3
			If GuiButton("Level " + i) Then played = i
		Next
	GuiEndPanel
	GuiEnd
	Text 20, 440, "Enter starts " + GuiFocused$() + ", last chosen: " + played
	Flip
Wend
```
