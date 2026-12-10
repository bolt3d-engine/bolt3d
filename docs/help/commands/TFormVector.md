Changes a direction from one entity's space to another's, with the turns and scales of the entities but not their positions, and keeps the answer to be read with `TFormedX`, `TFormedY` and `TFormedZ`.

## Parameters

- `x#`: the X part of the direction in the source space.
- `y#`: the Y part of the direction in the source space.
- `z#`: the Z part of the direction in the source space.
- `source_entity`: the entity the numbers are measured in. 0 means the world.
- `dest_entity`: the entity whose space the answer is given in. 0 means the world.

## Things to know

- The command returns nothing. Read the answer with `TFormedX`, `TFormedY` and `TFormedZ` before the next `TFormPoint`, `TFormVector` or `TFormNormal`, which overwrite it.
- A vector has no position, so where the entities are makes no difference. Their turns and scales do: a vector of (0, 0, 3) into the space of an entity scaled by 2 on every axis comes out as (0, 0, 6) in the world.
- Use it for directions and distances, and `TFormPoint` for places.
- A direction that must stay at right angles to a surface under uneven scaling is a normal. Use `TFormNormal` for it.
- An entity scaled to 0 on an axis cannot be gone back into, and the answer can be NaN (not a number). In debug mode one warning says so for each run: `TFormVector produced NaN: an entity is scaled to 0 on an axis, or a normal is zero`.
- A bad handle, or one that was freed, in either entity argument stops the program with `Entity does not exist`.

## See also

- `TFormPoint`
- `TFormNormal`
- `TFormedX`
- `TFormedY`
- `TFormedZ`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 6, -12
RotateEntity cam, 25, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

slab = CreateCube()
ScaleEntity slab, 3, 0.5, 1
EntityColor slab, 90, 90, 110
vec = CreateSphere(8)
ScaleEntity vec, 0.25, 0.25, 0.25
EntityColor vec, 240, 90, 60
nor = CreateSphere(8)
ScaleEntity nor, 0.25, 0.25, 0.25
EntityColor nor, 80, 220, 120

While Not KeyHit(1)
	TurnEntity slab, 0, 0, 1.5
	TFormVector 1, 1, 0, slab, 0
	PositionEntity vec, TFormedX(), TFormedY(), TFormedZ()
	TFormNormal 1, 1, 0, slab, 0
	PositionEntity nor, TFormedX() * 3, TFormedY() * 3, TFormedZ() * 3
	RenderWorld
	Text 10, 10, "Red: TFormVector 1,1,0 (stretched by the scale)"
	Text 10, 30, "Green: TFormNormal 1,1,0 (length 1, tripled to show)"
	Flip
Wend
End
```
