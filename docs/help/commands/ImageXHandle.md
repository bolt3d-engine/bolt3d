Returns how many pixels the handle of an image lies to the right of its left edge.

## Parameters

- `image`: the image handle.

## Returns

The x position of the handle, in pixels from the left edge of the image. A new image has 0, so its top-left corner is drawn at the position given to `DrawImage`. After `MidHandle`, or for an image made while `AutoMidHandle` is on, it is half the width, rounded down.

## Things to know

- The handle is the point of the picture that `DrawImage` puts at the x and y you give. It can lie outside the picture, and then the value is negative or larger than the width.
- `HandleImage` and `MidHandle` change it. `ScaleImage`, `ResizeImage`, `RotateImage` and `TFormImage` recalculate it so that it stays on the same point of the picture.
- A handle that is 0, was never an image or has been freed stops the program with "Image does not exist".

## See also

- `ImageYHandle`
- `HandleImage`
- `MidHandle`
- `AutoMidHandle`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

orb = LoadImage("../sprites/orb.bmp")
mid = CopyImage(orb)
MidHandle mid

While Not KeyHit(1)
	Cls
	DrawImage orb,150,200
	DrawImage mid,350,200

	; a cross marks the position given to DrawImage
	Color 255,255,255
	Line 140,200,160,200 : Line 150,190,150,210
	Line 340,200,360,200 : Line 350,190,350,210
	Text 100,250,"x handle " + ImageXHandle(orb)
	Text 300,250,"x handle " + ImageXHandle(mid)
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
