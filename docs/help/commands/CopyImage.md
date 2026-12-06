Makes a new image with the same frames, pixels, handle and mask colour as an existing image.

## Parameters

- `image`: the handle of the image to copy.

## Returns

The handle of the new image, or 0 if it could not be made.

## Things to know

- The copy is independent. Drawing into one with `SetBuffer` and `ImageBuffer`, or changing its mask, leaves the other as it was. Free each with `FreeImage`.
- The copy has the handle of the original, whatever `AutoMidHandle` says.
- It is the way to get several images from one file when you change each one afterwards, for example with `MaskImage` or `ScaleImage`.
- A handle that is not an image stops the program with "Image does not exist".

## See also

- `LoadImage`
- `FreeImage`
- `CreateImage`
- `ScaleImage`
- `MaskImage`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

rover = LoadImage("../sprites/rover.bmp")
big = CopyImage(rover)
ScaleImage big,3,3

While Not KeyHit(1)
	Cls
	Color 40,60,120 : Rect 0,300,640,180
	DrawImage rover,100,250
	DrawImage big,250,200
	Color 255,255,255
	Text 10,10,"Esc: quit  (the original is untouched by the scaling)"
	Flip
Wend
FreeImage big
End
```
