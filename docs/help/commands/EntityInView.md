Tells whether an entity may be seen by a camera, 1 if it is inside the camera's view and 0 if it is not.

## Parameters

- `entity`: the entity to test.
- `camera`: the camera to test against.

## Returns

1 when the entity is in the camera's view volume, 0 when it is not. The view volume is the pyramid between the camera's near and far distances (`CameraRange`) and its field of view (`CameraZoom`), cut to its viewport.

## Things to know

- For a mesh the test uses its bounding box, not its triangles, and it says 0 only when the box is clear of the volume. Any other entity, such as a pivot, a sprite or a plane, counts when its position is in the volume.
- Nothing in front of the entity is looked at, so a wall between the camera and the entity does not make the answer 0. A hidden entity can still answer 1.
- A bad handle stops the program with `Entity does not exist`. A `camera` that is not a camera stops it with `Entity is not a camera`.

## See also

- `CameraRange`
- `CameraZoom`
- `EntityDistance`
- `EntityVisible`
- `HideEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -8
sun = CreateLight()

ball = CreateSphere(12)
EntityColor ball, 90, 190, 240

While Not KeyHit(1)
	x# = Sin(MilliSecs() * 0.04) * 10
	PositionEntity ball, x, 0, 0
	RenderWorld
	Text 10, 10, "x = " + x
	Text 10, 30, "EntityInView = " + EntityInView(ball, cam)
	Text 10, 50, "Esc: quit"
	Flip
Wend
End
```
