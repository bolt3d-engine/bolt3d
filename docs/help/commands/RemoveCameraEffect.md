Takes an effect off one camera. The effect stays alive and stays on any other camera it is on.

## Parameters

- `camera`: the camera to take the effect off.
- `effect`: the effect to take off.

## Things to know

- Nothing happens if the effect was not on the camera.
- To stop an effect on every camera and keep it for later, use `EffectEnable`. To get rid of it for good, use `FreeEffect`.
- A bad handle stops the program with `Entity does not exist`, `Entity is not a camera` or `Camera effect does not exist`.

## See also

- `AddCameraEffect`
- `EffectEnable`
- `FreeEffect`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
left = CreateCamera()
CameraViewport left, 0, 0, 320, 480
CameraClsColor left, 110, 150, 200
right = CreateCamera()
CameraViewport right, 320, 0, 320, 480
CameraClsColor right, 110, 150, 200
For c = 0 To 1
	cube = CreateCube()
	PositionEntity cube, c * 3 - 1.5, 0, 6
	EntityColor cube, 220, 80, 60
Next
light = CreateLight()
blur = CreateBlur()
AddCameraEffect left, blur
AddCameraEffect right, blur
onRight = 1
While Not KeyHit(1)
	If KeyHit(57) Then
		onRight = 1 - onRight
		If onRight Then AddCameraEffect right, blur Else RemoveCameraEffect right, blur
	EndIf
	RenderWorld
	Text 10, 10, "Space: blur on the right camera on or off (now " + onRight + ").  Esc: quit"
	Flip
Wend
End
```
