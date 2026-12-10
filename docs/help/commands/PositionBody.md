Puts a 2D body's origin at a place on the screen, in pixels.

## Parameters

- `body`: the handle of the body.
- `x#`: where to put the origin, x in pixels from the left.
- `y#`: where to put the origin, y in pixels from the top. y grows down the screen.

## Things to know

- The origin is the middle of a box or circle made with `CreateBoxBody` or `CreateCircleBody`, the middle of a line, and the image's handle for `CreateBody`.
- A body that moves (mass above 0) jumps there and keeps its speed.
- A static body reads the new place at once, and is swept there by the next `UpdateBodies`: whatever touches it is carried or pushed along. Move a lift or a moving platform by calling this every frame.
- A bad handle stops the program with `Body does not exist`. A number that is not finite stops it with `PositionBody: every number must be finite`.

## See also

- `RotateBody`
- `BodyX`
- `BodyY`
- `BodyVelocity`
- `UpdateBodies`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

floor = CreateLineBody(0,440,640,440)
lift = CreateBoxBody(120,16,0)
PositionBody lift,320,400
crate = CreateBoxBody(40,40,1)
PositionBody crate,320,300

t = 0
While Not KeyHit(1)
	t = t + 1
	PositionBody lift,320,330 + Sin(t * 2) * 60
	UpdateBodies
	Cls
	Color 120,120,120
	Line 0,440,640,440
	Rect BodyX(lift)-60,BodyY(lift)-8,120,16,True
	Color 255,200,0
	Rect BodyX(crate)-20,BodyY(crate)-20,40,40,False
	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
