Makes a model fade out as it gets farther from the camera, and vanish beyond a set distance.

## Parameters

- `entity`: the model to fade.
- `near#`: the distance from the camera, in world units, where the fading starts. Nearer than this, the model is drawn as usual.
- `far#`: the distance where the model has faded to nothing. At this distance and beyond it is not drawn.

## Things to know

- Between `near#` and `far#` the model's alpha falls in a straight line from its own alpha down to 0. Halfway between them it is half as solid as it would be at `near#`.
- The distance is from the camera's position to the model's position, and is worked out for each camera that draws it.
- It works on models: meshes, sprites and planes. A pivot, a camera or a light stops the program with `Entity is not a model`.
- The fade multiplies the alpha that `EntityAlpha` sets, so the two can be used together.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `EntityAlpha`
- `CameraRange`
- `EntityDistance`
- `HideEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -6
sun = CreateLight()

ball = CreateSphere(16)
EntityColor ball, 240, 170, 60
EntityAutoFade ball, 6, 16

While Not KeyHit(1)
	z# = 6 + Sin(MilliSecs() * 0.05) * 6
	PositionEntity ball, 0, 0, z
	RenderWorld
	Text 10, 10, "Distance from the camera: " + EntityDistance(cam, ball)
	Text 10, 30, "Fading from 6 to 16 units.  Esc: quit"
	Flip
Wend
End
```
