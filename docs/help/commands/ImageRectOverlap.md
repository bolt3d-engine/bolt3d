Tells whether the box of an image overlaps a rectangle when the image is drawn at the position you give, without looking at its pixels.

## Parameters

- `image`: the handle of the image.
- `x`: where the image is drawn, in pixels from the left.
- `y`: where the image is drawn, in pixels from the top.
- `rect_x`: the left edge of the rectangle, in pixels.
- `rect_y`: the top edge of the rectangle, in pixels.
- `rect_width`: how many pixels wide the rectangle is.
- `rect_height`: how many pixels high the rectangle is.

## Returns

1 if the image's box and the rectangle share at least one pixel, 0 if not.

## Things to know

- The box is the whole image, mask colour included, placed as `DrawImage` would place it: the handle point is at `x`,`y`. Use `ImageRectCollide` to count only the visible pixels.
- Edges that only touch do not overlap: an image 10 wide at 0 and a rectangle starting at `rect_x` 10 give 0.
- The size is that of frame 0, which every frame shares.
- A handle that is not an image stops the program with "Image does not exist".

## See also

- `ImageRectCollide`
- `ImagesOverlap`
- `RectsOverlap`
- `HandleImage`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

rover = LoadImage("../sprites/rover.bmp")

n = 0
While Not KeyHit(1)
	Cls
	x = (n * 3) Mod 640
	DrawImage rover,x,200

	Color 255,255,255
	Rect 280,180,80,80,False
	If ImageRectOverlap(rover,x,200,280,180,80,80) Then
		Text 280,270,"inside the zone"
	Else
		Text 280,270,"outside"
	EndIf
	Text 10,10,"Esc: quit"
	n = n + 1
	Flip
Wend
End
```
