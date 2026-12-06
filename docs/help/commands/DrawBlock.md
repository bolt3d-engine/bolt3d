Draws one frame of an image on the current buffer as a solid block, with every pixel drawn, the mask colour included.

## Parameters

- `image`: the handle of the image to draw.
- `x`: where the image's handle point lands, in pixels from the left of the buffer.
- `y`: where the image's handle point lands, in pixels from the top of the buffer.
- `frame`: which frame to draw, counted from 0. Leave it out for frame 0.

## Things to know

- The image's handle point goes at `x`,`y`. With the default handle of 0,0 that point is the top-left corner; after `MidHandle` it is the centre.
- Nothing is left out, so a sprite with a black background shows as a rectangle. Use `DrawImage` to leave the mask colour out. `DrawBlock` suits a backdrop that fills the area.
- `Origin` moves the picture and `Viewport` cuts it off at its edge. Parts outside the buffer are left out without an error.
- Drawing on the back buffer shows on screen only after `Flip`.
- A handle that is not an image stops the program with "Image does not exist", and a `frame` that the image does not have stops it with "Image frame out of range".
- In Blitz3D these two checks are made only in debug mode. Bolt makes them in every run.

## See also

- `DrawImage`
- `DrawBlockRect`
- `TileBlock`
- `HandleImage`
- `MaskImage`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

rover = LoadImage("../sprites/rover.bmp")

x = 0
While Not KeyHit(1)
	Cls
	Color 40,60,120 : Rect 0,0,640,480
	DrawBlock rover,100,100
	DrawImage rover,200,100
	x = (x + 3) Mod 640
	DrawBlock rover,x,300
	Color 255,255,255
	Text 100,140,"DrawBlock"
	Text 200,140,"DrawImage"
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
