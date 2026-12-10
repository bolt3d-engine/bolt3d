Gives how fast a 2D body is turning, in degrees per second.

## Parameters

- `body`: the handle of a body.

## Returns

The turning speed in degrees per second. Positive is clockwise on the screen. A static body or a line gives 0.

## Things to know

- `SpinBody` sets the spin. `PushBody` or `ForceBody` given a point off the body's centre also turns it.
- A ball rolling on the ground has a spin that grows with its speed.
- A bad handle stops the program with `Body does not exist`.

## See also

- `SpinBody`
- `BodyAngle`
- `PushBody`
- `BodyVelocityX`
- `CreateCircleBody`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

ground = CreateLineBody(0,300,640,440)
BodyFriction ground,1
ball = CreateCircleBody(20,1)
PositionBody ball,60,200
BodyFriction ball,1

While Not KeyHit(1)
	UpdateBodies
	Cls
	Color 255,255,255
	Line 0,300,640,440
	Color 255,200,0
	Oval BodyX(ball)-20,BodyY(ball)-20,40,40,True
	Color 255,255,255
	Text 10,10,"Spin: " + BodySpin(ball) + " degrees per second"
	Flip
Wend
End
```
