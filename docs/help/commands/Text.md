Draws a string in the current colour and font at a place on the current drawing buffer, optionally centred on that place.

## Parameters

- `x`: the left edge of the text in pixels, counted from the left of the buffer. With `centre_x` on, the middle of the text.
- `y`: the top edge of the text in pixels, counted from the top of the buffer. With `centre_y` on, the middle of the text.
- `text$`: the string to draw.
- `centre_x`: any value but 0 centres the text across `x`. Leave it out, or pass 0, to start at `x`.
- `centre_y`: any value but 0 centres the text up and down on `y`. Leave it out, or pass 0, to start at `y`.

## Things to know

- Open a window of your own size with `Graphics` first. Without a `Graphics` call the program draws in a 400 by 300 window.
- The colour is the one `Color` last set, and the font is the one `SetFont` last chose (a plain fixed-width font to begin with). Only the letters are drawn: the space behind them is left as it was.
- `Origin` moves the text, and `Viewport` cuts it off at its edge.
- The text is one line. `Text` does not use the `Print` cursor and does not move it, and it does not scroll the window.
- Centring moves the text left by half of `StringWidth(text$)` and up by half of `FontHeight()`, each rounded down to a whole pixel.
- Drawing on the back buffer shows on screen only after `Flip`.

## See also

- `Print`
- `SetFont`
- `StringWidth`
- `FontHeight`
- `Color`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls

	Color 255,255,255
	Text 10,10,"Starts at 10,10"
	Text 320,240,"Centred on 320,240",True,True

	Color 255,200,0
	Text 320,300,"Centred across only",True

	Color 255,0,0
	Line 310,240,330,240
	Line 320,230,320,250

	Color 255,255,255
	Text 10,460,"Esc: quit"
	Flip
Wend
End
```
