Sets the drawing order of a model or a camera, to make it draw behind or in front of everything else regardless of distance.

## Parameters

- `entity`: a model or a camera.
- `order`: the order. 0, the default, draws the model in the normal way, hidden by whatever is nearer the camera. A number above 0 draws it before the others, behind everything. A number below 0 draws it after the others, in front of everything.

## Things to know

- A model with an order other than 0 is drawn without checking depth. Models with orders are drawn highest number first, so the lowest number ends up on top. Models with the same order are drawn in the order they were created.
- A sky box is one use: with an order above 0 it draws behind the world however near it is. A weapon or a marker that must never be hidden by a wall is another, with an order below 0.
- For a camera, the order decides which camera draws first when a program has several: the highest number draws first.
- An entity that is not a model or a camera, such as a pivot or a light, stops the program with `Entity is not a model or camera`. A bad handle stops it with `Entity does not exist`.
- A model with an order other than 0 does not cast shadows.

## See also

- `EntityAlpha`
- `CameraViewport`
- `CreateCamera`
- `EntityFX`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -8
sun = CreateLight()

wall = CreateCube()
ScaleEntity wall, 1.5, 3, 0.3
PositionEntity wall, 0, 0, 0
EntityColor wall, 200, 80, 70
ball = CreateSphere(16)
PositionEntity ball, 0, 0, 3
EntityColor ball, 240, 220, 90

front = 0
While Not KeyHit(1)
	If KeyHit(57) Then front = 1 - front
	If front Then EntityOrder ball, -1 Else EntityOrder ball, 0
	TurnEntity ball, 0, 1, 0
	PositionEntity ball, Sin(MilliSecs() * 0.1) * 2, 0, 3
	RenderWorld
	Text 10, 10, "Space: EntityOrder of the ball -1 or 0 (now " + (front * -1) + ")"
	Text 10, 30, "The ball is behind the wall.  Esc: quit"
	Flip
Wend
End
```
