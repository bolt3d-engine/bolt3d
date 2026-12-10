Copies a rectangle of pixels from one buffer to another, or to another place in the same buffer.

## Parameters

- `source_x`: the left edge of the rectangle to copy in pixels, counted from the left of the source buffer.
- `source_y`: the top edge of the rectangle to copy in pixels, counted from the top of the source buffer.
- `width`: how many pixels wide the rectangle is.
- `height`: how many pixels high the rectangle is.
- `dest_x`: the left edge of the place to copy to in pixels.
- `dest_y`: the top edge of the place to copy to in pixels.
- `src_buffer`: the buffer to copy from, as a handle from `BackBuffer`, `FrontBuffer`, `ImageBuffer` or `TextureBuffer`. Leave it out, or pass 0, for the current drawing buffer.
- `dest_buffer`: the buffer to copy to, as a handle. Leave it out, or pass 0, for the current drawing buffer.

## Things to know

- Open a window with `Graphics` first.
- The pixels are copied as they are, with no mask colour and no blending.
- The destination's `Origin` moves where the rectangle lands and its `Viewport` cuts it off. The source is not moved by its origin. Parts outside either buffer are left out without an error.
- The rectangle may overlap itself within one buffer: the copy comes out as if the source had been read first.
- It copies a block far faster than `CopyPixel` in a loop. It can also copy the screen into an image or a texture, with `ImageBuffer` or `TextureBuffer`.
- A source or destination handle that is not a buffer stops the program with "Buffer does not exist".
- In Blitz3D, copying from the back buffer into a texture made without flag 256 leaves the texture black on some machines, and copying from a texture with an alpha channel into one without copies nothing. Bolt copies in both cases.

## See also

- `CopyPixel`
- `GrabImage`
- `ImageBuffer`
- `TextureBuffer`
- `BackBuffer`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

x = 0
While Not KeyHit(1)
	Cls
	Color 40,60,120 : Rect 0,0,100,100
	Color 255,200,0 : Oval 10,10,80,80
	Color 255,255,255 : Text 30,40,"Copy"

	; tile the block across the screen, offset by the frame
	For i = 1 To 5
		CopyRect 0,0,100,100,i * 110,150 + Sin(x + i * 40) * 40
	Next
	x = x + 4

	Text 10,300,"Esc: quit"
	Flip
Wend
End
```
