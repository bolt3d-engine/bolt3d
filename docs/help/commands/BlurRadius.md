Sets how strongly a blur effect blurs the picture.

## Parameters

- `blur`: a blur effect made by `CreateBlur`.
- `pixels#`: the radius, in pixels of a picture 480 pixels high. It starts at 4.

## Things to know

- The radius is scaled to the height of the picture drawn into, so the blur looks the same at any resolution.
- A radius must be 0 or more. A negative one, or one that is not a number, stops the program with `BlurRadius: value must be 0 or more`.
- A radius above 64 acts as 64, without an error.
- An effect of another kind stops the program with `Camera effect is not a blur`.

## See also

- `CreateBlur`
- `AddCameraEffect`
- `DepthOfFieldRadius`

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
	v# = 4 + 4 * Sin(t * 90)
	BlurRadius blur, v   ; between 0 and 8 pixels
	RenderWorld
	Text 10, 10, "Blur radius " + Int(v * 100) / 100.0 + "  Esc: quit"
	Flip
Wend
End
```
