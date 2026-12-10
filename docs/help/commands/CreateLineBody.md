Makes a static 2D body shaped like a straight line between two points, for a floor, a wall or a ramp, and returns its handle.

## Parameters

- `x1#`: where the line starts, x in pixels.
- `y1#`: where the line starts, y in pixels.
- `x2#`: where the line ends, x in pixels.
- `y2#`: where the line ends, y in pixels.

## Returns

The handle of the new body.

## Things to know

- A line never moves by itself: it has no mass, and `PushBody`, `ForceBody`, `BodyVelocity` and `SpinBody` on it stop the program with an error that says a static body cannot be moved this way.
- Its origin is the midpoint of the line and its angle is 0. `BodyX` and `BodyY` give the midpoint. `PositionBody` and `RotateBody` move and turn it, and bodies resting on it are carried at the next `UpdateBodies`.
- A line has no thickness, but bodies still rest on it and bounce off it like any static body.
- Both ends at the same point stop the program with `CreateLineBody: the two ends must not be the same point`. A number that is not finite stops it with `CreateLineBody: every number must be finite`.
- The line is not drawn. Draw it yourself with `Line`.
- Free the body with `FreeBody` when you no longer need it.

## See also

- `CreateBoxBody`
- `CreateCircleBody`
- `CreateBody`
- `PositionBody`
- `BodyPick`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

ramp = CreateLineBody(60,200,400,360)
floor = CreateLineBody(0,440,640,440)
ball = CreateCircleBody(14,1)
PositionBody ball,100,100
BodyBounce ball,0.3

While Not KeyHit(1)
	UpdateBodies
	Cls
	Color 120,120,120
	Line 60,200,400,360
	Line 0,440,640,440
	Color 255,200,0
	Oval BodyX(ball)-14,BodyY(ball)-14,28,28,False
	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
