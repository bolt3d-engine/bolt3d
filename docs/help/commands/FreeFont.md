Frees a font that `LoadFont` made, so that it uses no more memory.

## Parameters

- `font`: the handle of the font to free.

## Things to know

- Open a window with `Graphics` first. If the font is the one chosen now, the default font takes its place before it is freed.
- After the call the handle is no longer valid. A second `FreeFont` of it, or a `SetFont` with it, stops the program with `Font does not exist`.
- A font that is freed does not change text already drawn.
- Fonts are also freed when `Graphics` is called again.

## See also

- `LoadFont`
- `SetFont`
- `FontHeight`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

f = LoadFont("Arial",32)
SetFont f
withFont = FontHeight()
FreeFont f
withoutFont = FontHeight()

While Not KeyHit(1)
	Cls
	Color 255,255,255
	Text 10,10,"Line height with the loaded font: " + withFont
	Text 10,10 + FontHeight(),"Line height after FreeFont: " + withoutFont
	Text 10,460,"Esc: quit"
	Flip
Wend
End
```
