Returns the blue part of the current drawing colour, as set by `Color`.

## Returns

A whole number from 0 to 255. It is 255 right after `Graphics`, because the drawing colour starts as white.

## Things to know

- It reads the colour of drawing commands, not the colour of `ClsColor`.
- It reads back what `Color` stored. A part given to `Color` outside 0 to 255 is not kept as given: a `blue` of 256 reads back as 0 and adds one to the green part.
- It works without `Graphics`, on the default 400 by 300 window.
- To read the colour of a pixel on the buffer, use `ReadPixel` instead.

## See also

- `Color`
- `ColorRed`
- `ColorGreen`
- `ClsColor`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Color 40,120,220
	r = ColorRed()
	g = ColorGreen()
	b = ColorBlue()
	Rect 40,60,200,200,True
	Color 255,255,255
	Text 10,10,"Colour set: " + r + "," + g + "," + b + "   Esc: quit"
	Flip
Wend
End
```
