Returns the name given to an entity with `NameEntity`.

## Parameters

- `entity`: the entity to ask about.

## Returns

The entity's name as a string. It is an empty string, `""`, for an entity that has never been named.

## Things to know

- The name is a label of your own; `FindChild` uses it to find an entity below another one.
- `CopyEntity` gives the copy its original's name.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `NameEntity`
- `FindChild`
- `EntityClass`
- `CopyEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -8
sun = CreateLight()

ship = CreatePivot()
NameEntity ship, "ship"
hull = CreateCube(ship)
NameEntity hull, "hull"
ScaleEntity hull, 1.5, 0.4, 0.6
nose = CreateCone(12, 1, ship)
NameEntity nose, "nose"
ScaleEntity nose, 0.4, 0.6, 0.4
RotateEntity nose, 0, 0, -90
PositionEntity nose, 1.9, 0, 0
copyOfHull = CopyEntity(hull)
PositionEntity copyOfHull, 0, -2, 0
blank = CreatePivot()

While Not KeyHit(1)
	TurnEntity ship, 0, 1, 0
	RenderWorld
	Text 10, 10, "The ship is " + EntityName(ship) + ", with " + CountChildren(ship) + " parts:"
	For i = 1 To CountChildren(ship)
		Text 30, 10 + i * 20, EntityName(GetChild(ship, i))
	Next
	Text 10, 90, "The copy of the hull is called " + EntityName(copyOfHull)
	Text 10, 110, "A new pivot has the name [" + EntityName(blank) + "]"
	Text 10, 130, "Esc: quit"
	Flip
Wend
End
```
