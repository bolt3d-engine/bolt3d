Sets a rule that makes entities of one collision type stop or slide when they run into entities of another type.

## Parameters

- `source_type`: the collision type of the entities that move and are blocked, from 0 to 999.
- `destination_type`: the collision type of the entities they run into, from 0 to 999. It may be the same as `source_type`.
- `method`: how a destination is tested. 1 treats it as a sphere (its `EntityRadius`), 2 uses the triangles of its mesh, 3 uses its box (`EntityBox`). Any other value never hits anything.
- `response`: what the source does on a hit. 1 stops it at the contact, 2 slides it along the surface, 3 slides it but not farther sideways than it moved in x and z, so it does not climb slopes. Any other value slides with no limit on the distance.

## Things to know

- Give entities a type first with `EntityType`; type 0, the default, takes no part. The source is tested as a sphere of its `EntityRadius`.
- Collisions are worked out by `UpdateWorld`, not by the rule. Move the entity yourself (`TranslateEntity`, `MoveEntity`, `PositionEntity`) and the next `UpdateWorld` sweeps it from where it was to where you put it, and corrects the move.
- A rule applies from the next `UpdateWorld`. A pair of types that already has a rule keeps the first one: a second `Collisions` for the same two types changes nothing. Use `ClearCollisions` to start again.
- Method 2 only hits entities that have a mesh. A pivot or a camera is never hit by it.
- An entity is moved back to where it started that update when it hits things 10 times in one `UpdateWorld`, or is squeezed between two parallel surfaces. The tenth hit is not recorded, so `CountCollisions` never gives more than 9 for the moves of one update.
- A type outside 0 to 999 stops the program with `Collisions type must be in the range 0...999`. In Blitz3D there is no such check and the program writes outside its table of rules.
- An entity that has a dynamic body (see `EntityBody`) is never a source, but it can be a destination.

## See also

- `EntityType`
- `ClearCollisions`
- `EntityRadius`
- `EntityBox`
- `CountCollisions`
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

While Not KeyHit(1)
	If KeyDown(203) Then TranslateEntity ball, -0.1, 0, 0
	If KeyDown(205) Then TranslateEntity ball, 0.1, 0, 0
	TranslateEntity ball, 0, -0.1, 0
	UpdateWorld
	RenderWorld
	Text 10, 10, "Height of the ball: " + EntityY(ball)
	Text 10, 30, "Left, right: move.  Esc: quit"
	Flip
Wend
End
```
