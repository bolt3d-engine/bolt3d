Sets how strong the bright highlight of a light is on the surfaces painted with a brush.

## Parameters

- `brush`: the brush.
- `shininess#`: the strength of the highlight, from 0 (none) to 1 (full). A new brush has 0.

## Things to know

- The highlight needs a light. In an unlit scene, or on a surface with the full-bright effect (`BrushFX` 1), shininess shows nothing.
- With 0 the surface looks matt. With 1 a light leaves a bright spot on a curved surface such as a sphere.
- The value is not checked and not cut to 0 to 1.
- What the brush was already painted on keeps its old shininess. Paint again with `PaintEntity`, `PaintMesh` or `PaintSurface` to show a change.
- A specular map (`TextureRole` 2) scales the shininess per pixel, and does nothing while the shininess is 0.
- A freed or unknown brush stops the program with `Brush does not exist`.

## See also

- `EntityShininess`
- `TextureRole`
- `BrushFX`
- `CreateLight`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -7
lamp = CreateLight()
RotateEntity lamp, 40, 30, 0

Dim ball(2)
For i = 0 To 2
	ball(i) = CreateSphere(24)
	PositionEntity ball(i), (i - 1) * 2.6, 0, 0
	brush = CreateBrush(160, 60, 60)
	BrushShininess brush, i * 0.5      ; 0, 0.5 and 1
	PaintEntity ball(i), brush
	FreeBrush brush
Next

While Not KeyHit(1)
	RenderWorld
	Text 10, 10, "Shininess 0, 0.5 and 1.  Esc: quit"
	Flip
Wend
End
```
