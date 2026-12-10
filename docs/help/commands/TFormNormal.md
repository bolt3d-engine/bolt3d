Changes a surface normal from one entity's space to another's and makes its length 1, and keeps the answer to be read with `TFormedX`, `TFormedY` and `TFormedZ`.

## Parameters

- `x#`: the X part of the normal in the source space.
- `y#`: the Y part of the normal in the source space.
- `z#`: the Z part of the normal in the source space.
- `source_entity`: the entity the numbers are measured in. 0 means the world.
- `dest_entity`: the entity whose space the answer is given in. 0 means the world.

## Things to know

- The command returns nothing. Read the answer with `TFormedX`, `TFormedY` and `TFormedZ` before the next `TFormPoint`, `TFormVector` or `TFormNormal`, which overwrite it.
- The answer has length 1 (except for a normal of zero length, below), so a normal of (0, 0, 3) into a scaled entity's space still gives a length of 1.
- A normal is not moved by where the entities are. Under uneven scaling it is not changed the way `TFormVector` changes a direction: it stays at right angles to the surface that was scaled.
- With a normal of (0, 0, 0) the answer is NaN (not a number). In debug mode one warning says so for each run: `TFormNormal produced NaN: an entity is scaled to 0 on an axis, or a normal is zero`.
- A bad handle, or one that was freed, in either entity argument stops the program with `Entity does not exist`.

## See also

- `TFormVector`
- `TFormPoint`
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
