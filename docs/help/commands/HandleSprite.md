Chooses which point of a sprite sits at the sprite's position.

## Parameters

- `sprite`: the sprite.
- `x_handle#`: the point across the sprite, from -1 (the left edge) to 1 (the right edge). 0 is the middle, which a new sprite uses.
- `y_handle#`: the point up the sprite, from -1 to 1 as for `x_handle#`. 0 is the middle.

## Things to know

- With the handle at -1, 0 the sprite's left edge is at its position; with 0, -1 the bottom edge is there, so the sprite stands on that point.
- The handle stays when you move the sprite, and `CreateSprite` gives each new sprite 0, 0.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a sprite stops it with `Entity is not a sprite`.

## See also

- `ScaleSprite`
- `RotateSprite`
- `SpriteViewMode`
- `CreateSprite`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

cam = CreateCamera()
PositionEntity cam, 0, 0, -8

; both sprites sit at the same height, y = 0
centre = CreateSprite()
EntityColor centre, 255, 200, 60
PositionEntity centre, -2.5, 0, 0

standing = CreateSprite()
EntityColor standing, 80, 220, 120
PositionEntity standing, 2.5, 0, 0
HandleSprite standing, 0, -1

angle# = 0
While Not KeyHit(1)
	angle = angle + 2
	RotateSprite centre, angle
	RotateSprite standing, angle
	RenderWorld
	Text 10, 10, "Left: middle handle.  Right: handle at the bottom.  Esc: quit"
	Flip
Wend
End
```
