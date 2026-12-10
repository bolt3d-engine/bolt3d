Welds one 2D body to another body, or to the world, so they keep the distance and angle they have now. Returns the joint's handle.

## Parameters

- `body1`: the handle of the first body.
- `body2`: the handle of the second body, or 0 to weld `body1` to the world, where it stands.

## Returns

The handle of the new joint. Use it with `FreeBodyJoint`.

## Things to know

- Place both bodies as you want them before you weld. The weld holds them as they are at that moment.
- Two bodies joined by any joint never collide with each other.
- At least one of the two must be a body with mass above 0. Otherwise the program stops with `CreateBodyWeld: a joint needs a body with mass above 0`. Two handles that are the same stop it with `CreateBodyWeld: a joint needs two different bodies`.
- A bad handle stops the program with `Body does not exist`.
- The joint ends when `FreeBodyJoint` removes it, or when `FreeBody` removes either body.
- `BodyJointLimits` does not work on a weld: it stops the program with `BodyJointLimits: only a pin has limits`.

## See also

- `CreateBodyPin`
- `CreateBodySpring`
- `FreeBodyJoint`
- `PositionBody`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

floor = CreateLineBody(0,440,640,440)
a = CreateBoxBody(60,20,1)
PositionBody a,300,100
b = CreateBoxBody(60,20,1)
PositionBody b,360,100
weld = CreateBodyWeld(a,b)

While Not KeyHit(1)
	If KeyHit(57) And weld <> 0
		FreeBodyJoint weld
		weld = 0
	EndIf
	UpdateBodies
	Cls
	Color 120,120,120
	Line 0,440,640,440
	Color 255,200,0
	Rect BodyX(a)-30,BodyY(a)-10,60,20,False
	Rect BodyX(b)-30,BodyY(b)-10,60,20,False
	Color 255,255,255
	Text 10,10,"Space: break the weld   Esc: quit"
	Flip
Wend
End
```
