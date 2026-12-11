Places an entity at the mirror image of another entity. Put a camera there and it sees the scene as a mirror would show it.

## Parameters

- `entity`: the entity to place, usually a camera.
- `source`: the entity to mirror, usually the main camera. It may be the same entity.
- `surface`: the entity whose plane is the mirror. The plane is its local XZ plane through its position, and its +Y side is the front, as for `CreateMirror` and `CreatePlane`.

## Things to know

- Only the entity's transform is set (position, angles and scale), as a true mirror image. The camera's other settings are not copied: give the mirrored camera the same `CameraZoom`, `CameraViewport` and `CameraClsColor` (and range and fog, if you use them) yourself. `CameraZoom eye, GetCameraZoom(cam)` carries the main camera's zoom over.
- It does not follow afterwards. Call it again every frame, after the source moves.
- `ScaleEntity` on the entity ends the mirroring.
- Angles read back from the entity are whatever the mirrored matrix gives, with a negative Y scale. Do not feed them back into `RotateEntity` and expect the same placement.
- Together with `CameraClipPlane` and `RenderCamera` it makes a flat mirror or water.
- A standing wall mirror is a quad built in the XZ plane and turned upright with `RotateEntity mirror, -90, 0, 0`.
- If a scale of 0 on an axis or a position that is not a number leaves no mirror image, the entity stays as it was and, in debug mode, `MirrorEntity produced NaN: ...` is written once.
- A bad handle stops the program with `Entity does not exist` (checked for each of the three in that order). A surface that is the entity itself stops it with `MirrorEntity: an entity cannot be mirrored in itself`.

## See also

- `CameraClipPlane`
- `RenderCamera`
- `RenderCubeMap`
- `GetCameraZoom`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 110, 150, 200
glass = CreatePivot()           ; its XZ plane through y = 0 is the mirror; +Y is the front
eye = CreateCamera()            ; sees the room from the mirror image of cam
CameraViewport eye, 440, 10, 190, 140
CameraClsColor eye, 110, 150, 200
light = CreateLight()
RotateEntity light, 45, 30, 0
ground = CreatePlane()
EntityColor ground, 90, 130, 80
box = CreateCube()
PositionEntity box, 0, 1, 4
EntityColor box, 220, 60, 50
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	PositionEntity cam, 4 * Sin(t * 60), 3, -6
	PointEntity cam, box
	MirrorEntity eye, cam, glass   ; every frame, after cam has moved
	RenderWorld
	Text 10, 10, "The small view is from the mirror image of the camera.  Esc: quit"
	Text 10, 30, "Camera y = " + EntityY(cam) + ", its mirror image y = " + EntityY(eye)
	Flip
Wend
End
```
