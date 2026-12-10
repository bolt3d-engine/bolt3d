Makes every image loaded or created from now on take its handle at its middle instead of its top-left corner.

## Parameters

- `enable`: 1 (or any value other than 0) turns it on for the images made from now on, and 0 turns it off again.

## Things to know

- It is off at the start of a program, so a new image has its handle at 0,0 and `DrawImage` puts its top-left corner at the point you give.
- With it on, `LoadImage`, `LoadAnimImage` and `CreateImage` set the handle to half the width and half the height, rounded down. The point you give to `DrawImage` is then the centre of the picture.
- Images that already exist keep their handle. `MidHandle` and `HandleImage` change one image at any time.
- `CopyImage` is not affected: a copy has the handle of the image it came from.

## See also

- `MidHandle`
- `HandleImage`
- `ImageXHandle`
- `LoadImage`
- `CreateImage`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

AutoMidHandle True
centred = LoadImage("../sprites/orb.bmp")
AutoMidHandle False
cornered = LoadImage("../sprites/orb.bmp")

While Not KeyHit(1)
	Cls
	Color 255,255,255
	Line 190,240,210,240 : Line 200,230,200,250
	Line 390,240,410,240 : Line 400,230,400,250
	DrawImage centred,200,240
	DrawImage cornered,400,240
	Text 120,300,"centre handle"
	Text 320,300,"corner handle"
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
