Gives the handle of the buffer that drawing commands draw on now.

## Returns

The handle of the current buffer: the one last chosen by `SetBuffer`. After `Graphics` it is the same as `FrontBuffer()`, and after `Graphics3D` the same as `BackBuffer()`.

## Things to know

- A buffer can be the window (`FrontBuffer` or `BackBuffer`), the picture of an image (`ImageBuffer`) or that of a texture (`TextureBuffer`). Use `GraphicsBuffer` to remember the current one, draw somewhere else, and go back with `SetBuffer`.
- If the current buffer is an image that you free, the front buffer becomes the current buffer again.
- A new `Graphics` or `Graphics3D` call resets the current buffer, so a handle you saved before it no longer works.

## See also

- `SetBuffer`
- `FrontBuffer`
- `BackBuffer`
- `ImageBuffer`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

img = CreateImage(64,64)
SetBuffer ImageBuffer(img)
Color 255,200,0
Rect 0,0,64,64,True
Color 0,0,0
Oval 8,8,48,48,False

While Not KeyHit(1)
	old = GraphicsBuffer()
	SetBuffer BackBuffer()
	Cls
	DrawImage img,300,200
	Color 255,255,255
	Text 10,10,"Esc: quit"
	If old = ImageBuffer(img) Then Text 10,30,"The image buffer was current"
	Flip
Wend
End
```
