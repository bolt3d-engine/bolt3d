Makes a 2D body from an image, with the image's size, and returns its handle. `DrawBody` then draws the image where the body is.

## Parameters

- `image`: the handle of the image to make the body from. Its first frame gives the size.
- `mass#`: how heavy the body is. 0 makes a static body that gravity and pushes never move. A value above 0 makes a body that they move.
- `shape`: 3 makes a box of the image's size, 1 makes a circle. Leave it out for a box. A circle has a radius of half the image's smaller side, and sits on the middle of the image.

## Returns

The handle of the new body.

## Things to know

- The body's origin is the image's handle, as it is when the body is made. `MidHandle` on the image first puts the origin at its middle, which is what you want for a body that turns. `PositionBody`, `BodyX`, `BodyY` and the turn of `RotateBody` all use that point. A later change to the image's handle does not move the body.
- The body starts at 0,0. Use `PositionBody` to put it where you want it.
- The image may be freed afterwards, and the body stays in the world with its size. But `DrawBody` on it then stops the program with `DrawBody: the body's image was freed`, so keep the image while you draw the body.
- A bad image handle stops the program with `Image does not exist`.
- Any other `shape` stops the program with `CreateBody: shape must be 1 (circle) or 3 (box)`. A mass below 0 stops it with `CreateBody: mass must be 0 or more`.
- Nothing falls until you call `BodyGravity`, and nothing moves until you call `UpdateBodies`.
- Free the body with `FreeBody` when you no longer need it.

## See also

- `DrawBody`
- `PositionBody`
- `CreateBoxBody`
- `CreateCircleBody`
- `MidHandle`
- `FreeBody`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

crate = CreateImage(40,40)
SetBuffer ImageBuffer(crate)
Color 220,150,60 : Rect 0,0,40,40,True
Color 120,70,30 : Rect 0,0,40,40,False
MidHandle crate
SetBuffer BackBuffer()

ground = CreateLineBody(0,440,640,440)
box = CreateBody(crate,1)
PositionBody box,300,80
RotateBody box,30

While Not KeyHit(1)
	UpdateBodies
	Cls
	Color 120,120,120
	Line 0,440,640,440
	DrawBody box
	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
