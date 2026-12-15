Closes the grid that `GuiGrid` opened, so the controls after it go back to the block around it.

## Things to know

- Without a block open it stops the program with `GuiEndGrid without GuiGrid`. When another block is the innermost one open, it stops and names it: `GuiEndGrid, but GuiRow is open`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiGrid`
- `GuiEndRow`
- `GuiEndPanel`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
While Not KeyHit(1)
	Cls
	GuiBegin
	GuiPanel "colours", 0, 0, 320, 200, "center"
		GuiGrid 2
			GuiLabel "Red"
			GuiLabel "Green"
			GuiLabel "Blue"
			GuiLabel "Yellow"
		GuiEndGrid
		GuiLabel "Under the grid", "muted"
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
