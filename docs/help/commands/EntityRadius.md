Sets the size of the sphere that stands for an entity in collisions and sphere picks, and so how close it comes to what it hits.

## Parameters

- `entity`: the entity.
- `x_radius#`: the radius in world units. It is the radius sideways (x and z). Every entity starts with 1.
- `y_radius#`: the radius up and down. With 0, the default, it equals `x_radius#`; any other value makes the sphere an ellipsoid.

## Things to know

- The radius is set on the entity and does not change its picture. A sphere made by `CreateSphere` has a radius of 1, so scale it to the same size with `ScaleEntity` when you change the radius.
- A moving entity is tested as this sphere against whatever the rule of `Collisions` names. An entity that rests on a floor sits with its position one radius above it.
- Set the radius before the entity is placed. A radius that grows while the entity rests on a floor leaves the sphere inside it, and then it falls through.
- Any number is kept, 0 and negative numbers included, without an error.
- With `EntityPickMode` 1 the same sphere is what `LinePick` and `CameraPick` hit, and a destination of method 1 in `Collisions` is tested as this sphere.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `EntityType`
- `EntityBox`
- `Collisions`
- `EntityPickMode`
- `ScaleEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80
cam = CreateCamera()
PositionEntity cam, 0, 5, -12
RotateEntity cam, 20, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

floor = CreateCube()
ScaleEntity floor, 8, 0.5, 6
PositionEntity floor, 0, -0.5, 0
EntityColor floor, 80, 130, 80
EntityType floor, 2

Dim ball(3)
Dim size#(3)
size(1) = 0.5
size(2) = 1
size(3) = 2
For i = 1 To 3
	ball(i) = CreateSphere(16)
	ScaleEntity ball(i), size(i), size(i), size(i)
	EntityColor ball(i), 230, 80 + i * 40, 60
	PositionEntity ball(i), (i - 2) * 4, 5, 0
	EntityType ball(i), 1
	EntityRadius ball(i), size(i)
Next
Collisions 1, 2, 2, 2

While Not KeyHit(1)
	For i = 1 To 3
		TranslateEntity ball(i), 0, -0.1, 0
	Next
	UpdateWorld
	RenderWorld
	For i = 1 To 3
		Text 10, 10 + i * 20, "Radius " + size(i) + ": height " + EntityY(ball(i))
	Next
	Text 10, 90, "Esc: quit"
	Flip
Wend
End
```
