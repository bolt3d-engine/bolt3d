Turns an image clockwise by an angle, about its handle.

## Parameters

- `image`: the image handle.
- `angle#`: the angle in degrees. A positive angle turns the picture clockwise on the screen; a negative one turns it the other way.

## Things to know

- The image itself is changed, for every frame, and cannot be brought back. To keep the original, turn a `CopyImage` copy. Turning one image many times, a little each time, blurs it: turn a fresh copy of the original by the total angle instead.
- The picture turns about the handle, so call `MidHandle` first to turn it about its centre. The handle stays on the same point of the picture.
- A turned image is larger than the original, to hold its corners. The corners the turn uncovers are filled with the mask colour, which `DrawImage` leaves out. The result can be a pixel larger than the turned picture needs, even for a whole turn.
- Smoothing follows `TFormFilter`, which is on by default. Smoothed edges blend into the mask colour.
- If a frame of the image is the current drawing buffer, the front buffer becomes the current buffer first.
- A handle that is 0, was never an image or has been freed stops the program with "Image does not exist".

## See also

- `MidHandle`
- `ScaleImage`
- `TFormImage`
- `TFormFilter`
- `CopyImage`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

; an arrow pointing right, with magenta as the mask colour
arrow = CreateImage(80,40)
SetBuffer ImageBuffer(arrow)
Color 255,0,255 : Rect 0,0,80,40
Color 255,200,0 : Rect 0,15,50,10
Rect 50,5,10,30 : Rect 60,10,10,20 : Rect 70,15,10,10
SetBuffer BackBuffer()
MaskImage arrow,255,0,255
MidHandle arrow

turned = CopyImage(arrow)
RotateImage turned,60

While Not KeyHit(1)
	Cls
	DrawImage arrow,160,240
	DrawImage turned,440,240
	Text 10,10,"Original and turned by 60 degrees clockwise"
	Text 10,30,"Esc: quit"
	Flip
Wend
End
```
