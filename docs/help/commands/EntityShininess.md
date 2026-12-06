Sets how shiny a model is: how strongly a light leaves a bright highlight on it.

## Parameters

- `entity`: the model to change.
- `shininess#`: the shininess, from 0 to 1. 0 is dull, with no highlight, and a model starts at 0. 1 gives the strongest highlight.

## Things to know

- Only a light makes a highlight, so a model that no light falls on shows none.
- It works on models: meshes, sprites and planes. A pivot, a camera or a light stops the program with `Entity is not a model`.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `EntityColor`
- `EntityFX`
- `CreateLight`
- `LightColor`
- `EntityAlpha`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -5
sun = CreateLight()
RotateEntity sun, 30, 40, 0

ball = CreateSphere(24)
EntityColor ball, 190, 70, 70
shine# = 0

While Not KeyHit(1)
	If KeyHit(57) Then
		If shine > 0.9 Then shine = 0 Else shine = shine + 0.25
	EndIf
	EntityShininess ball, shine
	RenderWorld
	Text 10, 10, "Space: change the shininess.  Esc: quit"
	Text 10, 30, "EntityShininess = " + shine
	Flip
Wend
End
```
