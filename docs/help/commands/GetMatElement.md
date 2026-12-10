Reads one number from an entity's transformation matrix: the direction of one of its axes in the world, or its world position.

## Parameters

- `entity`: the entity to read.
- `row`: 0, 1 and 2 pick the entity's own X, Y and Z axis. 3 or any larger number picks the world position.
- `column`: which component of that row to read: 0 for x, 1 for y and 2 for z.

## Returns

The number. Rows 0 to 2 give a component of the arrow that an axis of the entity makes in the world: it points the way that axis points and is as long as the entity's scale on that axis, so the Z axis of an entity that is not turned or scaled is (0, 0, 1). Row 3 and above give the same numbers as `EntityX`, `EntityY` and `EntityZ` with `global` set.

## Things to know

- Everything is measured in the world, so the parents' turns, moves and scales are included.
- A negative `row`, or a `column` below 0 or above 2, stops the program with `GetMatElement index out of range`. In Blitz3D such a call reads memory outside the matrix instead.
- Scaling the entity changes the rows 0 to 2: `ScaleEntity` by 2 makes the arrows twice as long.
- A bad handle, or one that was freed, stops the program with `Entity does not exist`.

## See also

- `EntityX`
- `EntityYaw`
- `TFormVector`
- `TFormPoint`
- `RotateEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 3, -10
RotateEntity cam, 15, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

box = CreateCube()
ScaleEntity box, 0.5, 0.5, 1
EntityColor box, 60, 160, 230
tip = CreateSphere(8)
ScaleEntity tip, 0.25, 0.25, 0.25
EntityColor tip, 250, 200, 40

While Not KeyHit(1)
	TurnEntity box, 1, 2, 0.5
	x# = EntityX(box, True) + GetMatElement(box, 2, 0) * 2
	y# = EntityY(box, True) + GetMatElement(box, 2, 1) * 2
	z# = EntityZ(box, True) + GetMatElement(box, 2, 2) * 2
	PositionEntity tip, x, y, z
	RenderWorld
	Text 10, 10, "Z axis: " + GetMatElement(box, 2, 0) + ", " + GetMatElement(box, 2, 1) + ", " + GetMatElement(box, 2, 2)
	Flip
Wend
End
```
