Shows a progress bar, filled from the left as far as a value from 0 to 1 says.

## Parameters

- `value#`: how full the bar is: 0 empty, 0.5 half, 1 full. Values below 0 or above 1 show as 0 or 1.
- `class$`: a class for the theme, such as `"health"` for keys like `progress.health.fill-color`. Empty for none.

## Things to know

- It only shows. A click goes through it, as through a label.
- For a part of a whole, divide as a float: `GuiProgress Float(found) / total`.
- Outside `GuiBegin` and `GuiEnd` it stops the program with `Gui commands need GuiBegin first`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiSpinner`
- `GuiSlider`
- `GuiLabel`
- `GuiStyle`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
GuiStyle "progress.health.fill-color", "#a4433a"
loaded# = 0
While Not KeyHit(1)
	loaded = loaded + 0.005
	If loaded > 1 Then loaded = 0
	Cls
	GuiBegin
	GuiPanel "bars", 0, 0, 320, 170, "center"
		GuiLabel "Loading", "muted"
		GuiProgress loaded
		GuiLabel "Health", "muted"
		GuiProgress 0.7, "health"
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
