Tells whether any visible pixel of an image lies inside a rectangle, when the image is drawn at the position you give.

## Parameters

- `image`: the handle of the image.
- `x`: where the image is drawn, in pixels from the left.
- `y`: where the image is drawn, in pixels from the top.
- `frame`: which frame of the image to test, counted from 0.
- `rect_x`: the left edge of the rectangle, in pixels.
- `rect_y`: the top edge of the rectangle, in pixels.
- `rect_width`: how many pixels wide the rectangle is.
- `rect_height`: how many pixels high the rectangle is.

## Returns

1 if some pixel of the frame that is not the mask colour lies inside the rectangle, 0 if not.

## Things to know

- The image is placed as `DrawImage` would place it, with its handle point at `x`,`y`. The rectangle is in the same coordinates.
- Pixels with the mask colour (black until `MaskImage` changes it) do not count, so an empty corner of the picture inside the rectangle gives 0. `ImageRectOverlap` counts the whole box.
- The rectangle does not include its right and bottom edge: it covers `rect_x` to `rect_x + rect_width - 1`.
- A handle that is not an image stops the program with "Image does not exist", and a `frame` that the image does not have stops it with "Image frame out of range".

## See also

- `ImageRectOverlap`
- `ImagesCollide`
- `RectsOverlap`
- `MaskImage`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

orb = LoadImage("../sprites/orb.bmp")

n = 0
While Not KeyHit(1)
	Cls
	x = 100 + (n * 2) Mod 400
	DrawImage orb,x,200

	; a box that reaches only into the top rows of the orb's square
	Color 255,255,255
	Rect 320,180,24,24,False
	Color 255,255,0
	If ImageRectCollide(orb,x,200,0,320,180,24,24) Then
		Text 10,100,"orb pixels in the box"
	ElseIf ImageRectOverlap(orb,x,200,320,180,24,24) Then
		Text 10,100,"only the corner of the orb's square"
	Else
		Text 10,100,"apart"
	EndIf
	Text 10,10,"Esc: quit"
	n = n + 1
	Flip
Wend
End
```
