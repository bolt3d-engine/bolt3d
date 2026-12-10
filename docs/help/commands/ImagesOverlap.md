Tells whether the boxes of two images overlap when each is drawn at the position you give, without looking at their pixels.

## Parameters

- `image1`: the handle of the first image.
- `x1`: where the first image is drawn, in pixels from the left.
- `y1`: where the first image is drawn, in pixels from the top.
- `image2`: the handle of the second image.
- `x2`: where the second image is drawn, in pixels from the left.
- `y2`: where the second image is drawn, in pixels from the top.

## Returns

1 if the two boxes share at least one pixel, 0 if not.

## Things to know

- A box is the whole image, the mask colour included, placed as `DrawImage` would place it: each image's handle point is at its `x`,`y`. For a test that ignores the mask colour pixels, use `ImagesCollide`.
- Boxes that only touch do not overlap: a 10 pixel wide image at 0 and another at 10 give 0.
- It measures frame 0 and all frames have the same size, so it works for any frame.
- It draws nothing and uses no buffer.
- A handle that is not an image stops the program with "Image does not exist".

## See also

- `ImagesCollide`
- `ImageRectOverlap`
- `RectsOverlap`
- `ImageRectCollide`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

ship = LoadAnimImage("../sprites/ship.bmp",32,32,0,4)
orb = LoadImage("../sprites/orb.bmp")

n = 0
While Not KeyHit(1)
	Cls
	x = 100 + (n * 3) Mod 440
	Color 40,60,120 : Rect 0,0,640,480
	DrawImage ship,x,200
	DrawImage orb,300,190
	If ImagesOverlap(ship,x,200,orb,300,190) Then
		Color 255,0,0
		Text 10,100,"boxes overlap"
	Else
		Color 255,255,255
		Text 10,100,"apart"
	EndIf
	Color 255,255,255
	Text 10,10,"Esc: quit"
	n = n + 1
	Flip
Wend
End
```
