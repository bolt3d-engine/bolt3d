Pins one 2D body to another body, or to the world, at a point, so that they can turn freely about that point. Returns the joint's handle.

## Parameters

- `body1`: the handle of the first body.
- `body2`: the handle of the second body, or 0 to pin `body1` to a fixed point of the world.
- `x#`: the x of the pin, in pixels.
- `y#`: the y of the pin, in pixels.

## Returns

The handle of the new joint. Use it with `BodyJointLimits` and `FreeBodyJoint`.

## Things to know

- Make the pin with both bodies already in place, with the point where you want the hinge. A pin to the world holds a door, a see-saw or a pendulum up.
- Two bodies joined by any joint never collide with each other.
- At least one of the two must be a body with mass above 0. Otherwise the program stops with `CreateBodyPin: a joint needs a body with mass above 0`. Two handles that are the same stop it with `CreateBodyPin: a joint needs two different bodies`.
- A bad handle stops the program with `Body does not exist`. A number that is not finite stops it with `CreateBodyPin: every number must be finite`.
- The joint ends when `FreeBodyJoint` removes it, or when `FreeBody` removes either body.
- `BodyJointLimits` can limit how far the pin turns.

## See also

- `BodyJointLimits`
- `FreeBodyJoint`
- `CreateBodyWeld`
- `CreateBodySpring`
- `CreateBody`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

bar = CreateBoxBody(200,12,1)
PositionBody bar,420,200
pin = CreateBodyPin(bar,0,320,200)
ball = CreateCircleBody(16,1)
PositionBody ball,520,100
BodyBounce ball,0.3

While Not KeyHit(1)
	UpdateBodies
	Cls
	Color 255,255,255
	Oval 316,196,8,8,True
	a# = BodyAngle(bar)
	Color 255,200,0
	x1# = 320 + Cos(a) * 200 : y1# = 200 + Sin(a) * 200
	Line 320,200,x1,y1
	Oval BodyX(ball)-16,BodyY(ball)-16,32,32,False
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
