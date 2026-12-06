Tells whether two images touch pixel by pixel when each is drawn at the position you give, ignoring the pixels that have the mask colour.

## Parameters

- `image1`: the handle of the first image.
- `x1`: where the first image is drawn, in pixels from the left.
- `y1`: where the first image is drawn, in pixels from the top.
- `frame1`: which frame of the first image to test, counted from 0.
- `image2`: the handle of the second image.
- `x2`: where the second image is drawn, in pixels from the left.
- `y2`: where the second image is drawn, in pixels from the top.
- `frame2`: which frame of the second image to test, counted from 0.

## Returns

1 if some pixel of the first frame that is not the mask colour lies on a pixel of the second frame that is not the mask colour, 0 if not.

## Things to know

- Each image is placed as `DrawImage` would place it, with its handle point at `x`,`y`. Pass the same positions you draw at.
- Only the pixels you would see count. Two sprites whose boxes overlap but whose visible parts do not touch give 0. `ImagesOverlap` tests the boxes alone.
- The mask colour is each image's own, black until `MaskImage` changes it. A frame drawn into with `SetBuffer ImageBuffer(image)` or changed by `GrabImage` is tested as it is now.
- A handle that is not an image stops the program with "Image does not exist", and a frame that the image does not have stops it with "Image frame out of range".

## See also

- `ImagesOverlap`
- `ImageRectCollide`
- `MaskImage`
- `HandleImage`
- `RectsOverlap`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

orb = LoadImage("../sprites/orb.bmp")
rover = LoadImage("../sprites/rover.bmp")
MidHandle orb
MidHandle rover

n = 0
While Not KeyHit(1)
	Cls
	Color 40,60,120 : Rect 0,0,640,480
	x = 100 + (n * 2) Mod 440
	DrawImage rover,320,240
	DrawImage orb,x,240 + Sin(n * 3) * 40

	Color 255,255,255
	If ImagesCollide(rover,320,240,0,orb,x,240 + Sin(n * 3) * 40,0) Then
		Text 10,100,"pixels touch"
	ElseIf ImagesOverlap(rover,320,240,orb,x,240 + Sin(n * 3) * 40) Then
		Text 10,100,"boxes overlap, pixels do not"
	EndIf
	Text 10,10,"Esc: quit"
	n = n + 1
	Flip
Wend
End
```
