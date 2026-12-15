Shows a turning busy sign, for a wait whose length the program does not know.

## Parameters

- `class$`: a class for the theme, such as `"big"` for keys like `spinner.big.font`. Empty for none.

## Things to know

- It turns by itself with time, as long as it is shown in every frame.
- It only shows. A click goes through it, as through a label.
- For a wait whose length the program knows, `GuiProgress` shows how far it has got.
- Outside `GuiBegin` and `GuiEnd` it stops the program with `Gui commands need GuiBegin first`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiProgress`
- `GuiLabel`
- `GuiAnimImage`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
While Not KeyHit(1)
	Cls
	GuiBegin
	GuiPanel "wait", 0, 0, 220, 130, "center"
		GuiLabel "Joining the game", "muted"
		GuiSpinner
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
