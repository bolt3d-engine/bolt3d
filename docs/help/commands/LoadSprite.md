Creates a sprite from an image file, so the sprite shows the picture, and returns its handle.

## Parameters

- `file$`: the name of the image file. A relative name is looked for as `LoadTexture` looks for it.
- `texture_flags`: how the picture is used, as the flags of `LoadTexture`. 4 makes the picture masked: black is see-through and the rest is solid. Otherwise 2 blends the picture by its alpha, and any other value adds its colours to what is behind (black adds nothing). Leave it out for 1, which adds.
- `parent`: an entity to attach the sprite to, or 0 for none. Leave it out for none.

## Returns

The handle of the new sprite, or 0 when the file is missing or cannot be read.

## Things to know

- The sprite is bright whatever the lights are, and 2 units wide and 2 high, whatever the size of the picture. Use `ScaleSprite` to change that.
- Check for 0 before you use the handle: the sprite commands stop with `Entity does not exist` on it.
- Everything said for `CreateSprite` holds here too: view modes, `HandleSprite`, the entity commands, and `Parent entity does not exist` for a bad `parent`.
- Free the sprite with `FreeEntity` when you are done.

## See also

- `CreateSprite`
- `LoadTexture`
- `ScaleSprite`
- `SpriteViewMode`
- `FreeEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

cam = CreateCamera()
PositionEntity cam, 0, 0, -8

; orb.bmp is on a black background, which adds nothing in the default blend
orb = LoadSprite("../sprites/orb.bmp")
If orb = 0 Then RuntimeError "orb.bmp not found"
ScaleSprite orb, 1.5, 1.5

t# = 0
While Not KeyHit(1)
	t = t + 2
	PositionEntity orb, Cos(t) * 3, Sin(t * 2) * 1.5, 0
	RenderWorld
	Text 10, 10, "Esc: quit"
	Flip
Wend
End
```
