Sets the special drawing effects of a brush, as a sum of effect numbers.

## Parameters

- `brush`: the brush.
- `fx`: the effects added together: 1 full-bright (ignores the lights), 2 uses the vertex colours, 4 flat shading, 8 ignores fog, 16 draws both sides of each triangle, 32 uses alpha blending with the vertex alpha. 0, the default, turns them all off.

## Things to know

- Full-bright (1) draws the surface in its own colour whatever the lights are. A sphere with 1 in a dark scene still shows its colour but has no shading.
- Two-sided (16) is for flat shapes you see from behind. Without it a triangle is drawn only from its front.
- Vertex alpha (32) does not read the vertices' alphas by itself. Add 2 as well (34) to use the vertices' colours and alphas.
- Setting `fx` replaces all the effects, so add every number you want in one call.
- What the brush was already painted on keeps its old effects. Paint again with `PaintEntity`, `PaintMesh` or `PaintSurface` to show a change.
- A freed or unknown brush stops the program with `Brush does not exist`.

## See also

- `EntityFX`
- `BrushBlend`
- `BrushShininess`
- `PaintEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -6
lamp = CreateLight()
RotateEntity lamp, 40, 30, 0
AmbientLight 20, 20, 20

shaded = CreateSphere(24)
PositionEntity shaded, -1.6, 0, 0
bright = CreateSphere(24)
PositionEntity bright, 1.6, 0, 0

brush = CreateBrush(230, 120, 40)
PaintEntity shaded, brush
BrushFX brush, 1                   ; full-bright
PaintEntity bright, brush
FreeBrush brush

While Not KeyHit(1)
	RenderWorld
	Text 10, 10, "Left: lit.  Right: full-bright.  Esc: quit"
	Flip
Wend
End
```
