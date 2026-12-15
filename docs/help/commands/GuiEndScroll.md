Closes the scroll region that `GuiScroll` opened, so the controls after it go back to the block around it.

## Things to know

- Without a block open it stops the program with `GuiEndScroll without GuiScroll`. When another block is the innermost one open, it stops and names it: `GuiEndScroll, but GuiRow is open`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiScroll`
- `GuiEndPanel`
- `GuiEndRow`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
While Not KeyHit(1)
	Cls
	GuiBegin
	GuiPanel "help", 0, 0, 300, 280, "center"
		GuiScroll "lines", 160
			For i = 1 To 20
				GuiLabel "Line " + i
			Next
		GuiEndScroll
		GuiLabel "Under the region", "muted"
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
