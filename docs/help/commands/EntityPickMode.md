Chooses how an entity is tested by picks and by `EntityVisible`: not at all, as a sphere, by its triangles or as a box.

## Parameters

- `entity`: the entity.
- `pick_geometry`: 0 takes the entity out of picking, which is the default for a new entity. 1 uses a sphere around its position with the radius from `EntityRadius`. 2 uses the triangles of its mesh. 3 uses its box from `EntityBox`. Any other value is kept and never hits.
- `obscurer`: 1 lets the entity block `EntityVisible`, 0 lets that line of sight pass through it. Leave it out for 1. Picks are not affected.

## Things to know

- Without a pick mode an entity is invisible to `CameraPick`, `LinePick` and `EntityPick`, and hidden entities are never picked.
- Mode 2 only hits a mesh. An entity with no triangles, such as a pivot, is never hit by it.
- Modes 1 and 3 ignore the entity's scale: scale the radius or the box yourself. The box turns with the entity.
- A sphere, box or mesh is not hit by a line that starts inside it, and the back of a triangle is not hit.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `CameraPick`
- `LinePick`
- `EntityPick`
- `EntityVisible`
- `EntityRadius`
- `EntityBox`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80
cam = CreateCamera()
PositionEntity cam, 0, 1, -8
light = CreateLight()
RotateEntity light, 40, 30, 0

ball = CreateSphere(16)
EntityColor ball, 80, 130, 200

mark = CreateSphere(8)
ScaleEntity mark, 0.1, 0.1, 0.1
EntityColor mark, 255, 230, 0
EntityOrder mark, -1

mode = 1
While Not KeyHit(1)
	If KeyHit(11) Then mode = 0
	If KeyHit(2) Then mode = 1
	If KeyHit(3) Then mode = 2
	If KeyHit(4) Then mode = 3
	If KeyDown(203) Then TurnEntity cam, 0, 0.5, 0
	If KeyDown(205) Then TurnEntity cam, 0, -0.5, 0
	EntityPickMode ball, mode

	hit = CameraPick(cam, 320, 240)
	If hit Then
		ShowEntity mark
		PositionEntity mark, PickedX(), PickedY(), PickedZ()
	Else
		HideEntity mark
	EndIf

	RenderWorld
	Line 310, 240, 330, 240
	Line 320, 230, 320, 250
	Text 10, 10, "Pick mode of the ball: " + mode
	If hit Then Text 10, 30, "The pick hits the ball" Else Text 10, 30, "The pick hits nothing"
	Text 10, 50, "0 to 3: pick mode.  Left, right: turn.  Esc: quit"
	Flip
Wend
End
```
