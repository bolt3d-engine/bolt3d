Creates a pivot, an entity with a position, rotation and scale but nothing to draw, and returns its handle.

## Parameters

- `parent`: an entity to put the pivot under. Leave it out, or pass 0, for no parent.

## Returns

The handle of the new pivot, an entity of class `Pivot`.

## Things to know

- A pivot is invisible. Its use is to move, turn or scale a group at once: make the group's entities its children, with the `parent` of their `Create` commands or with `EntityParent`, and move the pivot.
- A child turns about the pivot's origin, not its own, so a child placed away from the pivot orbits it as the pivot turns. This gives an orbit or a hinge without any maths.
- Open a window with `Graphics3D` first. Before that the command stops the program with `3D Graphics mode not set`.
- A `parent` that is not 0 and not an entity stops the program with `Parent entity does not exist`.
- `FreeEntity` on a pivot frees its children as well.
- A copy of a camera or a light, made with `CopyEntity`, is a pivot too.

## See also

- `EntityParent`
- `CopyEntity`
- `FreeEntity`
- `TurnEntity`
- `PositionEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 4, -10
RotateEntity cam, 22, 0, 0
sun = CreateLight()

centre = CreatePivot()
star = CreateSphere(16)
ScaleEntity star, 0.8, 0.8, 0.8
EntityColor star, 250, 200, 60
EntityFX star, 1

planet = CreateCube(centre)
PositionEntity planet, 4, 0, 0
ScaleEntity planet, 0.5, 0.5, 0.5
EntityColor planet, 80, 150, 240

While Not KeyHit(1)
	TurnEntity centre, 0, 1, 0
	TurnEntity planet, 1, 0, 0.5
	RenderWorld
	Text 10, 10, "The cube is a child of an invisible pivot.  Esc: quit"
	Flip
Wend
End
```
