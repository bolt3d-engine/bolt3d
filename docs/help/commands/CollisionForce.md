Returns how hard a physics contact pushed in the last `UpdateWorld`. This command is Bolt's own and does not exist in Blitz3D.

## Parameters

- `entity`: the entity, normally one with a body from `EntityBody`.
- `collision_index`: which record, from 1 to `CountCollisions(entity)`.

## Returns

The force of the contact. A crate of mass 10 resting under a gravity of 20 gives about 200. It is 0 for a collision found by the `Collisions` rules, which have no force.

## Things to know

- A body that is asleep reports nothing, so `CountCollisions` is 0 and there is no record to read. Bodies that rest for a while fall asleep. Read the force while the count is above 0, and keep the last value in a variable if the program needs it later.
- An index below 1 or above `CountCollisions` stops the program with `Collision index out of range`. A bad handle stops it with `Entity does not exist`.
- The contacts are those of the last physics step of the update. There is one record for each touching pair, on both entities.

## See also

- `EntityBody`
- `CountCollisions`
- `CollisionEntity`
- `WorldGravity`
- `WakeEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80
cam = CreateCamera()
PositionEntity cam, 0, 4, -12
light = CreateLight()
RotateEntity light, 40, 30, 0
WorldGravity 0, -20, 0

ground = CreateCube()
ScaleEntity ground, 8, 0.5, 8
PositionEntity ground, 0, -0.5, 0
EntityColor ground, 80, 130, 80
EntityBody ground, 0

crate = CreateCube()
EntityColor crate, 200, 140, 60
PositionEntity crate, 0, 5, 0
EntityBody crate, 10

force# = 0
While Not KeyHit(1)
	If KeyHit(57) Then
		PositionEntity crate, 0, 5, 0
		ResetEntity crate
	EndIf
	UpdateWorld
	If CountCollisions(crate) > 0 Then force = CollisionForce(crate, 1)
	RenderWorld
	Text 10, 10, "Contacts now: " + CountCollisions(crate)
	Text 10, 30, "Force of the last contact: " + force
	Text 10, 50, "Space: drop the crate again.  Esc: quit"
	Flip
Wend
End
```
