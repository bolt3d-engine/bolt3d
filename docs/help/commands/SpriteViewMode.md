Sets how a sprite turns to face the camera: always, never, or without following the camera's roll.

## Parameters

- `sprite`: the sprite.
- `view_mode`: 1 faces the camera all the time, and a new sprite uses it. 2 is fixed: the sprite keeps the direction of the entity, which `RotateEntity` and `TurnEntity` set. 3 faces the camera, looking up or down with it, but does not roll with the camera: the sprite keeps the up direction of the entity. 4 is turned by the camera's yaw only, so seen from above or below it is foreshortened. Any other number is kept and the sprite is drawn as in mode 2.

## Things to know

- A sprite in mode 2 is a flat square in the world. Seen exactly from the side it disappears, and its back is not drawn: turned 180 degrees away from the camera it is not seen.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a sprite stops it with `Entity is not a sprite`.

## See also

- `CreateSprite`
- `RotateSprite`
- `HandleSprite`
- `RotateEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

cam = CreateCamera()
PositionEntity cam, 0, 5, -14
centre = CreatePivot()
PointEntity cam, centre

For i = 1 To 3
	s = CreateSprite()
	EntityColor s, 60 + i * 60, 220 - i * 50, 90
	PositionEntity s, (i - 2) * 4, 0, 0
	SpriteViewMode s, i
	; sprite 2 is fixed, so this turn is what it shows
	RotateEntity s, 0, 45, 0
Next

angle# = 0
While Not KeyHit(1)
	angle = angle + 1
	PositionEntity cam, Sin(angle) * 14, 5, Cos(angle) * -14
	PointEntity cam, centre
	RenderWorld
	Text 10, 10, "The camera circles sprites in modes 1, 2 and 3.  Esc: quit"
	Flip
Wend
End
```
