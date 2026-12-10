Rolls a sprite in its own flat plane, so the picture spins in place.

## Parameters

- `sprite`: the sprite.
- `angle#`: the roll in degrees. The angle replaces the earlier one; it is not added to it. A new sprite has 0.

## Things to know

- Call it every frame with a growing angle to make a sprite spin.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a sprite stops it with `Entity is not a sprite`.
- The roll works in every view mode. `SpriteViewMode` chooses how the sprite faces the camera; in mode 1 the roll is counted from the screen, so a roll of 0 always looks upright.

## See also

- `ScaleSprite`
- `SpriteViewMode`
- `HandleSprite`
- `CreateSprite`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

cam = CreateCamera()
PositionEntity cam, 0, 0, -6

sprite = CreateSprite()
EntityColor sprite, 255, 160, 40
; a sprite is a plain square, so turning it is easy to see; the second one stays still
still = CreateSprite()
PositionEntity still, -3, 0, 0
PositionEntity sprite, 3, 0, 0
ScaleSprite sprite, 0.8, 0.8
ScaleSprite still, 0.8, 0.8

angle# = 0
While Not KeyHit(1)
	angle = angle + 2
	RotateSprite sprite, angle
	RenderWorld
	Text 10, 10, "Right: RotateSprite, left: not turned.  Esc: quit"
	Flip
Wend
End
```
