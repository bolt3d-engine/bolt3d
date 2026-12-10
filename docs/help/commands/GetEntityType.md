Returns the collision type of an entity, as `EntityType` last set it.

## Parameters

- `entity`: the entity.

## Returns

The type, from 0 to 999. An entity that never had a type returns 0.

## Things to know

- A bad handle stops the program with `Entity does not exist`.
- The type is the entity's own: children do not report their parent's.

## See also

- `EntityType`
- `Collisions`
- `EntityCollided`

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
	Text 10, 10, "Type of the ball: " + GetEntityType(ball)
	Text 10, 30, "Type of the floor: " + GetEntityType(floor)
	Text 10, 50, "Type of the camera: " + GetEntityType(cam)
	Text 10, 70, "Left, right: move.  Esc: quit"
	Flip
Wend
End
```
