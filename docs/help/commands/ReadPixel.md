Returns the colour of one pixel of a buffer as a single whole number.

## Parameters

- `x`: the column of the pixel in pixels, counted from the left of the buffer (0 is the left-most column).
- `y`: the row of the pixel in pixels, counted from the top of the buffer (0 is the top row).
- `buffer`: a buffer handle from `BackBuffer`, `FrontBuffer`, `ImageBuffer` or `TextureBuffer`. Leave it out, or pass 0, to read the current drawing buffer.

## Returns

The colour as `$FFRRGGBB`: the top byte is always $FF, then red, green and blue with 8 bits each. `(p And $FF0000) Shr 16` is the red part, `(p And $FF00) Shr 8` the green part and `p And $FF` the blue part. A pixel outside the buffer or the viewport gives the buffer's mask colour with $FF on top: $FF000000 (black) for the screen and for an image unless `MaskImage` changed it.

## Things to know

- Open a window with `Graphics` first.
- `Origin` is added to `x` and `y`, and `Viewport` limits what can be read. The fast `ReadPixelFast` ignores both and is quicker, but stops the program for a pixel outside the buffer.
- Pixels drawn on the back buffer can be read before `Flip`.
- The top byte is $FF even where the buffer has transparency, except in the buffer of a texture made with an alpha channel, which returns its own alpha.
- A buffer handle that is not a buffer stops the program with "Buffer does not exist".

## See also

- `WritePixel`
- `ReadPixelFast`
- `GetColor`
- `Plot`
- `ColorRed`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Color 200,120,40
	Rect 100,100,200,100
	Color 255,255,255
	Rect 400,100,100,100,False

	p = ReadPixel(150,150)
	r = (p And $FF0000) Shr 16
	g = (p And $FF00) Shr 8
	b = p And $FF
	Text 10,10,"Pixel 150,150: red " + r + ", green " + g + ", blue " + b
	Text 10,30,"Pixel 450,150 (inside the outline): " + Hex$(ReadPixel(450,150))
	Text 10,50,"Esc: quit"
	Flip
Wend
End
```
