Limits drawing on the current buffer to a rectangle, so that nothing is drawn outside it.

## Parameters

- `x`: the left edge of the rectangle in pixels, counted from the left of the buffer.
- `y`: the top edge of the rectangle in pixels, counted from the top of the buffer.
- `width`: how many pixels wide the rectangle is.
- `height`: how many pixels high the rectangle is.

## Things to know

- Open a window with `Graphics` first. The viewport belongs to the buffer that is current when you call `Viewport`; each buffer has its own.
- The rectangle is cut to the buffer, so it may start at a negative number or reach past the edge. One that lies wholly outside the buffer, or has a `width` or `height` of 0 or less, leaves nothing to draw on until you set another.
- The rectangle is in pixels of the buffer. `Origin` does not move it, although `Origin` moves the drawing that is cut by it.
- `Plot`, `Line`, `Rect`, `Oval`, `Text` and `DrawImage` are cut off at its edge, and so is `Cls`, which clears only the pixels inside. `Print`, `Write` and `Input` ignore it.
- To draw everywhere again, call `Viewport 0,0,GraphicsWidth(),GraphicsHeight()`. `SetBuffer` also resets it.

## See also

- `Origin`
- `Cls`
- `Rect`
- `SetBuffer`
- `GraphicsWidth`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

x = 0
While Not KeyHit(1)
	Cls
	Viewport 0,0,640,480
	Color 100,100,100
	Rect 150,100,340,280,False

	Viewport 151,101,338,278
	Color 255,200,0
	Oval x - 50,190,100,100
	Color 60,160,255
	Line 0,0,640,480
	x = (x + 5) Mod 700

	Viewport 0,0,640,480
	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
