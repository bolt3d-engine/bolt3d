Gives one entity a brush of its own: a colour, textures and effects that apply to this entity only, over whatever its surfaces already have.

## Parameters

- `entity`: the model to paint, such as a mesh or a sprite.
- `brush`: the brush to apply. The entity keeps a copy, so the brush can be freed or changed afterwards.

## Things to know

- The entity's brush multiplies the colour of each surface's own brush. A yellow entity brush on a surface that is half grey gives a darker yellow. Use `PaintMesh` to change the surfaces themselves.
- Only this entity changes. An entity made from it with `CopyEntity` keeps the old look, although the two share one mesh.
- The brush replaces the entity's earlier brush as a whole, including its effects. A cube set to `EntityFX 1` goes back to normal lighting when painted with a brush that has no `BrushFX`. Give the brush `BrushFX 1` to keep full brightness, or call `EntityFX` after `PaintEntity`.
- A `brush` that is not a brush stops the program with `Brush does not exist`. An `entity` that is not a model, such as a camera, stops it with `Entity is not a model`, and a bad handle with `Entity does not exist`.

## See also

- `PaintMesh`
- `PaintSurface`
- `CreateBrush`
- `GetSurfaceBrush`
- `EntityColor`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -8
light = CreateLight()
RotateEntity light, 40, 30, 0

plain = CreateCube()
PositionEntity plain, -2.5, 0, 0

painted = CopyEntity(plain)
PositionEntity painted, 2.5, 0, 0
brush = CreateBrush(255, 120, 40)
BrushShininess brush, 1
PaintEntity painted, brush
FreeBrush brush

While Not KeyHit(1)
	TurnEntity plain, 0.5, 1, 0
	TurnEntity painted, 0.5, 1, 0
	RenderWorld
	Text 10, 10, "Only the right cube has the brush.  Esc: quit"
	Flip
Wend
End
```
