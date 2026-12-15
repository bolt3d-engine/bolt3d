Shows a check box, ticked or not, and gives its new value when the player clicks it.

## Parameters

- `text$`: the text beside the box. It is also the check box's name in its panel.
- `value`: whether the box is ticked now: 0 for not ticked, anything else for ticked.
- `class$`: a class for the theme, such as `"small"` for keys like `checkbox.small.font`. Empty for none.

## Returns

The new value, 1 or 0: the value given, or the other one in the frame the player clicks the box, or presses Enter or Space (or the gamepad's first button) while it has the focus.

## Things to know

- Give it the value and keep what it gives back: `grid = GuiCheckBox("Show grid", grid)`. A setting kept with `SetPref` works the same way: `SetPref "grid", GuiCheckBox("Show grid", PrefInt("grid"))`.
- A click does not give a check box the keyboard focus. Only the keys and the gamepad do.
- A theme's `checkbox.sound` is played when the box is clicked.
- Outside `GuiBegin` and `GuiEnd` it stops the program with `Gui commands need GuiBegin first`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiSlider`
- `GuiButton`
- `GuiTextField`
- `SetPref`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
grid = 1
While Not KeyHit(1)
	Cls
	If grid
		Color 60, 60, 70
		For x = 0 To 640 Step 32 : Line x, 0, x, 480 : Next
		For y = 0 To 480 Step 32 : Line 0, y, 640, y : Next
	EndIf
	GuiBegin
	GuiPanel "view", 20, 20, 220, 90
		grid = GuiCheckBox("Show grid", grid)
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
