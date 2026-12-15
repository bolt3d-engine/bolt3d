Closes the row that `GuiRow` opened. The controls after it stack one under another again.

## Things to know

- Without a block open it stops the program with `GuiEndRow without GuiRow`. When another block is the innermost one open, it stops and names it: `GuiEndRow, but GuiPanel "options" is open`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiRow`
- `GuiEndColumn`
- `GuiEndPanel`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
While Not KeyHit(1)
	Cls
	GuiBegin
	GuiPanel "form", 0, 0, 300, 160, "center"
		GuiRow
			GuiLabel "Side"
			GuiLabel "by side"
		GuiEndRow
		GuiLabel "Under the row"
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
