Removes an entity's physics body. The entity stays where it is and is no longer simulated.

## Parameters

- `entity`: the entity whose body is removed.

## Things to know

- An entity that has no body is left alone, without an error.
- Without its body the entity no longer falls or collides with bodies. Other bodies that rested on it fall.
- Joints made with the body are removed with it, and `JointLimits` on such a joint then stops the program. `FreeJoint` on it does nothing.
- `FreeEntity` removes the body as well, so you only need this to keep the entity.

## See also

- `EntityBody`
- `FreeJoint`
- `FreeEntity`
- `WakeEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 3, -12
light = CreateLight()
RotateEntity light, 50, 20, 0
WorldGravity 0, -10, 0

ground = CreateCube()
ScaleEntity ground, 10, 0.5, 10
PositionEntity ground, 0, -0.5, 0
EntityBody ground, 0

box = CreateCube()
PositionEntity box, 0, 3, 0
EntityColor box, 220, 150, 50
EntityBody box, 2

hasBody = True
While Not KeyHit(1)
	If KeyHit(57) And hasBody
		FreeEntityBody box
		hasBody = False
	EndIf
	UpdateWorld
	RenderWorld
	Text 10, 10, "Space: free the body (the box then stays put).  Esc: quit"
	Flip
Wend
End
```
