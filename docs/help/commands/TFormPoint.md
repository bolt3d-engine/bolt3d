Changes a point from one entity's coordinates to another's, and keeps the answer to be read with `TFormedX`, `TFormedY` and `TFormedZ`.

## Parameters

- `x#`: the point's X position in the source space.
- `y#`: the point's Y position in the source space.
- `z#`: the point's Z position in the source space.
- `source_entity`: the entity the numbers are measured from, which is the point's local space. 0 means the world.
- `dest_entity`: the entity whose space the answer is given in. 0 means the world.

## Things to know

- The command returns nothing. Read the answer with `TFormedX`, `TFormedY` and `TFormedZ` before the next `TFormPoint`, `TFormVector` or `TFormNormal`, which overwrite it.
- The position, turn and scale of the entities are all used. `TFormPoint 0, 0, 3, entity, 0` finds the world position of the point 3 units in front of the entity, wherever the entity is and however it is turned. A scale of 2 on the entity's Z axis makes that 6 world units.
- To go from the world into an entity's space, give 0 as the source and the entity as the destination.
- With both 0 the answer is the point you gave.
- Until the first transform, `TFormedX`, `TFormedY` and `TFormedZ` give 0.
- An entity scaled to 0 on an axis cannot be gone back into, and the answer can be NaN (not a number). In debug mode one warning says so for each run: `TFormPoint produced NaN: an entity is scaled to 0 on an axis, or a normal is zero`.
- A bad handle, or one that was freed, in either entity argument stops the program with `Entity does not exist`.

## See also

- `TFormedX`
- `TFormedY`
- `TFormedZ`
- `TFormVector`
- `TFormNormal`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 4, -12
RotateEntity cam, 15, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

ship = CreateCube()
ScaleEntity ship, 0.5, 0.3, 1
PositionEntity ship, 2, 0, 0
EntityColor ship, 220, 120, 40
nose = CreateSphere(8)
ScaleEntity nose, 0.3, 0.3, 0.3
EntityColor nose, 250, 230, 80

While Not KeyHit(1)
	TurnEntity ship, 0.5, 2, 0
	TFormPoint 0, 0, 3, ship, 0
	PositionEntity nose, TFormedX(), TFormedY(), TFormedZ()
	RenderWorld
	Text 10, 10, "The ball sits 3 units in front of the ship"
	Text 10, 30, "World position: " + TFormedX() + ", " + TFormedY() + ", " + TFormedZ()
	Flip
Wend
End
```
