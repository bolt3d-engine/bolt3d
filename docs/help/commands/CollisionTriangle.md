Returns which triangle of a mesh a collision hit, when the rule tests the triangles of the mesh.

## Parameters

- `entity`: the entity.
- `collision_index`: which record, from 1 to `CountCollisions(entity)`.

## Returns

The number of the triangle within the surface that `CollisionSurface` gives. It is 65535 for a collision of method 1 (sphere) or 3 (box), and 0 for a physics contact.

## Things to know

- Call it after `UpdateWorld`. An index below 1 or above `CountCollisions` stops the program with `Collision index out of range`. A bad handle stops it with `Entity does not exist`.
- When two triangles meet exactly at the point of contact, such as on the diagonal of a cube's face, Bolt can name the other triangle than Blitz3D does. The position and time are the same.

## See also

- `CollisionSurface`
- `CollisionEntity`
- `Collisions`
- `CountTriangles`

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

block = CreateCube()
ScaleEntity block, 0.5, 2, 2
PositionEntity block, 3, 1, 0
EntityColor block, 80, 100, 200
EntityType block, 3

ball = CreateSphere(16)
EntityColor ball, 230, 80, 60
PositionEntity ball, 0, 4, 0
EntityType ball, 1

Collisions 1, 2, 2, 2
Collisions 1, 3, 1, 2

While Not KeyHit(1)
	If KeyDown(203) Then TranslateEntity ball, -0.1, 0, 0
	If KeyDown(205) Then TranslateEntity ball, 0.1, 0, 0
	TranslateEntity ball, 0, -0.1, 0
	UpdateWorld
	RenderWorld
	For i = 1 To CountCollisions(ball)
		If CollisionEntity(ball, i) = floor Then Text 10, 10, "Triangle of the floor: " + CollisionTriangle(ball, i)
		If CollisionEntity(ball, i) = block Then Text 10, 30, "Triangle of the block: " + CollisionTriangle(ball, i)
	Next
	Text 10, 50, "The block is tested as a sphere here.  Left, right: move.  Esc: quit"
	Flip
Wend
End
```
