Returns the colour of one pixel of a buffer as a single whole number, quicker than `ReadPixel` because it skips the origin and viewport.

## Parameters

- `x`: the column of the pixel in pixels, counted from the left of the buffer (0 is the left-most column). It must be from 0 to the width minus 1.
- `y`: the row of the pixel in pixels, counted from the top of the buffer (0 is the top row). It must be from 0 to the height minus 1.
- `buffer`: a buffer handle from `BackBuffer`, `FrontBuffer`, `ImageBuffer` or `TextureBuffer`. Leave it out, or pass 0, to read the current drawing buffer.

## Returns

The colour as `$FFRRGGBB`: the top byte is always $FF, then red, green and blue with 8 bits each. The buffer of a texture made with an alpha channel returns its own top byte.

## Things to know

- Use it between `LockBuffer` and `UnlockBuffer`. Bolt does not need the lock, but Blitz3D does.
- `Origin` and `Viewport` have no effect on it.
- A pixel outside the buffer stops the program with "Pixel out of range". A loop over the whole buffer therefore goes `For x = 0 To GraphicsWidth() - 1`.
- A buffer handle that is not a buffer stops the program with "Buffer does not exist".
- In Blitz3D a pixel outside the buffer reads whatever memory lies there: one past the end of a row is the first pixel of the next row. Bolt stops instead.

## See also

- `ReadPixel`
- `WritePixelFast`
- `LockBuffer`
- `UnlockBuffer`
- `CopyPixelFast`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Color 255,200,0 : Oval 100,100,200,200
	Color 255,255,255
	Text 10,10,"Esc: quit"

	; count the pixels that are not black
	n = 0
	LockBuffer BackBuffer()
	For y = 0 To 479 Step 2
		For x = 0 To 639 Step 2
			If (ReadPixelFast(x,y) And $FFFFFF) <> 0 Then n = n + 1
		Next
	Next
	UnlockBuffer BackBuffer()
	Text 10,30,"Lit pixels in every second row and column: " + n
	Flip
Wend
End
```
