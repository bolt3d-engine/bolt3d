Chooses the font that `Text`, `Print`, `Write` and `Input` draw with, and that `StringWidth`, `FontWidth` and `FontHeight` measure.

## Parameters

- `font`: a font handle that `LoadFont` returned. It must still be loaded.

## Things to know

- Open a window with `Graphics` first. The font stays chosen until you call `SetFont` again, also across `SetBuffer`.
- A handle that is 0, was never given, or has been freed stops the program with `Font does not exist`.
- Calling `Graphics` again goes back to the default font, and the fonts that were loaded are gone.
- To go back to the default font without opening a window again, free the font you chose with `FreeFont`.

## See also

- `LoadFont`
- `FreeFont`
- `Text`
- `FontHeight`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

heading = LoadFont("Arial",36,True)
body = LoadFont("Arial",18)

While Not KeyHit(1)
	Cls
	Color 255,200,0
	SetFont heading
	Text 20,20,"Fonts"
	Color 255,255,255
	SetFont body
	Text 20,20 + FontHeight() + 30,"This line is drawn after SetFont body."
	Text 20,440,"Esc: quit"
	Flip
Wend

FreeFont heading
FreeFont body
End
```
