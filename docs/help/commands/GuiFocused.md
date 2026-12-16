Tells which control has the keys' focus: the one Enter, Space and the gamepad's first button press.

## Returns

The id of the focused control, or `""` when none has the focus. A control's id is its text after the ids of the panels around it, joined by `/`: the button `"Level 3"` in the panel `"levels"` is `"levels/Level 3"`, and in a panel `"audio"` inside `"options"` a slider `"Volume"` is `"options/audio/Volume"`. The same text again in one frame gets `#2`, `#3` and so on (`"levels/Play#2"`). A part of the text after `##` is not shown but is part of the id: `GuiButton("Play##3")` shows `Play` and has the id `"levels/Play##3"`, so a program gives buttons with the same words ids of their own.

## Things to know

- Rows, columns, grids and scroll regions add nothing to the id: only panels do.
- A panel shown for the first time gives its first control the focus at `GuiEnd` (with `GuiKeys 1`, the default), and the keys move the focus at `GuiBegin`. So ask it after `GuiEnd` for the frame just drawn, or before the next `GuiBegin`.
- Use it to show something about the focused choice: the blurb of the highlighted level, the price of the selected part. A click does not give a button the focus, so with the mouse it is usually `""` or the last control the keys chose; read `GuiWantsMouse()` or the controls' answers for what the mouse does.
- It is `""` once a frame without `GuiBegin` has passed: a GUI that is not shown has no focus.
- `GuiFocus id$` sets it.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiFocus`
- `GuiKeys`
- `GuiButton`
- `GuiPanel`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
Dim blurb$(3)
blurb(1) = "A gentle slope to learn the controls."
blurb(2) = "Narrow bridges over the water."
blurb(3) = "The tower, in the wind."
While Not KeyHit(1)
	Cls
	GuiBegin
	GuiPanel "levels", 0, 0, 300, 220, "center"
		For i = 1 To 3
			If GuiButton("Level " + i) Then Print "Start level " + i
		Next
	GuiEndPanel
	GuiEnd
	; Up and Down choose: the panel opened with Level 1 focused.
	Select GuiFocused$()
		Case "levels/Level 1" : Text 20, 440, blurb(1)
		Case "levels/Level 2" : Text 20, 440, blurb(2)
		Case "levels/Level 3" : Text 20, 440, blurb(3)
	End Select
	Flip
Wend
```
