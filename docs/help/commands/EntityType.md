Gives an entity a collision type, a number that `Collisions` rules use to decide what collides with what.

## Parameters

- `entity`: the entity.
- `collision_type`: the type, from 0 to 999. 0 is the default and takes the entity out of every collision.
- `recursive`: 1 gives the same type to every child, grandchild and so on as well. 0, the default, changes only this entity.

## Things to know

- The type does nothing alone. `Collisions` says which type collides with which, and `UpdateWorld` carries it out.
- Setting a type also resets the entity, as `ResetEntity` does: its next `UpdateWorld` sweeps from where it is now.
- A type outside 0 to 999 stops the program with `EntityType ID must be in the range 0...999`. A bad handle stops it with `Entity does not exist`.
- `GetEntityType` reads the type back.

## See also

- `GetEntityType`
- `Collisions`
- `EntityRadius`
- `EntityBox`
- `ResetEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80
cam = CreateCamera()
PositionEntity cam, 0, 5, -10
RotateEntity cam, 25, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

floor = CreateCube()
ScaleEntity floor, 6, 0.5, 6
PositionEntity floor, 0, -0.5, 0
EntityColor floor, 80, 130, 80
EntityType floor, 2

ball = CreateSphere(16)
EntityColor ball, 230, 80, 60
PositionEntity ball, 0, 4, 0
EntityType ball, 1

Collisions 1, 2, 2, 2

floorType = 2
While Not KeyHit(1)
	If KeyDown(203) Then TranslateEntity ball, -0.1, 0, 0
	If KeyDown(205) Then TranslateEntity ball, 0.1, 0, 0
	TranslateEntity ball, 0, -0.1, 0
	If KeyHit(57) Then
		floorType = 2 - floorType
		EntityType floor, floorType
	EndIf
	If KeyHit(19) Then
		PositionEntity ball, 0, 4, 0
		ResetEntity ball
	EndIf
	UpdateWorld
	RenderWorld
	Text 10, 10, "Type of the floor: " + floorType + "  (the rule is for 2)"
	Text 10, 30, "Space: switch it between 2 and 0.  R: drop the ball again."
	Text 10, 50, "Left, right: move.  Esc: quit"
	Flip
Wend
End
```
