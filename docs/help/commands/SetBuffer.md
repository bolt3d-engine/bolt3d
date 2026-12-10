Chooses the buffer that drawing commands draw on: the window's back or front buffer, an image or a texture.

## Parameters

- `buffer`: the handle of a buffer, from `BackBuffer()`, `FrontBuffer()`, `ImageBuffer` or `TextureBuffer`.

## Things to know

- A handle that is not a buffer, or that belongs to something freed (an image after `FreeImage`, or a buffer from before a new `Graphics` call), stops the program with "Buffer does not exist".
- Choosing a buffer resets its drawing state: `Origin` goes back to 0,0, `Viewport` to the whole buffer, and the position of `Print`, `Write` and `Input` to the top left corner.
- After `Graphics` the front buffer is current; after `Graphics3D` the back buffer is. For a program that loops, choose `BackBuffer()` once, draw each frame, and show it with `Flip`.
- When the buffer is an image, drawing changes the image itself, so it changes every later `DrawImage` of it. Go back to `BackBuffer()` before drawing the frame.
- `GraphicsBuffer()` gives the current buffer.

## See also

- `GraphicsBuffer`
- `BackBuffer`
- `FrontBuffer`
- `ImageBuffer`
- `Flip`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

tile = CreateImage(64,64)
SetBuffer ImageBuffer(tile)
Color 40,60,120
Rect 0,0,64,64,True
Color 255,200,0
Oval 12,12,40,40,True
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	For y = 0 To 5
		For x = 0 To 9
			DrawImage tile,x * 64,y * 64
		Next
	Next
	Color 255,255,255
	Text 10,420,"The picture was drawn on an image first. Esc: quit"
	Flip
Wend
End
```
