Tells whether two rectangles share at least one pixel.

## Parameters

- `x1`: the left edge of the first rectangle in pixels.
- `y1`: the top edge of the first rectangle in pixels.
- `width1`: the width of the first rectangle in pixels.
- `height1`: the height of the first rectangle in pixels.
- `x2`: the left edge of the second rectangle in pixels.
- `y2`: the top edge of the second rectangle in pixels.
- `width2`: the width of the second rectangle in pixels.
- `height2`: the height of the second rectangle in pixels.

## Returns

1 when the rectangles overlap, otherwise 0.

## Things to know

- A rectangle covers the pixels from `x` to `x + width - 1` and from `y` to `y + height - 1`, as `Rect` draws it. Two rectangles that only touch along an edge do not overlap: 0,0,10,10 and 10,0,5,5 give 0, while 0,0,10,10 and 9,9,5,5 give 1.
- A rectangle with a width or height of 0 or less overlaps nothing.
- It only compares numbers: it needs no window and draws nothing.
- For an image against a rectangle use `ImageRectOverlap`, and for two images `ImagesOverlap`.

## See also

- `ImagesOverlap`
- `ImageRectOverlap`
- `ImagesCollide`
- `Rect`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

x = 0
While Not KeyHit(1)
	Cls
	; a block that moves across a fixed one
	x = (x + 3) Mod 640
	If RectsOverlap(x,200,60,60,300,180,100,100)
		Color 255,60,60
	Else
		Color 60,200,60
	EndIf
	Rect x,200,60,60
	Color 255,255,255
	Rect 300,180,100,100,False
	Text 10,10,"The block turns red while it overlaps the frame"
	Text 10,30,"Esc: quit"
	Flip
Wend
End
```
