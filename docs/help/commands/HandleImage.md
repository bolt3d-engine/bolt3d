Sets the handle of an image: the point of the picture that is placed at the position you draw it at.

## Parameters

- `image`: the handle of the image to change.
- `x`: the horizontal distance of the handle point from the left edge of the image, in pixels.
- `y`: the vertical distance of the handle point from the top edge of the image, in pixels.

## Things to know

- A new image has its handle at 0,0, the top-left corner, unless `AutoMidHandle` was on. The values may be negative or larger than the image, to draw it away from the point you give.
- `DrawImage`, `DrawBlock`, the `Rect` forms, `TileImage` and `GrabImage` all use the handle. The overlap and collision tests use it too.
- The handle belongs to the image and holds for all its frames. Pictures already drawn do not move.
- `MidHandle` is the short way to the centre, and `ImageXHandle` and `ImageYHandle` read the handle back.
- A handle that is not an image stops the program with "Image does not exist".

## See also

- `MidHandle`
- `AutoMidHandle`
- `ImageXHandle`
- `ImageYHandle`
- `DrawImage`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

a = LoadImage("../sprites/tile.bmp")
b = LoadImage("../sprites/tile.bmp")
c = LoadImage("../sprites/tile.bmp")
HandleImage b,32,32
HandleImage c,16,16

While Not KeyHit(1)
	Cls
	Color 40,60,120 : Rect 0,0,640,480
	DrawImage a,150,240
	DrawImage b,320,240
	DrawImage c,490,240
	Color 255,255,255
	Plot 150,240 : Plot 320,240 : Plot 490,240
	Text 110,300,"handle 0,0"
	Text 280,300,"handle 32,32"
	Text 450,300,"handle 16,16"
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
