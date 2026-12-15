Opens a scroll region: a box of a fixed height whose contents scroll when they are taller than it.

## Parameters

- `id$`: the region's name, such as `"scores"`. The GUI keeps how far it is scrolled under it.
- `height#`: the region's height, in GUI units. It is as wide as the block around it.
- `class$`: a class for the theme, such as `"log"` for keys like `scroll.log.ground-color`. Empty for none.

## Things to know

- Close it with `GuiEndScroll`. Inside it, controls stack as a column.
- The player scrolls it with the mouse wheel over it, or with its bar: pressed, dragged or clicked. A control that the keys move to is scrolled into sight.
- What is above or below the region is cut off at its edge.
- While the pointer is over it, `GuiWantsMouse()` is 1.
- An empty `id$` stops the program with `GuiScroll needs an id`. It must be inside `GuiBegin` and `GuiEnd`, or it stops with `Gui commands need GuiBegin first`. A region still open at `GuiEnd` stops it with `GuiScroll "<id>" is not closed`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiEndScroll`
- `GuiPanel`
- `GuiLabel`
- `GuiWantsMouse`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
While Not KeyHit(1)
	Cls
	GuiBegin
	GuiPanel "scores", 0, 0, 300, 300, "center"
		GuiLabel "High scores", "title"
		GuiScroll "list", 200
			For i = 1 To 30
				GuiLabel i + ". Player " + i + "   " + (10000 - i * 250)
			Next
		GuiEndScroll
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
