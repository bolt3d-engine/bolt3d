Gives the handle of one of an entity's children, picked by its place in the list, counting from 1.

## Parameters

- `entity`: the parent.
- `index`: the number of the child. 1 is the first child, and `CountChildren(entity)` is the last. The children are in the order they were attached to the parent.

## Returns

The handle of that child, or 0 when `index` is 0, negative or larger than the number of children.

## Things to know

- Only direct children are counted. Grandchildren are the children of the children.
- A new child goes to the end of the list, and `EntityParent` appends the entity it moves in the same way.
- Freeing a child shifts the later ones down by one place.
- A bad handle, or one that was freed, stops the program with `Entity does not exist`. An `index` outside the list does not stop the program: it returns 0.

## See also

- `CountChildren`
- `FindChild`
- `GetParent`
- `EntityParent`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 2, -10
RotateEntity cam, 10, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

row = CreatePivot()
For i = 1 To 5
	cube = CreateCube(row)
	PositionEntity cube, (i - 3) * 2.2, 0, 0
	EntityColor cube, 90, 90, 90
Next

frame = 0
While Not KeyHit(1)
	chosen = (frame / 30) Mod CountChildren(row) + 1
	For i = 1 To CountChildren(row)
		child = GetChild(row, i)
		If i = chosen Then EntityColor child, 250, 200, 40 Else EntityColor child, 90, 90, 90
	Next
	frame = frame + 1
	RenderWorld
	Text 10, 10, "GetChild(row, " + chosen + ") is lit"
	Flip
Wend
End
```
