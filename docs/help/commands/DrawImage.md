Draws one frame of an image on the current buffer, leaving out the pixels that have the image's mask colour.

## Parameters

- `image`: the handle of the image to draw.
- `x`: where the image's handle point lands, in pixels from the left of the buffer.
- `y`: where the image's handle point lands, in pixels from the top of the buffer.
- `frame`: which frame to draw, counted from 0. Leave it out for frame 0.

## Things to know

- The mask colour is black until `MaskImage` changes it. Pixels of that colour are not drawn, so what is behind shows through. Bolt images are masked this way only: a PNG's transparency is not used, and a pixel is either drawn or left out.
- The image's handle point goes at `x`,`y`. With the default handle of 0,0 that is the top-left corner; after `MidHandle` or `AutoMidHandle` it is the centre.
- `Origin` moves the picture and `Viewport` cuts it off at its edge. Parts outside the buffer are left out without an error.
- Drawing on the back buffer shows on screen only after `Flip`.
- A handle that is not an image stops the program with "Image does not exist", and a `frame` that the image does not have stops it with "Image frame out of range". In Blitz3D these checks are made only in debug mode.

## See also

- `DrawBlock`
- `DrawImageRect`
- `TileImage`
- `MaskImage`
- `HandleImage`
- `LoadAnimImage`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

stones = LoadImage("../media/stones.png")
rover = LoadImage("../sprites/rover.bmp")
MidHandle rover

x = 0
While Not KeyHit(1)
	Cls
	TileBlock stones
	x = (x + 3) Mod 700
	DrawImage rover,x - 30,240 + Sin(x * 2) * 60
	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
