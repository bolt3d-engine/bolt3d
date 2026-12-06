Draws a 2D body's image on the current buffer, at the body's place and turned by the body's angle.

## Parameters

- `body`: the handle of a body made with `CreateBody`.
- `frame`: the frame of the image to draw. Leave it out for frame 0.

## Things to know

- The image is the one the body was made from. Its handle, as it was when the body was made, lands on `BodyX` and `BodyY`, rounded to whole pixels, and the image is turned by `BodyAngle`.
- The image is masked as `DrawImage` masks it. At an angle of 0 it looks exactly as `DrawImage` draws it at that place.
- Draw after `UpdateBodies` in the same frame, so the picture matches the world.
- A body made with `CreateBoxBody`, `CreateCircleBody` or `CreateLineBody` has no image: it stops the program with `DrawBody: this body has no image; make it with CreateBody`.
- If the image was freed, the program stops with `DrawBody: the body's image was freed`. A `frame` below 0 or past the last frame stops it with `Image frame out of range`.
- A bad handle stops the program with `Body does not exist`.
- Drawing on the back buffer shows on screen only after `Flip`.

## See also

- `CreateBody`
- `BodyX`
- `BodyAngle`
- `DrawImage`
- `MidHandle`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

img = LoadImage("../sprites/orb.bmp")
MidHandle img

floor = CreateLineBody(0,440,640,440)
orb = CreateBody(img,1,1)
PositionBody orb,320,60
BodyBounce orb,0.5
SpinBody orb,120

While Not KeyHit(1)
	UpdateBodies
	Cls
	Color 120,120,120
	Line 0,440,640,440
	DrawBody orb
	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
