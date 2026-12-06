Gives the handle of the entity that another entity hangs from.

## Parameters

- `entity`: the entity whose parent you want.

## Returns

The handle of the parent, or 0 when the entity has none because it sits at the top of the world. The entity's own parent is meant, not a grandparent.

## Things to know

- A parent is given when an entity is made (`CreateCube(parent)`, `CreatePivot(parent)` and the like), by `EntityParent`, and by `CopyEntity` with its `parent` argument.
- Parenting a child to 0 with `EntityParent` puts it back at the top, and `GetParent` then gives 0.
- Walk up the family by calling `GetParent` again on the answer until it gives 0.
- A bad handle, or one that was freed, stops the program with `Entity does not exist`.

## See also

- `EntityParent`
- `GetChild`
- `CountChildren`
- `FindChild`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 3, -12
RotateEntity cam, 12, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

left = CreatePivot()
PositionEntity left, -3, 0, 0
right = CreatePivot()
PositionEntity right, 3, 0, 0
ball = CreateSphere(12, left)
PositionEntity ball, 0, 0, 2
EntityColor ball, 230, 90, 60

frame = 0
While Not KeyHit(1)
	If frame Mod 120 = 0 Then
		If GetParent(ball) = left Then EntityParent ball, right Else EntityParent ball, left
	EndIf
	frame = frame + 1
	TurnEntity left, 0, 2, 0
	TurnEntity right, 0, -2, 0
	RenderWorld
	If GetParent(ball) = left Then Text 10, 10, "parent: left pivot" Else Text 10, 10, "parent: right pivot"
	Flip
Wend
End
```
