Opens a panel: a box at a place on the screen, whose controls stack one under another until `GuiEndPanel`.

## Parameters

- `id$`: the panel's name, such as `"options"`. The GUI keeps the state of the panel's controls (which one has the focus, what a text field is editing) under it, so give each panel shown at the same time a name of its own.
- `x#`: how far across from the anchor's point the panel is, in GUI units.
- `y#`: how far down from the anchor's point the panel is, in GUI units.
- `w#`: the panel's width, in GUI units.
- `h#`: the panel's height, in GUI units.
- `anchor$`: which point of the screen `x#` and `y#` measure from: `"top-left"` (the default), `"top"`, `"top-right"`, `"left"`, `"center"`, `"right"`, `"bottom-left"`, `"bottom"` or `"bottom-right"`, in any case.
- `class$`: a class for the theme, such as `"hud"` for keys like `panel.hud.color`. Empty for none.

## Things to know

- Close it with `GuiEndPanel`. Inside it, controls stack as a column, each as wide as the panel's inside.
- From the right and bottom anchors, `x#` and `y#` measure inward: `GuiPanel "pause", 10, 10, 100, 60, "top-right"` is 10 units from the top and the right edge. With `"center"`, 0 and 0 put the panel in the middle of the screen.
- GUI units are pixels of a picture 720 pixels high. In a 1920 x 1080 window a panel 300 units wide is 450 pixels wide; in a window 720 pixels high or less, units are pixels.
- The panel keeps its size. What does not fit in it is cut off at its edge; a `GuiScroll` inside it holds a long list.
- While the pointer is over a panel, `GuiWantsMouse()` is 1.
- An empty `id$` stops the program with `GuiPanel needs an id`. An anchor not in the list stops it with `Unknown anchor "<text>": use top-left, top, top-right, left, center, right, bottom-left, bottom or bottom-right`. A panel still open at `GuiEnd` stops it with `GuiPanel "<id>" is not closed`. Outside `GuiBegin` and `GuiEnd` it stops with `Gui commands need GuiBegin first`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiEndPanel`
- `GuiBegin`
- `GuiRow`
- `GuiScroll`
- `GuiWantsMouse`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
While Not KeyHit(1)
	Cls
	GuiBegin
	GuiPanel "menu", 0, 0, 240, 200, "center"
		GuiLabel "Main menu", "title"
		GuiButton("Play", "primary")
		GuiButton("Quit")
	GuiEndPanel
	GuiPanel "corner", 10, 10, 150, 70, "bottom-right"
		GuiLabel "Version 1.0", "muted"
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
