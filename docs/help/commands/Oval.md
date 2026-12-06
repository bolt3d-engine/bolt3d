Draws an oval in the current colour, either filled or as an outline, inside a box on the current drawing buffer.

## Parameters

- `x`: the left edge of the box that holds the oval, in pixels counted from the left of the buffer.
- `y`: the top edge of the box, in pixels counted from the top of the buffer.
- `width`: how many pixels wide the box is.
- `height`: how many pixels high the box is. Give both the same size for a circle.
- `solid`: 1 fills the oval and 0 draws only its outline. Any other value fills it too. Leave it out to fill.

## Things to know

- Open a window of your own size with `Graphics` first. Without a `Graphics` call the program draws in a 400 by 300 window.
- The oval touches all four sides of the box from `x`, `y` over `width` by `height` pixels. To centre one on a point, pass `x - width / 2` and `y - height / 2`.
- A `width` or `height` of 0 or less draws nothing.
- The outline has no gaps and is at least one pixel wide. A 3 by 3 outline is a ring of eight pixels around one empty pixel.
- The colour is the one `Color` last set. `Origin` moves the box, and `Viewport` cuts the drawing off at its edge. Parts outside the buffer are left out without an error.
- Drawing on the back buffer shows on screen only after `Flip`.

## See also

- `Color`
- `Rect`
- `Line`
- `Origin`
- `Viewport`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

size = 0
grow = 2
While Not KeyHit(1)
	Cls

	Color 255,200,0
	Oval 320 - size,240 - size / 2,size * 2,size
	Color 255,255,255
	Oval 120,60,100,100,False
	Oval 420,300,160,80,False

	size = size + grow
	If size > 200 Or size < 2 Then grow = -grow

	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
