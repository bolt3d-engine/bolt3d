Hides an entity and everything below it, so they are no longer drawn, picked or tested for collisions.

## Parameters

- `entity`: the entity to hide. Its children are hidden with it.

## Things to know

- The entity keeps its place, its name, its colour and its children. `ShowEntity` brings it back exactly as it was.
- A hidden entity is not drawn by `RenderWorld`, `LinePick` and the other picks do not hit it, and `UpdateWorld` leaves it out, so it takes no part in collisions.
- A child that is shown with `ShowEntity` stays hidden while any of its parents is hidden.
- The handle stays valid, so the entity can come back later. A freed entity cannot.
- Hiding an entity that is already hidden does nothing. `CopyEntity` gives a copy that is shown, even of a hidden entity.
- A bad handle, or one that was freed, stops the program with `Entity does not exist`.

## See also

- `ShowEntity`
- `FreeEntity`
- `EntityAlpha`
- `CopyEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 2, -10
RotateEntity cam, 10, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

group = CreatePivot()
For i = -1 To 1
	cube = CreateCube(group)
	PositionEntity cube, i * 3, 0, 0
	EntityColor cube, 80 + i * 70, 120, 220 - i * 70
Next
mark = CreateSphere(12)
PositionEntity mark, 0, 2.5, 0
EntityColor mark, 250, 200, 40

frame = 0
While Not KeyHit(1)
	frame = frame + 1
	TurnEntity mark, 0, 3, 0
	If frame Mod 60 = 0 Then HideEntity group
	If frame Mod 60 = 30 Then ShowEntity group
	RenderWorld
	Text 10, 10, "The three cubes hang from one pivot; the ball does not"
	Flip
Wend
End
```
