Moves the handle of an image to its middle, so that `DrawImage` centres the picture on the position you give.

## Parameters

- `image`: the image handle.

## Things to know

- The handle becomes half the width and half the height, each rounded down: a 5 by 3 image gets the handle 2,1.
- It applies to the image as it is now. Images made later keep the top-left handle unless `AutoMidHandle` is on.
- `RotateImage` and `ScaleImage` turn and scale an image about its handle, so call `MidHandle` first to turn or scale about the centre.
- `ImageXHandle` and `ImageYHandle` read the handle, and `HandleImage` sets it to any point.
- A handle that is 0, was never an image or has been freed stops the program with "Image does not exist".

## See also

- `AutoMidHandle`
- `HandleImage`
- `ImageXHandle`
- `ImageYHandle`
- `DrawImage`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

orb = LoadImage("../sprites/orb.bmp")
mid = CopyImage(orb)
MidHandle mid

While Not KeyHit(1)
	Cls
	; the same position for both: the first picture hangs down and right of it
	DrawImage orb,200,200
	DrawImage mid,400,200
	Color 255,255,255
	Line 190,200,210,200 : Line 200,190,200,210
	Line 390,200,410,200 : Line 400,190,400,210
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
