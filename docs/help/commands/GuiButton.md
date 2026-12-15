Shows a button and tells whether the player pressed it in this frame.

## Parameters

- `text$`: the text on the button. It is also the button's name in its panel. Buttons with the same text in one panel are told apart by their order; different text, or text after `##`, keeps each button's state when buttons come and go. Text after `##` is part of the name but not shown: `"Play##2"` shows "Play".
- `class$`: a class for the theme. The built-in themes have `"primary"` (in the accent colour, for the main choice) and `"danger"` (brick red, for Quit or Delete). Empty for a plain button.

## Returns

1 in the frame the button is pressed, otherwise 0. A click presses it when the mouse button goes up over it. With the keys, Enter or Space presses the button that has the focus, and so does the gamepad's first button.

## Things to know

- Use it in an `If`: `If GuiButton("Play") Then mode = PLAYING`.
- A click does not give a button the keyboard focus, so a HUD button clicked once is not pressed again by the game's Space. Only the keys and the gamepad move the focus to a button.
- A theme's `button.sound` is played when the button is pressed (see the [menus and settings guide](../guides/menus-and-settings.md)).
- Outside `GuiBegin` and `GuiEnd` it stops the program with `Gui commands need GuiBegin first`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiCheckBox`
- `GuiLabel`
- `GuiBack`
- `GuiKeys`
- `GuiStyle`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
message$ = "Pick one."
quit = False
While Not quit
	Cls
	Text 10, 10, message
	GuiBegin
	GuiPanel "menu", 0, 0, 240, 200, "center"
		If GuiButton("Start", "primary") Then message = "Start was pressed."
		If GuiButton("Options") Then message = "Options was pressed."
		If GuiButton("Quit", "danger") Then quit = True
	GuiEndPanel
	GuiEnd
	Flip
	If KeyHit(1) Then quit = True
Wend
```
