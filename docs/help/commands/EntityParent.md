Makes an entity a child of another entity, so that it moves, turns and scales with it, or sets it free again.

## Parameters

- `entity`: the entity to put under a parent.
- `parent`: the new parent. 0 gives the entity no parent, so it belongs to the world.
- `global`: 1 keeps the entity where it is in the world, with the same facing and size: its position, rotation and scale numbers are changed to make up for the new parent. 0 keeps those numbers as they are, so the entity jumps to wherever the new parent puts them. Leave it out for 1.

## Things to know

- Giving an entity the parent it already has changes nothing. With `global` 1, a mirrored scale (one negative scale) is lost.
- The entity's own children go with it.
- Parenting an entity to itself, or to one of its own descendants, stops the program with `Entity cannot be parented to itself!`.
- A `parent` that is not 0 and not an entity stops the program with `Parent entity does not exist`. A bad `entity` stops it with `Entity does not exist`.
- Freeing the parent with `FreeEntity` frees all its children, so give a child a new parent, or none, first to keep it.
- In Blitz3D, with `global` 1 under a turned and scaled parent, the result can differ from Bolt's in the last printed digits.
- In debug mode, a result that is not a number (for example under a parent scaled to 0 on an axis) writes `EntityParent produced NaN: an entity above it is scaled to 0 on an axis` to the debug log, once.

## See also

- `GetParent`
- `CountChildren`
- `GetChild`
- `CreatePivot`
- `FreeEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 7, -10
RotateEntity cam, 30, 0, 0
sun = CreateLight()

planet = CreateSphere(16)
ScaleEntity planet, 1.2, 1.2, 1.2
EntityColor planet, 90, 160, 230
moon = CreateCube()
ScaleEntity moon, 0.4, 0.4, 0.4
EntityColor moon, 230, 230, 230
PositionEntity moon, 4, 0, 0

attached = 0
While Not KeyHit(1)
	If KeyHit(57) Then
		attached = 1 - attached
		If attached Then EntityParent moon, planet Else EntityParent moon, 0
	EndIf
	TurnEntity planet, 0, 1, 0
	RenderWorld
	Text 10, 10, "Space: attach or free the moon.  Esc: quit"
	If attached Then Text 10, 30, "The moon is a child of the planet" Else Text 10, 30, "The moon has no parent"
	Flip
Wend
End
```
