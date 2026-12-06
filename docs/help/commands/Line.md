Draws a straight line in the current colour from one point to another on the current drawing buffer.

## Parameters

- `x1`: the column of the first end in pixels, counted from the left of the buffer.
- `y1`: the row of the first end in pixels, counted from the top of the buffer.
- `x2`: the column of the second end in pixels.
- `y2`: the row of the second end in pixels.

## Things to know

- Open a window of your own size with `Graphics` first. Without a `Graphics` call the program draws in a 400 by 300 window.
- Both end pixels are drawn, so a line from 10,10 to 19,10 is 10 pixels long. A line whose two ends are the same point is one pixel.
- The colour is the one `Color` last set. The line is one pixel thick.
- `Origin` moves both ends, and `Viewport` cuts the line off at its edge. The part outside the buffer is left out without an error, so a line may start or end far off screen.
- Drawing on the back buffer shows on screen only after `Flip`.

## See also

- `Color`
- `Plot`
- `Rect`
- `Oval`
- `Origin`
- `Viewport`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

turn = 0
While Not KeyHit(1)
	Cls

	For a = 0 To 350 Step 10
		Color 128 + Cos(a * 3) * 127,128 + Sin(a * 2) * 127,255
		Line 320,240,320 + Cos(a + turn) * 220,240 + Sin(a + turn) * 220
	Next
	turn = turn + 2

	Color 255,255,255
	Line 0,0,639,0
	Line 639,0,639,479
	Line 639,479,0,479
	Line 0,479,0,0
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
