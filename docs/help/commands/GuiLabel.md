Shows a line of text in the GUI, such as a heading, a score or a hint.

## Parameters

- `text$`: the text to show.
- `class$`: a class for the theme. The built-in themes have `"title"` (larger, semi-bold) and `"muted"` (smaller, grey, for hints and section names). Empty for plain text.

## Things to know

- A label only shows. A click goes through it: a label outside a panel does not make `GuiWantsMouse()` 1, so labels make a good HUD.
- Text wider than its panel is cut off at the panel's edge.
- Outside `GuiBegin` and `GuiEnd` it stops the program with `Gui commands need GuiBegin first`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiButton`
- `GuiPanel`
- `GuiStyle`
- `Text`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
start = MilliSecs()
While Not KeyHit(1)
	seconds = (MilliSecs() - start) / 1000
	Cls
	GuiBegin
	GuiPanel "info", 20, 20, 260, 170
		GuiLabel "Time", "muted"
		GuiLabel seconds + " s", "title"
		GuiLabel "Press Esc to quit."
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
