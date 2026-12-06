Removes a joint, so that the bodies it held move freely again.

## Parameters

- `joint`: a handle from `CreateBallJoint`, `CreateHingeJoint`, `CreateFixedJoint` or `CreateSpringJoint`.

## Things to know

- The handle stops existing. Use it again and the program stops with `Joint does not exist`; set your variable to 0 after the call.
- A joint that went with one of its bodies is not an error: it is forgotten and nothing more happens.
- The bodies stay. Free them with `FreeEntityBody` or `FreeEntity`.
- `Graphics3D` again forgets every joint handle.

## See also

- `CreateBallJoint`
- `CreateHingeJoint`
- `CreateFixedJoint`
- `CreateSpringJoint`
- `FreeEntityBody`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 3, -14
light = CreateLight()
RotateEntity light, 50, 20, 0
WorldGravity 0, -10, 0

weight = CreateSphere(16)
PositionEntity weight, -4, 4, 0
EntityColor weight, 220, 60, 60
EntityBody weight, 2
joint = CreateBallJoint(weight, 0, 0, 4, 0)

While Not KeyHit(1)
	If KeyHit(57) And joint <> 0
		FreeJoint joint
		joint = 0
	EndIf
	UpdateWorld
	RenderWorld
	Text 10, 10, "Space: cut the rope.  Esc: quit"
	Flip
Wend
End
```
