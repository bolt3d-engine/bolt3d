Makes the drawing colour the same as the colour of a pixel that is already on the current buffer.

## Parameters

- `x`: the column of the pixel in pixels, counted from the left of the buffer (0 is the left-most column).
- `y`: the row of the pixel in pixels, counted from the top of the buffer (0 is the top row).

## Things to know

- Open a window with `Graphics` first.
- Everything drawn afterwards with `Plot`, `Rect`, `Text` and the like uses that colour until `Color` sets another. `ColorRed`, `ColorGreen` and `ColorBlue` then tell its parts.
- `Origin` is added to `x` and `y`. A pixel outside the viewport gives the buffer's mask colour, which is black for the screen.
- It reads the current buffer only. To read another buffer, use `ReadPixel` with a buffer handle.

## See also

- `Color`
- `ReadPixel`
- `ColorRed`
- `ColorGreen`
- `ColorBlue`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Color 255,0,0 : Rect 50,100,100,100
	Color 0,200,0 : Rect 150,100,100,100
	Color 0,0,255 : Rect 250,100,100,100

	GetColor 200,150
	Rect 50,250,300,100

	Color 255,255,255
	Text 10,10,"The bottom bar takes the colour at 200,150: " + ColorRed() + "," + ColorGreen() + "," + ColorBlue()
	Text 10,30,"Esc: quit"
	Flip
Wend
End
```
