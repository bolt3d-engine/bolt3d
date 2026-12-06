Returns how many pixels the handle of an image lies below its top edge.

## Parameters

- `image`: the image handle.

## Returns

The y position of the handle, in pixels from the top edge of the image. A new image has 0, so its top-left corner is drawn at the position given to `DrawImage`. After `MidHandle`, or for an image made while `AutoMidHandle` is on, it is half the height, rounded down.

## Things to know

- The handle is the point of the picture that `DrawImage` puts at the x and y you give. It can lie outside the picture, and then the value is negative or larger than the height.
- `HandleImage` and `MidHandle` change it. `ScaleImage`, `ResizeImage`, `RotateImage` and `TFormImage` recalculate it so that it stays on the same point of the picture.
- A handle that is 0, was never an image or has been freed stops the program with "Image does not exist".

## See also

- `ImageXHandle`
- `HandleImage`
- `MidHandle`
- `ImageHeight`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

ship = LoadAnimImage("../sprites/ship.bmp",32,32,0,4)
; put the handle on the bottom edge, in the middle of the ship
HandleImage ship,ImageWidth(ship) / 2,ImageHeight(ship) - 1

While Not KeyHit(1)
	Cls
	Color 255,255,255
	Line 0,300,639,300
	; the ship's bottom row sits on the line
	DrawImage ship,320,300
	Text 10,10,"y handle " + ImageYHandle(ship)
	Text 10,30,"Esc: quit"
	Flip
Wend
End
```
