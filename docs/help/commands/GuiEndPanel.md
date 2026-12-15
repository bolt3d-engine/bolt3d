Closes the panel that `GuiPanel` opened. The controls after it are no longer in the panel.

## Things to know

- Each `GuiPanel` needs its `GuiEndPanel` in the same frame, after the blocks opened inside the panel are closed.
- Without a block open it stops the program with `GuiEndPanel without GuiPanel`. When another block is open inside the panel, it stops and names that block: `GuiEndPanel, but GuiRow is open`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiPanel`
- `GuiEnd`
- `GuiEndRow`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
While Not KeyHit(1)
	Cls
	GuiBegin
	GuiPanel "left", 20, 20, 200, 120
		GuiLabel "Left panel"
	GuiEndPanel
	GuiPanel "right", 20, 20, 200, 120, "top-right"
		GuiLabel "Right panel"
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
