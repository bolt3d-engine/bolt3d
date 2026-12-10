Sets one pixel of a buffer to a colour given as a whole number, quicker than `WritePixel` because it skips the origin and viewport.

## Parameters

- `x`: the column of the pixel in pixels, counted from the left of the buffer (0 is the left-most column). It must be from 0 to the width minus 1.
- `y`: the row of the pixel in pixels, counted from the top of the buffer (0 is the top row). It must be from 0 to the height minus 1.
- `argb`: the colour as `$RRGGBB`, red, green and blue with 8 bits each. `$FF0000` is red.
- `buffer`: a buffer handle from `BackBuffer`, `FrontBuffer`, `ImageBuffer` or `TextureBuffer`. Leave it out, or pass 0, to write on the current drawing buffer.

## Things to know

- Use it between `LockBuffer` and `UnlockBuffer`. Bolt does not need the lock, but Blitz3D does.
- `Origin` and `Viewport` have no effect on it.
- A pixel outside the buffer stops the program with "Pixel out of range". A loop over the whole buffer therefore goes `For x = 0 To GraphicsWidth() - 1`.
- The top byte of `argb` is dropped unless the buffer belongs to a texture made with an alpha channel.
- A buffer handle that is not a buffer stops the program with "Buffer does not exist".
- In Blitz3D a pixel outside the buffer writes over whatever memory lies there. Bolt stops instead.

## See also

- `WritePixel`
- `ReadPixelFast`
- `LockBuffer`
- `UnlockBuffer`
- `BufferDirty`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

t = 0
While Not KeyHit(1)
	LockBuffer BackBuffer()
	For y = 0 To 479
		For x = 0 To 639
			v = ((x Xor y) + t) And 255
			WritePixelFast x,y,v Shl 16 Or v Shl 8
		Next
	Next
	UnlockBuffer BackBuffer()
	t = t + 2

	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
