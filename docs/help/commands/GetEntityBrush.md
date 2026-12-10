Makes a new brush that is a copy of the brush on a model.

## Parameters

- `entity`: the model, such as a cube or a loaded mesh.

## Returns

The handle of a new brush holding the model's colour, alpha, shininess, blend, effects and textures.

## Things to know

- It is the model's own brush, the one set by `PaintEntity`, `EntityColor`, `EntityTexture` and the like. The brushes of its surfaces are not included.
- The brush is a copy. Changing it does not change the model until you paint it back with `PaintEntity`.
- Free it with `FreeBrush` when you are done. Its textures are released when nothing else uses them.
- An entity that is not a model, such as a camera or a light, stops the program with `Entity is not a model`. A bad entity stops it with `Entity does not exist`.

## See also

- `PaintEntity`
- `FreeBrush`
- `GetBrushTexture`
- `EntityTexture`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -6
lamp = CreateLight()

original = CreateCube()
PositionEntity original, -1.6, 0, 0
twin = CreateCube()
PositionEntity twin, 1.6, 0, 0

stones = LoadTexture("../media/stones.png")
If stones = 0 Then RuntimeError "stones.png not found"
EntityTexture original, stones
EntityColor original, 255, 200, 120

copy = GetEntityBrush(original)       ; everything the original cube has
PaintEntity twin, copy
FreeBrush copy

While Not KeyHit(1)
	TurnEntity original, 0.3, 0.5, 0
	TurnEntity twin, 0.3, 0.5, 0
	RenderWorld
	Text 10, 10, "The right cube was painted with the left cube's brush.  Esc: quit"
	Flip
Wend
End
```
