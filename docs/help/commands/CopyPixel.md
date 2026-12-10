Copies one pixel from a place in one buffer to a place in another buffer, or inside the same buffer.

## Parameters

- `src_x`: the column of the source pixel in pixels, counted from the left of the source buffer.
- `src_y`: the row of the source pixel in pixels, counted from the top of the source buffer.
- `src_buffer`: the buffer to copy from, as a handle from `BackBuffer`, `FrontBuffer`, `ImageBuffer` or `TextureBuffer`. Pass 0 for the current drawing buffer.
- `dest_x`: the column to copy to, in pixels.
- `dest_y`: the row to copy to, in pixels.
- `dest_buffer`: the buffer to copy to, as a handle. Leave it out, or pass 0, to copy to the current drawing buffer.

## Things to know

- Open a window with `Graphics` first.
- Each buffer's `Origin` is added to its own point, and each point must lie inside its buffer's `Viewport`. If either does not, nothing is copied and there is no error. `CopyPixelFast` ignores origin and viewport.
- The pixel lands opaque, except between two buffers of textures made with an alpha channel, which keep the alpha.
- Copying one pixel at a time is slow for a large area. Use `CopyRect` for a block.
- A source or destination handle that is not a buffer stops the program with "Buffer does not exist".

## See also

- `CopyPixelFast`
- `CopyRect`
- `ReadPixel`
- `WritePixel`
- `ImageBuffer`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Color 255,200,0 : Oval 20,60,100,100
	Color 255,255,255
	Text 10,10,"Esc: quit"

	; copy the circle's pixels one by one, 200 pixels to the right and mirrored
	For y = 60 To 159
		For x = 20 To 119
			CopyPixel x,y,BackBuffer(),340 - x,y
		Next
	Next
	Flip
Wend
End
```
