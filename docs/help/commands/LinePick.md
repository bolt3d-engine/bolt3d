Finds the first pickable entity along a straight line, or along a thick one that has a radius.

## Parameters

- `x#`: the x of the start of the line, in world space.
- `y#`: the y of the start of the line.
- `z#`: the z of the start of the line.
- `dx#`: how far the line goes along x.
- `dy#`: how far the line goes along y.
- `dz#`: how far the line goes along z. The line ends at the start plus this move, so its length matters.
- `radius#`: the radius of the sphere swept along the line. 0, the default, is a thin ray.

## Returns

The handle of the nearest entity hit, or 0 when nothing was hit. `PickedX`, `PickedEntity` and the other `Picked` commands then give the details.

## Things to know

- Only entities with a pick mode above 0 (see `EntityPickMode`) can be hit, and hidden ones never are.
- A line that starts inside a sphere, a box or a mesh does not hit it.
- A radius makes the line catch what a thin ray would pass beside. The position it gives is where the sphere touched.
- Of two hits at the same distance, the entity created later is the one returned.

## See also

- `CameraPick`
- `EntityPick`
- `EntityPickMode`
- `PickedEntity`
- `PickedX`
- `EntityVisible`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80
cam = CreateCamera()
PositionEntity cam, 0, 0, -14
light = CreateLight()
RotateEntity light, 40, 30, 0

cube = CreateCube()
PositionEntity cube, -3, 0, 0
EntityColor cube, 200, 80, 60
EntityPickMode cube, 2

ball = CreateSphere(16)
PositionEntity ball, 3, 0, 0
EntityColor ball, 80, 130, 200
EntityPickMode ball, 1

beam = CreateCube()
EntityColor beam, 255, 255, 255
mark = CreateSphere(8)
ScaleEntity mark, 0.2, 0.2, 0.2
EntityColor mark, 255, 230, 0
EntityOrder mark, -1

y# = 1.4
While Not KeyHit(1)
	If KeyDown(200) Then y = y + 0.03
	If KeyDown(208) Then y = y - 0.03
	radius# = 0
	If KeyDown(57) Then radius = 0.5

	hit = LinePick(-8, y, 0, 16, 0, 0, radius)
	ScaleEntity beam, 8, 0.02 + radius, 0.02 + radius
	PositionEntity beam, 0, y, 0
	If hit Then
		ShowEntity mark
		PositionEntity mark, PickedX(), PickedY(), PickedZ()
	Else
		HideEntity mark
	EndIf

	RenderWorld
	If hit = cube Then Text 10, 10, "The line hits the cube"
	If hit = ball Then Text 10, 10, "The line hits the ball"
	If hit = 0 Then Text 10, 10, "The line hits nothing"
	Text 10, 30, "Up, down: move the line.  Space (held): give it a radius of 0.5."
	Text 10, 50, "Esc: quit"
	Flip
Wend
End
```
