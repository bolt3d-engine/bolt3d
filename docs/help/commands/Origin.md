Moves the point that drawing counts from, so that every later drawing command on the current buffer is shifted by the same amount.

## Parameters

- `x`: how many pixels to shift drawing to the right. A negative number shifts it to the left.
- `y`: how many pixels to shift drawing down. A negative number shifts it up.

## Things to know

- Open a window with `Graphics` first. The shift belongs to the buffer that is current when you call `Origin`; each buffer has its own.
- `Origin 100,50` makes the point 0,0 of later drawing land on pixel 100,50 of the buffer. It does not add to an earlier `Origin`: the last one set is the one in force.
- `Plot`, `Line`, `Rect`, `Oval`, `Text`, `DrawImage`, `ReadPixel` and `WritePixel` all add it. `Cls` and `Viewport` do not, and neither do `Print`, `Write` and `Input`, which use the text cursor.
- `Origin 0,0` puts things back. `SetBuffer` also resets it, so call `Origin` after the last `SetBuffer` that comes before the drawing it should affect.
- It is a quick way to draw one shape in many places: write the drawing once with coordinates counted from the shape's own corner, and change `Origin` between copies.

## See also

- `Viewport`
- `Rect`
- `Oval`
- `Text`
- `SetBuffer`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

t = 0
While Not KeyHit(1)
	Cls
	Origin 0,0
	Color 255,255,255
	Text 10,10,"Esc: quit"

	For i = 0 To 2
		Origin 100 + i * 190,220 + Sin(t + i * 60) * 60
		Color 255,200,0
		Rect 0,0,80,40
		Color 255,255,255
		Oval 5,30,24,24
		Oval 51,30,24,24
	Next

	t = t + 4
	Flip
Wend
End
```
