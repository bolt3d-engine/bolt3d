Sets the size of a sprite, separately along its width and its height.

## Parameters

- `sprite`: the sprite.
- `x_scale#`: the half width of the sprite in world units, so 1 gives a sprite 2 units wide. A new sprite has 1.
- `y_scale#`: the half height of the sprite in world units. A new sprite has 1.

## Things to know

- The numbers replace the earlier ones; they are not multiplied with them.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a sprite stops it with `Entity is not a sprite`.

## See also

- `CreateSprite`
- `LoadSprite`
- `HandleSprite`
- `RotateSprite`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

cam = CreateCamera()
PositionEntity cam, 0, 0, -8

sprite = CreateSprite()
EntityColor sprite, 90, 200, 255

t# = 0
While Not KeyHit(1)
	t = t + 3
	; wide and flat, then tall and thin
	ScaleSprite sprite, 2 + Sin(t) * 1.5, 2 - Sin(t) * 1.5
	RenderWorld
	Text 10, 10, "Esc: quit"
	Flip
Wend
End
```
