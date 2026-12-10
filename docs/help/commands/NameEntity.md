Gives an entity a name, so the program can look it up later with `FindChild` or print it with `EntityName`.

## Parameters

- `entity`: the entity to name.
- `name$`: the new name. It replaces the old one. Any text is allowed, including an empty one.

## Things to know

- A new entity has an empty name, "".
- Names are not unique: two entities can have the same one. `FindChild` gives the first it meets.
- Capital letters count when `FindChild` compares names.
- A copy made with `CopyEntity` has the same name as the original.
- The name is only for the program. It has no effect on how the entity is drawn or moved.
- A bad handle, or one that was freed, stops the program with `Entity does not exist`.

## See also

- `EntityName`
- `FindChild`
- `EntityClass`
- `CopyEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 2, -10
RotateEntity cam, 10, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

world = CreatePivot()
For i = 0 To 2
	cube = CreateCube(world)
	PositionEntity cube, (i - 1) * 3, 0, 0
	NameEntity cube, "cube" + i
Next
EntityColor FindChild(world, "cube1"), 250, 200, 40

While Not KeyHit(1)
	TurnEntity FindChild(world, "cube1"), 1, 2, 0
	RenderWorld
	Text 10, 10, "Only the cube named cube1 turns"
	Text 10, 30, "Its name: " + EntityName(FindChild(world, "cube1"))
	Flip
Wend
End
```
