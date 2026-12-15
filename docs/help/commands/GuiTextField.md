Shows a one-line text field and gives its new text as the player types.

## Parameters

- `text$`: the text before the field. It is also the field's name in its panel.
- `value$`: the text in the field now.
- `class$`: a class for the theme, such as `"code"` for keys like `textfield.code.font`. Empty for none.

## Returns

The new text: the text given, with what the player typed, deleted or pasted in this frame.

## Things to know

- Give it the text and keep what it gives back: `name$ = GuiTextField$("Name", name$)`.
- A click on the field gives it the keys, and so do Enter and the gamepad's first button while it has the focus; those put the caret at the end of the text, so typing adds to it. Enter or Escape give the keys back.
- While it has the keys, Left, Right, Home and End move the caret; Backspace and Delete remove; Ctrl+A selects all; Ctrl+C, Ctrl+X and Ctrl+V copy, cut and paste (Command on a Mac). A paste keeps only its first line.
- While it has the keys, `GuiWantsKeys()` is 1. A program that quits on Escape asks it first, so that the Escape that leaves the field does not end the game: `If KeyHit(1) > 0 And GuiWantsKeys() = 0 Then End`.
- Characters typed into the field still reach `GetKey` too: the GUI reads them and takes nothing away.
- `bolt run --input` types into the field that has the keys with its `type` lines, and with `key` lines of printable keys (letters, digits, space).
- Outside `GuiBegin` and `GuiEnd` it stops the program with `Gui commands need GuiBegin first`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiWantsKeys`
- `GuiCheckBox`
- `GuiSlider`
- `SetPref`
- `Pref`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
name$ = "Player"
quit = False
While Not quit
	; GuiWantsKeys() answers for the last frame: 1 while the field has the keys.
	If KeyHit(1) > 0 And GuiWantsKeys() = 0 Then quit = True
	Cls
	GuiBegin
	GuiPanel "name", 0, 0, 340, 150, "center"
		name = GuiTextField$("Name", name)
		GuiLabel "Hello, " + name + "!"
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
