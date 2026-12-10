Switches special drawing effects on or off for a model, as a sum of numbers.

## Parameters

- `entity`: the model to change.
- `fx`: the effects, as one number made by adding the values you want. 0 switches all of them off, which is how a model starts.
  - 1: full brightness. The model is drawn in its own colour whatever the lights, so it does not get darker on its far side.
  - 2: vertex colours. The colours stored in the mesh's vertices are used in place of `EntityColor`.
  - 4: flat shading. Each triangle has one even shade, which shows the facets.
  - 8: no fog. The model is not tinted by the camera's fog.
  - 16: both sides. The back of every face is drawn too, which lets you look inside a model.
  - 32: vertex alpha. The model is drawn blended. With 2 added as well, the alphas stored in the vertices are used.

## Things to know

- Add the values for several effects: `EntityFX 33` is full brightness and vertex alpha. The usual number for vertex alphas is 34, which is vertex colours and vertex alpha together.
- The number replaces the old one. To keep an effect you set earlier, add it again.
- Vertex colours and vertex alphas are read only with 2. 32 alone only makes the model blended by its own `EntityAlpha`.
- Bits other than these are ignored.
- It works on models: meshes, sprites and planes. A pivot, a camera or a light stops the program with `Entity is not a model`.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `EntityAlpha`
- `EntityBlend`
- `EntityColor`
- `CameraFogMode`
- `EntityShininess`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -6
sun = CreateLight()
RotateEntity sun, 30, 50, 0

ball = CreateSphere(8)
EntityColor ball, 220, 150, 60
modes = 4
Dim fx(3)
fx(0) = 0
fx(1) = 1
fx(2) = 4
fx(3) = 16
mode = 0

While Not KeyHit(1)
	If KeyHit(57) Then mode = (mode + 1) Mod modes
	EntityFX ball, fx(mode)
	TurnEntity ball, 0.2, 0.6, 0
	RenderWorld
	Text 10, 10, "Space: next effect.  Esc: quit"
	Text 10, 30, "EntityFX " + fx(mode)
	Flip
Wend
End
```
