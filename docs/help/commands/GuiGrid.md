Opens a grid of equal columns. The controls up to `GuiEndGrid` fill it row by row, left to right.

## Parameters

- `columns`: how many columns the grid has, 1 or more.
- `class$`: a class for the theme, such as `"keys"` for keys like `grid.keys.spacing`. Empty for none.

## Things to know

- Close it with `GuiEndGrid`. The grid shares its width equally between its columns, and each control takes its cell's width.
- A grid suits a keypad, a level picker or an inventory.
- Fewer than 1 column stops the program with `GuiGrid needs at least 1 column`. It must be inside `GuiBegin` and `GuiEnd`, or it stops with `Gui commands need GuiBegin first`. A grid still open at `GuiEnd` stops it with `GuiGrid is not closed`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiEndGrid`
- `GuiRow`
- `GuiColumn`
- `GuiButton`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
level = 0
While Not KeyHit(1)
	Cls
	GuiBegin
	GuiPanel "levels", 0, 0, 320, 240, "center"
		GuiLabel "Pick a level", "title"
		GuiGrid 3
			For i = 1 To 9
				If GuiButton(i) Then level = i
			Next
		GuiEndGrid
	GuiEndPanel
	GuiEnd
	If level > 0 Then Text 10, 10, "Level " + level
	Flip
Wend
```
