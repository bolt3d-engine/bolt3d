Gives the width in pixels of the widest character of the current font.

## Returns

The width in pixels of the widest of the font's 256 characters. For the default font this is 8.

## Things to know

- Open a window with `Graphics` first. The answer follows `SetFont`.
- Only a fixed-width font has one width for every letter. For text in a font with letters of different widths, `StringWidth` measures the actual string.
- In Blitz3D, a TrueType font gives a far larger number, a Windows measure, than the widest advance Bolt reports: for Arial at size 24 it is 56 there and 21 here.

## See also

- `FontHeight`
- `StringWidth`
- `SetFont`
- `LoadFont`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Color 255,255,255
	text$ = "FIXED"
	Text 20,20,text$
	Text 20,20 + FontHeight(),"FontWidth() is " + FontWidth()

	; a box that is five letters wide
	Color 255,200,0
	Rect 20 - 2,20 - 2,FontWidth() * Len(text$) + 4,FontHeight() + 4,False

	Color 255,255,255
	Text 20,460,"Esc: quit"
	Flip
Wend
End
```
