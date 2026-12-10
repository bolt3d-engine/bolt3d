Creates a flat white square that always turns to face the camera, and returns its handle.

## Parameters

- `parent`: an entity to attach the sprite to, or 0 for none. Leave it out for none. The sprite then moves, turns and scales with its parent.

## Returns

The handle of the new sprite, to give to the entity commands and to the sprite commands.

## Things to know

- A new sprite is 2 units wide and 2 units high, centred on its position, white and not affected by light. `ScaleSprite` changes its size and `HandleSprite` moves the point it is placed by.
- It faces the camera (view mode 1) until `SpriteViewMode` says otherwise.
- A sprite is a model, so `EntityColor`, `EntityAlpha`, `EntityTexture` and `EntityBlend` work on it. The mesh commands (`AddVertex`, `PaintMesh` and the like) stop the program with `Entity is not a mesh`.
- A `parent` that is not an entity stops the program with `Parent entity does not exist`.
- Free a sprite you no longer need with `FreeEntity`.

## See also

- `LoadSprite`
- `ScaleSprite`
- `SpriteViewMode`
- `EntityColor`
- `FreeEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

cam = CreateCamera()
PositionEntity cam, 0, 0, -10

Dim sprites(7)
For i = 0 To 7
	sprites(i) = CreateSprite()
	EntityColor sprites(i), 255 - i * 30, 80 + i * 20, 60 + i * 25
	ScaleSprite sprites(i), 0.5, 0.5
Next

angle# = 0
While Not KeyHit(1)
	angle = angle + 1.5
	For i = 0 To 7
		a# = angle + i * 45
		PositionEntity sprites(i), Cos(a) * 4, Sin(a * 2) * 2, Sin(a) * 4
	Next
	RenderWorld
	Text 10, 10, "Esc: quit"
	Flip
Wend
End
```
