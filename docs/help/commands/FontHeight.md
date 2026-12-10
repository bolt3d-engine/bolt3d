Gives the height in pixels of a line of text in the current font.

## Returns

The height in pixels of the current font. For the default font this is 13.

## Things to know

- Open a window with `Graphics` first. The answer follows `SetFont`, and goes back to the default font's 13 when the chosen font is freed.
- A font made by `LoadFont` may be a little taller or shorter than the `height` you asked for, so measure it with this command.
- `Print` moves down by this much after every line, and it is the spacing to use between lines drawn with `Text`.

## See also

- `FontWidth`
- `StringHeight`
- `SetFont`
- `LoadFont`
- `Text`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

big = LoadFont("Arial",28)

While Not KeyHit(1)
	Cls
	Color 255,255,255
	SetFont big
	y = 20
	For i = 1 To 5
		Text 20,y,"Line " + i + ", " + FontHeight() + " pixels apart"
		y = y + FontHeight()
	Next
	Text 20,460,"Esc: quit"
	Flip
Wend

FreeFont big
End
```
