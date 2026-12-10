Sets one pixel of a buffer to a colour given as a whole number, without using the current colour.

## Parameters

- `x`: the column of the pixel in pixels, counted from the left of the buffer (0 is the left-most column).
- `y`: the row of the pixel in pixels, counted from the top of the buffer (0 is the top row).
- `argb`: the colour as `$RRGGBB`, or `$FFRRGGBB`: red, green and blue with 8 bits each. `$FF0000` is red.
- `buffer`: a buffer handle from `BackBuffer`, `FrontBuffer`, `ImageBuffer` or `TextureBuffer`. Leave it out, or pass 0, to write on the current drawing buffer.

## Things to know

- Open a window with `Graphics` first.
- `Origin` is added to `x` and `y`, and `Viewport` cuts the writing off at its edge. A pixel outside the buffer or the viewport is left out without an error. The fast `WritePixelFast` ignores both.
- The top byte of `argb` is dropped, so `$80112233` writes the same colour as `$112233`. Only the buffer of a texture made with an alpha channel keeps it.
- `WritePixel` does not change the colour that `Color` set.
- Drawing on the back buffer shows on screen only after `Flip`.
- A buffer handle that is not a buffer stops the program with "Buffer does not exist".

## See also

- `ReadPixel`
- `WritePixelFast`
- `Plot`
- `CopyPixel`
- `ImageBuffer`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

shift = 0
While Not KeyHit(1)
	Cls
	For y = 0 To 255
		For x = 0 To 255
			WritePixel 192 + x,112 + y,((x + shift) And 255) Shl 16 Or y Shl 8 Or 128
		Next
	Next
	shift = shift + 2

	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
