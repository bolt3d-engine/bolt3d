Sets a single pixel to the current colour on the current drawing buffer.

## Parameters

- `x`: the column of the pixel in pixels, counted from the left of the buffer (0 is the left-most column).
- `y`: the row of the pixel in pixels, counted from the top of the buffer (0 is the top row).

## Things to know

- Open a window of your own size with `Graphics` first. Without a `Graphics` call the program draws in a 400 by 300 window.
- The colour is the one `Color` last set.
- `Origin` is added to `x` and `y`, and `Viewport` cuts the drawing off at its edge. A pixel outside the buffer or the viewport is left out without an error.
- Drawing on the back buffer shows on screen only after `Flip`.

## See also

- `Color`
- `Line`
- `Rect`
- `ReadPixel`
- `WritePixel`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

phase = 0
While Not KeyHit(1)
	Cls

	Color 60,60,60
	For gx = 0 To 640 Step 32
		For gy = 0 To 480 Step 32
			Plot gx,gy
		Next
	Next

	Color 255,200,0
	For x = 0 To 639
		Plot x,240 + Sin(x * 1.5 + phase) * 100
	Next
	phase = phase + 4

	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
