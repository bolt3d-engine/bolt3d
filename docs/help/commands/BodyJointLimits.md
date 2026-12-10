Limits how far a pin joint may turn, in degrees.

## Parameters

- `joint`: the handle of a pin made by `CreateBodyPin`.
- `min#`: the lowest angle in degrees, counted from where body1 was when the pin was made. Negative is anticlockwise on the screen.
- `max#`: the highest angle in degrees, clockwise positive. It must not be below `min`.

## Things to know

- The angle is how far body1 has turned, relative to body2 (or the world when body2 was 0), from the position it had when the pin was made. It is not the body's own `BodyAngle`.
- A body that reaches a limit slowly may stop up to 2 degrees short of it.
- A range under 4 degrees locks the pin at about its lower limit.
- Only a pin has limits: a weld or a spring stops the program with `BodyJointLimits: only a pin has limits`. A `min` above `max` stops it with `BodyJointLimits: min must not be above max`.
- A bad handle, or one whose joint was freed, stops the program with `Body joint does not exist`.

## See also

- `CreateBodyPin`
- `FreeBodyJoint`
- `RotateBody`
- `BodyAngle`
- `CreateBodyWeld`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

img = CreateImage(240,12)
SetBuffer ImageBuffer(img)
Color 140,90,50 : Rect 0,0,240,12,True
MidHandle img
SetBuffer BackBuffer()

plank = CreateBody(img,1)
PositionBody plank,320,300
pin = CreateBodyPin(plank,0,320,300)
BodyJointLimits pin,-20,20

floor = CreateLineBody(0,460,640,460)
left = CreateLineBody(0,0,0,460)
ball = CreateCircleBody(14,2)
PositionBody ball,230,100

While Not KeyHit(1)
	UpdateBodies
	Cls
	DrawBody plank
	Color 255,255,255
	Line 0,460,640,460
	Color 255,200,0
	Oval BodyX(ball)-14,BodyY(ball)-14,28,28,True
	Color 255,255,255
	Text 10,10,"Plank angle: " + BodyAngle(plank)
	Flip
Wend
End
```
