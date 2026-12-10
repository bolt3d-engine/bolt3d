Takes an effect off every camera it is on and frees it. Its handle is no good afterwards.

## Parameters

- `effect`: the effect to free.

## Things to know

- `FreeEffect 0` does nothing.
- Freeing an effect twice stops the program with `Camera effect does not exist`.
- `ClearWorld` does not free effects, but it frees the cameras they were on. All effects are freed when the 3D mode closes.

## See also

- `RemoveCameraEffect`
- `EffectEnable`
- `AddCameraEffect`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 1.5, -6
CameraClsColor cam, 20,25,50
ground = CreatePlane()
floorTex = LoadTexture("../media/checker.png")
ScaleTexture floorTex, 8, 8
EntityTexture ground, floorTex
For i = 0 To 9
	lamp = CreateSphere(12)
	ScaleEntity lamp, 0.4, 0.4, 0.4
	PositionEntity lamp, (i Mod 2) * 5 - 2.5, 2.5, (i / 2) * 3
	EntityColor lamp, 255,220,140
	EntityFX lamp, 1
Next
blur = CreateBlur()
AddCameraEffect cam, blur
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	If KeyHit(57) And blur <> 0 Then FreeEffect blur : blur = 0   ; off every camera; the handle is gone
	RenderWorld
	Text 10, 10, "Space: free the blur (handle " + blur + ").  Esc: quit"
	Flip
Wend
End
```
