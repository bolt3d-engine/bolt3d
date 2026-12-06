Copies one pixel from a place in one buffer to a place in another buffer, quicker than `CopyPixel` because it skips the origin and viewport.

## Parameters

- `src_x`: the column of the source pixel in pixels. It must be from 0 to the source buffer's width minus 1.
- `src_y`: the row of the source pixel in pixels. It must be from 0 to the source buffer's height minus 1.
- `src_buffer`: the buffer to copy from, as a handle from `BackBuffer`, `FrontBuffer`, `ImageBuffer` or `TextureBuffer`. Pass 0 for the current drawing buffer.
- `dest_x`: the column to copy to, in pixels. It must lie inside the destination buffer.
- `dest_y`: the row to copy to, in pixels. It must lie inside the destination buffer.
- `dest_buffer`: the buffer to copy to, as a handle. Leave it out, or pass 0, to copy to the current drawing buffer.

## Things to know

- Use it between `LockBuffer` and `UnlockBuffer` on both buffers. Bolt does not need the locks, but Blitz3D does.
- `Origin` and `Viewport` have no effect on it.
- A point outside its buffer stops the program with "Pixel out of range". Unlike `CopyPixel`, it does not skip it.
- The pixel lands opaque, except between two buffers of textures made with an alpha channel, which keep the alpha.
- A source or destination handle that is not a buffer stops the program with "Buffer does not exist".

## See also

- `CopyPixel`
- `CopyRect`
- `ReadPixelFast`
- `WritePixelFast`
- `LockBuffer`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Color 255,200,0 : Oval 20,60,100,100
	Color 255,255,255
	Text 10,10,"Esc: quit"

	; the same circle, mirrored 200 pixels to the right
	LockBuffer BackBuffer()
	For y = 60 To 159
		For x = 20 To 119
			CopyPixelFast x,y,BackBuffer(),340 - x,y
		Next
	Next
	UnlockBuffer BackBuffer()
	Flip
Wend
End
```
