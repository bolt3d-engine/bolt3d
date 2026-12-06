Sets how much a 2D body grips what it touches: 0 is like ice, 1 like rubber.

## Parameters

- `body`: the handle of a body.
- `friction#`: 0 or more. A body starts with 0.5. Values above 1 are allowed and grip harder.

## Things to know

- Where two bodies touch, the square root of the product of their two frictions is used. If either is 0, the pair slides freely.
- The change applies at once, also to bodies already touching, and wakes the body and what touches it.
- A value below 0 stops the program with `BodyFriction: friction must be 0 or more`. A bad handle stops it with `Body does not exist`.
- Lines and static bodies have friction too: set it on the slope as well as on the crate.

## See also

- `BodyBounce`
- `BodyGravity`
- `CreateLineBody`
- `CreateBoxBody`
- `BodyVelocity`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

slope = CreateLineBody(0,200,600,400)
BodyFriction slope,1
ice = CreateBoxBody(40,30,1)
rubber = CreateBoxBody(40,30,1)
PositionBody ice,140,215
PositionBody rubber,60,190
RotateBody ice,18
RotateBody rubber,18
BodyFriction ice,0
BodyFriction rubber,1

While Not KeyHit(1)
	UpdateBodies
	Cls
	Color 255,255,255
	Line 0,200,600,400
	Color 120,200,255
	Oval BodyX(ice)-6,BodyY(ice)-6,12,12,True
	Color 255,200,0
	Oval BodyX(rubber)-6,BodyY(rubber)-6,12,12,True
	Color 255,255,255
	Text 10,10,"Blue: friction 0   Yellow: friction 1   Esc: quit"
	Flip
Wend
End
```
