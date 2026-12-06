Joins two 2D bodies with a spring that pulls them towards a rest length, and returns the joint's handle.

## Parameters

- `body1`: the handle of the first body.
- `body2`: the handle of the second body. It must be a body: 0 does not mean the world here.
- `length#`: the rest length of the spring, in pixels, measured between the centres of mass of the two bodies. It must be more than 0.
- `frequency#`: how many times a second the spring swings. 0 makes a rigid rod. Values above 30 are used as 30. It must not be below 0.
- `damping#`: how fast the swinging dies down. 0 is none, and 1 is just enough that the bodies do not overshoot. It must not be below 0.

## Returns

The handle of the new joint. Use it with `FreeBodyJoint`.

## Things to know

- To hang something from a fixed point, make a static body (mass 0) at that point and join the spring to it.
- Two bodies joined by any joint never collide with each other.
- At least one of the two must be a body with mass above 0. Otherwise the program stops with `CreateBodySpring: a joint needs a body with mass above 0`. Two handles that are the same stop it with `CreateBodySpring: a joint needs two different bodies`.
- A `length#` of 0 or less stops the program with `CreateBodySpring: length must be more than 0`. A negative `frequency#` stops it with `CreateBodySpring: frequency must be 0 or more`, and a negative `damping#` with `CreateBodySpring: damping must be 0 or more`.
- A bad handle, including 0, stops the program with `Body does not exist`.
- The joint ends when `FreeBodyJoint` removes it, or when `FreeBody` removes either body.

## See also

- `CreateBodyPin`
- `CreateBodyWeld`
- `FreeBodyJoint`
- `CreateBoxBody`
- `PositionBody`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

anchor = CreateBoxBody(10,10,0)
PositionBody anchor,320,60
weight = CreateCircleBody(20,1)
PositionBody weight,320,200
spring = CreateBodySpring(anchor,weight,140,1.5,0.1)

While Not KeyHit(1)
	If KeyHit(57) Then BodyVelocity weight,200,-300
	UpdateBodies
	Cls
	Color 255,255,255
	Line BodyX(anchor),BodyY(anchor),BodyX(weight),BodyY(weight)
	Color 255,200,0
	Oval BodyX(weight)-20,BodyY(weight)-20,40,40,False
	Text 10,10,"Space: kick   Esc: quit"
	Flip
Wend
End
```
