Says whether the keys and the gamepad move between the GUI's controls, or are left to the game.

## Parameters

- `on`: 1 (the default) to let the arrows, Tab, Enter, Space and the gamepad move the focus and press controls; 0 to leave them to the game.

## Things to know

- A menu keeps the default, so the player can use it without the mouse: Tab and Shift+Tab, Up and Down (or the gamepad's d-pad) move the focus; Left and Right move a slider; Enter, Space or the gamepad's first button press.
- A HUD over the game usually sets `GuiKeys 0`, so that the arrows and Space move the player and do not move through the HUD's buttons. The mouse still works. A text field the player clicked still takes typing.
- With `GuiKeys 0`, `GuiBack()` is always 0.
- The setting stays until it is changed. A game that shows a HUD and menus sets it before each `GuiBegin`: `If mode = PLAYING Then GuiKeys 0 Else GuiKeys 1`.
- It works before `Graphics`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiBack`
- `GuiWantsKeys`
- `GuiBegin`
- `GuiButton`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
x = 320
While Not KeyHit(1)
	; The arrows are the game's: the HUD below does not take them.
	x = x + 4 * (KeyDown(205) - KeyDown(203))
	Cls
	Rect x - 10, 300, 20, 20
	GuiKeys 0
	GuiBegin
	GuiPanel "hud", 10, 10, 160, 70, "top-right"
		If GuiButton("Back to middle") Then x = 320
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
