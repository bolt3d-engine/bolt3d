Gives the position of an entity along the Z axis, which points into the screen from a camera that has not been turned.

## Parameters

- `entity`: the entity to read.
- `global`: 0 gives the position relative to the entity's parent (or the world when it has none). Any other value gives the position in the world. Leave it out for 0.

## Returns

The Z position in world units.

## Things to know

- An entity with no parent has the same local and world position, so `global` makes a difference only below a parent that is moved, turned or scaled.
- The position is the entity's own origin point, which is the centre of a shape made by `CreateCube` or `CreateSphere`.
- `EntityX` and `EntityY` give the other two axes. `PositionEntity` sets all three.
- A bad handle, or one that was freed, stops the program with `Entity does not exist`.

## See also

- `EntityX`
- `EntityY`
- `PositionEntity`
- `MoveEntity`
- `TranslateEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 3, -12
RotateEntity cam, 12, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

pivot = CreatePivot()
PositionEntity pivot, 0, 0, 4
ball = CreateSphere(12, pivot)
PositionEntity ball, 0, 0, 2
EntityColor ball, 60, 160, 230

While Not KeyHit(1)
	TurnEntity pivot, 0, 2, 0
	RenderWorld
	Text 10, 10, "local Z = " + EntityZ(ball)
	Text 10, 30, "world Z = " + EntityZ(ball, True)
	Text 10, 50, "Esc: quit"
	Flip
Wend
End
```
