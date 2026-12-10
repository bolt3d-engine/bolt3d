Removes an entity and everything below it from the world for good.

## Parameters

- `entity`: the entity to free. Its children, their children and so on are freed with it. 0 does nothing.

## Things to know

- The handle of the entity and the handles of all its children stop working. Using one afterwards stops the program with `Entity does not exist`, and so does freeing the same entity twice. Set the variable to 0 after freeing, so you can tell it is gone.
- To keep a child, give it another parent with `EntityParent` before you free its old one.
- Freeing a pivot is the quick way to remove a group of shapes that hang from it.
- `ClearWorld` frees every entity at once.

## See also

- `CreatePivot`
- `EntityParent`
- `HideEntity`
- `CopyEntity`
- `ClearWorld`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 3, -10
RotateEntity cam, 15, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

frame = 0
group = 0
While Not KeyHit(1)
	If frame Mod 90 = 0 Then
		If group <> 0 Then FreeEntity group
		group = CreatePivot()
		For i = -1 To 1
			ball = CreateSphere(12, group)
			PositionEntity ball, i * 2.5, 0, 0
			EntityColor ball, Rand(60, 255), Rand(60, 255), Rand(60, 255)
		Next
	EndIf
	frame = frame + 1
	TurnEntity group, 0, 1, 0
	RenderWorld
	Text 10, 10, "Every 90 frames the group is freed and a new one made"
	Text 10, 30, "Esc: quit"
	Flip
Wend
End
```
