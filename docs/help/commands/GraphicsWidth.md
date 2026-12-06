Gives the width of the drawing area in pixels.

## Returns

The `width` of the last `Graphics` or `Graphics3D` call. Without such a call it is 400.

## Things to know

- `EndGraphics` sets the drawing area back to 400 by 300, so `GraphicsWidth` gives 400 after it.
- It is the size of the window, not of the current buffer: an image buffer chosen with `SetBuffer` has its own size, which `ImageWidth` gives.
- The last column of pixels is `GraphicsWidth() - 1`.

## See also

- `GraphicsHeight`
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
	Rect GraphicsWidth() - 20,0,20,GraphicsHeight(),True
	Color 255,255,255
	Text 10,10,"The window is " + GraphicsWidth() + " pixels wide. Esc: quit"
	Flip
Wend
End
```
