Sets the box that stands for an entity when a collision rule or a pick tests it as a box.

## Parameters

- `entity`: the entity.
- `x#`: the x of the box's corner with the smallest values, in the entity's own space.
- `y#`: the y of that corner.
- `z#`: the z of that corner.
- `width#`: how far the box reaches along x from `x#`.
- `height#`: how far the box reaches along y from `y#`.
- `depth#`: how far the box reaches along z from `z#`.

## Things to know

- The box is used by method 3 of `Collisions` and by `EntityPickMode` 3. Method 2 and mode 2 use the mesh and ignore it.
- A new entity has the box from -1,-1,-1 to 1,1,1, which fits a cube from `CreateCube`.
- The box turns with the entity but does not scale with it. After `ScaleEntity`, set the box to the scaled size yourself.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `Collisions`
- `EntityPickMode`
- `EntityRadius`
- `EntityType`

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

Collisions 1, 2, 3, 2

big = True
EntityBox floor, -6, -0.5, -6, 12, 1, 12
While Not KeyHit(1)
	If KeyDown(203) Then TranslateEntity ball, -0.1, 0, 0
	If KeyDown(205) Then TranslateEntity ball, 0.1, 0, 0
	TranslateEntity ball, 0, -0.1, 0
	If KeyHit(57) Then
		big = Not big
		If big Then EntityBox floor, -6, -0.5, -6, 12, 1, 12 Else EntityBox floor, -1, -1, -1, 2, 2, 2
	EndIf
	If KeyHit(19) Then
		PositionEntity ball, 0, 4, 0
		ResetEntity ball
	EndIf
	UpdateWorld
	RenderWorld
	If big Then Text 10, 10, "Box: as big as the floor" Else Text 10, 10, "Box: the default, 2 by 2 by 2"
	Text 10, 30, "Space: switch the box.  R: drop the ball again."
	Text 10, 50, "Left, right: move.  Esc: quit"
	Flip
Wend
End
```
