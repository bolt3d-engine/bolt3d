Opens a column: the controls up to `GuiEndColumn` stack one under another.

## Parameters

- `class$`: a class for the theme, such as `"stats"` for keys like `column.stats.spacing`. Empty for none.

## Things to know

- Close it with `GuiEndColumn`. A panel already stacks its controls, so a column is for a stack inside another block. In a grid it puts several controls in one cell, so two columns in `GuiGrid 2` stand side by side.
- A column is as wide as the room it is given: a grid's cell, or in a row all the width that is left. So in a row, put a column last.
- It must be inside `GuiBegin` and `GuiEnd`, or it stops the program with `Gui commands need GuiBegin first`. A column still open at `GuiEnd` stops it with `GuiColumn is not closed`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiEndColumn`
- `GuiGrid`
- `GuiRow`
- `GuiPanel`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
While Not KeyHit(1)
	Cls
	GuiBegin
	GuiPanel "players", 0, 0, 360, 200, "center"
		GuiGrid 2
			GuiColumn
				GuiLabel "Player 1", "title"
				GuiLabel "Speed 12"
				GuiLabel "Power 8"
			GuiEndColumn
			GuiColumn
				GuiLabel "Player 2", "title"
				GuiLabel "Speed 9"
				GuiLabel "Power 11"
			GuiEndColumn
		GuiEndGrid
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
