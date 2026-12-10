Gives the height of the drawing area in pixels.

## Returns

The `height` of the last `Graphics` or `Graphics3D` call. Without such a call it is 300.

## Things to know

- `EndGraphics` sets the drawing area back to 400 by 300, so `GraphicsHeight` gives 300 after it.
- It is the size of the window, not of the current buffer: an image buffer chosen with `SetBuffer` has its own size, which `ImageHeight` gives.
- The last row of pixels is `GraphicsHeight() - 1`.

## See also

- `GraphicsWidth`
- `Graphics`
- `GraphicsDepth`
- `Viewport`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Color 255,200,0
	Rect 0,GraphicsHeight() - 20,GraphicsWidth(),20,True
	Color 255,255,255
	Text 10,10,"The window is " + GraphicsHeight() + " pixels high. Esc: quit"
	Flip
Wend
End
```
