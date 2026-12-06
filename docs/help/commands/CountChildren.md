Returns how many entities hang directly below an entity.

## Parameters

- `entity`: the entity to ask about.

## Returns

The number of children of `entity`, 0 when it has none. A child's own children are not counted.

## Things to know

- An entity becomes a child when it is created with this entity as its `parent`, or when `EntityParent` puts it there. Freeing a child, or giving it another parent, lowers the count.
- Use the count with `GetChild`, which takes a place from 1 up to this number, to visit every child.
- `FreeEntity` on the parent frees all its children too.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `GetChild`
- `GetParent`
- `EntityParent`
- `FindChild`
- `CreatePivot`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -10
sun = CreateLight()
row = CreatePivot()

While Not KeyHit(1)
	If KeyHit(57) And CountChildren(row) < 8 Then
		ball = CreateSphere(12, row)
		ScaleEntity ball, 0.4, 0.4, 0.4
		n = CountChildren(row)
		PositionEntity ball, (n - 1) * 1.2 - 4.2, 0, 0
	EndIf
	RenderWorld
	Text 10, 10, "Space: add a sphere to the row (at most 8).  Esc: quit"
	Text 10, 30, "CountChildren(row) = " + CountChildren(row)
	Flip
Wend
End
```
