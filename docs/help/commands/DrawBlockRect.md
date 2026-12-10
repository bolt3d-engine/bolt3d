Draws a rectangular part of one frame of an image on the current buffer as a solid block, mask colour included.

## Parameters

- `image`: the handle of the image to draw.
- `x`: where the top-left corner of the part lands, in pixels from the left of the buffer, before the handle is taken off.
- `y`: where the top-left corner of the part lands, in pixels from the top of the buffer, before the handle is taken off.
- `rect_x`: the left edge of the part to draw, in pixels from the left of the frame.
- `rect_y`: the top edge of the part to draw, in pixels from the top of the frame.
- `rect_width`: how many pixels wide the part is.
- `rect_height`: how many pixels high the part is.
- `frame`: which frame to take the part from, counted from 0. Leave it out for frame 0.

## Things to know

- The top-left corner of the part lands at `x`,`y`, moved up and left by the image's handle. `rect_x` and `rect_y` choose what is drawn, not where.
- Only the pixels of the frame are used. If the part reaches outside the frame, the pixels that are in it keep their places relative to the part's corner and the rest is left empty.
- Every pixel is drawn, the mask colour too. `DrawImageRect` leaves it out.
- `Origin` moves the picture and `Viewport` cuts it off. Parts outside the buffer are left out without an error.
- A handle that is not an image stops the program with "Image does not exist", and a `frame` that the image does not have stops it with "Image frame out of range".

## See also

- `DrawImageRect`
- `DrawBlock`
- `LoadAnimImage`
- `CopyRect`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

stones = LoadImage("../media/stones.png")

n = 0
While Not KeyHit(1)
	Cls
	Color 255,255,255
	Rect 49,49,162,162,False
	; a 40 pixel wide strip that moves along the 128 x 128 picture
	DrawBlockRect stones,50,50,n Mod 128,0,40,128
	DrawBlockRect stones,300,50,32,32,64,64
	Text 10,10,"Esc: quit"
	n = n + 1
	Flip
Wend
End
```
