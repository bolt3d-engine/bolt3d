Gives a model a colour of its own, which lighting and textures then work on.

## Parameters

- `entity`: the model to colour: a mesh such as `CreateCube` makes, a sprite or a plane.
- `red#`: the red part, from 0 (none) to 255 (full).
- `green#`: the green part, from 0 to 255.
- `blue#`: the blue part, from 0 to 255.

## Things to know

- A pivot, a camera or a light stops the program with `Entity is not a model`. A bad handle stops it with `Entity does not exist`.
- A model starts white (255,255,255), which shows the light's colour as it is. The colour is multiplied by the light, so a white model shows the colour of the light, and under a red ambient light a white model looks red.
- It changes the whole model, every surface at once.
- The colour only matters where there is light. With `AmbientLight 0,0,0` and no `CreateLight`, every model is black, unless `EntityFX 1` makes it fullbright, which shows its colour as it is.
- It does not change how see-through the model is: `EntityAlpha` does.

## See also

- `EntityAlpha`
- `EntityShininess`
- `EntityTexture`
- `AmbientLight`
- `LightColor`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
camera = CreateCamera()
PositionEntity camera, 0, 0, -8
light = CreateLight()
AmbientLight 60, 60, 60

Dim ball(2)
For i = 0 To 2
	ball(i) = CreateSphere(16)
	PositionEntity ball(i), (i - 1) * 3, 0, 0
Next
EntityColor ball(0), 255, 60, 60
EntityColor ball(1), 60, 255, 60
EntityColor ball(2), 60, 60, 255

While Not KeyHit(1)
	RenderWorld
	Text 10, 10, "Esc: quit"
	Flip
Wend
End
```
