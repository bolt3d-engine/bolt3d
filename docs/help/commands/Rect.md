Draws a rectangle in the current colour, either filled or as an outline, on the current drawing buffer.

## Parameters

- `x`: the left edge in pixels, counted from the left of the buffer (0 is the left-most pixel).
- `y`: the top edge in pixels, counted from the top of the buffer (0 is the top row).
- `width`: how many pixels wide the rectangle is.
- `height`: how many pixels high the rectangle is.
- `solid`: 1 fills the rectangle and 0 draws only its outline, one pixel thick. Any other value fills it too. Leave it out to fill.

## Things to know

- Open a window of your own size with `Graphics` first. Without a `Graphics` call the program draws in a 400 by 300 window.
- The colour is the one `Color` last set. The rectangle covers the pixels from `x` to `x + width - 1` and from `y` to `y + height - 1`, so a `width` of 10 is exactly 10 pixels wide.
- A `width` or `height` of 0 or less draws nothing, even for an outline.
- The outline stays inside that area, so a 3 by 3 outline is a ring of eight pixels around one empty pixel.
- `Origin` moves every coordinate, and `Viewport` cuts the drawing off at its edge. Parts outside the buffer are left out without an error.
- Drawing on the back buffer shows on screen only after `Flip`.

## See also

- `Color`
- `Oval`
- `Line`
- `Origin`
- `Viewport`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

x = 0
While Not KeyHit(1)
	Cls

	Color 40,60,120
	Rect 0,380,640,100
	Color 255,255,255
	Rect 40,40,200,120,False

	x = (x + 4) Mod 640
	Color 255,200,0
	Rect x,300,60,40,True

	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
