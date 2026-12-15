Closes the column that `GuiColumn` opened, so the controls after it go back to the block around it.

## Things to know

- Without a block open it stops the program with `GuiEndColumn without GuiColumn`. When another block is the innermost one open, it stops and names it: `GuiEndColumn, but GuiRow is open`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiColumn`
- `GuiEndGrid`
- `GuiEndPanel`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
While Not KeyHit(1)
	Cls
	GuiBegin
	GuiPanel "pair", 0, 0, 300, 200, "center"
		GuiRow
			GuiLabel "Beside:"
			GuiColumn
				GuiLabel "One"
				GuiLabel "Two"
			GuiEndColumn
		GuiEndRow
		GuiLabel "Under the row", "muted"
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
