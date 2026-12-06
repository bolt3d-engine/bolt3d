Makes a copy of an entity and everything below it, and returns the copy's handle.

## Parameters

- `entity`: the entity to copy.
- `parent`: an entity to put the copy under. Leave it out, or pass 0, for a copy with no parent.

## Returns

The handle of the new entity. Its children are copies too: find them with `GetChild`.

## Things to know

- The copy keeps the original's position, rotation, scale, name, draw order and colour, and so do its children. A mesh copies as a mesh.
- A copy is always shown, even when the original is hidden.
- The copy's position is the original's local position, now measured from the new parent. A copy made with `parent` set sits where that parent puts it, not where the original is.
- The copy is a separate entity: moving, colouring or freeing it leaves the original alone, and the other way round.
- A camera or a light copies as a pivot, which is not a camera or a light. A copy of a terrain is an empty pivot that draws nothing.
- A bad handle stops the program with `Entity does not exist`. A `parent` that is not 0 and not an entity stops it with `Parent entity does not exist`.

## See also

- `CopyEntityInstance`
- `FreeEntity`
- `EntityParent`
- `GetChild`
- `CreateCube`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 1, -10
sun = CreateLight()

original = CreateCube()
ScaleEntity original, 0.6, 0.6, 0.6
EntityColor original, 70, 170, 230

Dim copies(4)
For i = 0 To 4
	copies(i) = CopyEntity(original)
	PositionEntity copies(i), (i - 2) * 2.5, 0, 0
Next
HideEntity original

While Not KeyHit(1)
	For i = 0 To 4
		TurnEntity copies(i), 0, i + 1, 0
	Next
	RenderWorld
	Text 10, 10, "Five copies of one cube, each turning at its own speed.  Esc: quit"
	Flip
Wend
End
```
