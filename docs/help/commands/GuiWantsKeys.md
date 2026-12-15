Tells whether the GUI is using the keys, so that the game leaves them alone.

## Returns

1 when, at the last `GuiEnd`, a text field had the keys or let them go on Enter or Escape, or a key or the gamepad moved the focus or acted on a control, or `GuiBack()` gave 1 in that frame. Otherwise 0. A key counts in the frame the GUI used it, so an Escape that arrives after the program's `KeyHit(1)` and is taken by the GUI's `GuiBegin` is still the GUI's when `KeyHit(1)` reads it in the next frame.

## Things to know

- Ask it before the game acts on a key. Above all, a program that quits on Escape asks it first: while a text field has the keys, Escape leaves the field, and the program should not end. `If KeyHit(1) > 0 And GuiWantsKeys() = 0 Then End`.
- Read the key once a frame, before `GuiBegin`, and ask `GuiWantsKeys()` there too. It answers for the last frame's GUI, which is the one the player was typing into.
- It answers for the last `GuiEnd`. Before the first `GuiEnd` it is 0. It counts only while that `GuiEnd` was in this frame or the last (since the `Flip` before last): once a frame without `GuiBegin` has passed, it is 0, and a GUI shown again gives 0 until its first `GuiEnd`.
- Draw a GUI every frame while it is shown, between every two `Flip`s. A frame without `GuiBegin` counts as the GUI hidden: a GUI drawn only every other frame gets 0 here before its `GuiBegin` on the frames it is drawn, and loses the clicks and keys of the frames it is not.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiWantsMouse`
- `GuiTextField`
- `GuiKeys`
- `KeyHit`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
note$ = ""
x = 320
quit = False
While Not quit
	esc = KeyHit(1) > 0
	If esc And GuiWantsKeys() = 0 Then quit = True
	; The arrows move the square, but not while the field has the keys.
	If GuiWantsKeys() = 0 Then x = x + 4 * (KeyDown(205) - KeyDown(203))
	Cls
	Rect x - 10, 300, 20, 20
	GuiKeys 0
	GuiBegin
	GuiPanel "note", 10, 10, 320, 120
		note = GuiTextField$("Note", note)
		GuiLabel "Click the field to type; Esc leaves it.", "muted"
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
