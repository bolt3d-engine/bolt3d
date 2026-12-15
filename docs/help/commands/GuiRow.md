Opens a row: the controls up to `GuiEndRow` sit side by side instead of one under another.

## Parameters

- `class$`: a class for the theme, such as `"tools"` for keys like `row.tools.spacing`. Empty for none.

## Things to know

- Close it with `GuiEndRow`. Each control in a row takes the width it needs, and the row is as tall as its tallest control.
- A row is a good home for buttons such as Back and Save under a form.
- It must be inside `GuiBegin` and `GuiEnd`, or it stops the program with `Gui commands need GuiBegin first`. A row still open at `GuiEnd` stops it with `GuiRow is not closed`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiEndRow`
- `GuiColumn`
- `GuiGrid`
- `GuiPanel`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
level = 1
While Not KeyHit(1)
	Cls
	GuiBegin
	GuiPanel "level", 0, 0, 300, 140, "center"
		GuiLabel "Level " + level
		GuiRow
			If GuiButton("Back") And level > 1 Then level = level - 1
			If GuiButton("Next", "primary") Then level = level + 1
		GuiEndRow
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
