Creates a cone with its point up and returns its handle.

## Parameters

- `segments`: how many flat sides make up the round of the cone, from 3 to 100. More sides look smoother and cost more triangles. Leave it out for 8.
- `solid`: 1 closes the base with a disc and 0 leaves the base missing. Leave it out for 1.
- `parent`: an entity to put the cone under. Leave it out, or pass 0, for no parent.

## Returns

The handle of the new cone, an entity of class `Mesh`.

## Things to know

- Open a window with `Graphics3D` first. Before that the command stops the program with `3D Graphics mode not set`.
- The cone is 2 units tall with a base of radius 1, centred on its own origin: the base is at y = -1 and the point at y = 1. Scale it with `ScaleEntity` to make it larger, or narrower and taller.
- The cone has a surface for the sloping side. A solid cone has a second surface for the base.
- A `segments` outside 3 to 100 stops the program with `Illegal number of segments: 2 (allowed 3-100)`, naming the number you gave.
- A `parent` that is not 0 and not an entity stops the program with `Parent entity does not exist`. The cone's position is then measured from the parent.
- Free the cone with `FreeEntity` when the program no longer needs it.

## See also

- `CreateCylinder`
- `CreateSphere`
- `CreateCube`
- `ScaleEntity`
- `FreeEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -10
sun = CreateLight()

Dim cone(3)
sides = 3
For i = 0 To 3
	cone(i) = CreateCone(sides)
	PositionEntity cone(i), (i - 1.5) * 2.6, 0, 0
	EntityFX cone(i), 4
	EntityColor cone(i), 240, 160, 60
	sides = sides * 2
Next

While Not KeyHit(1)
	For i = 0 To 3
		TurnEntity cone(i), 0.4, 1, 0
	Next
	RenderWorld
	Text 10, 10, "Cones with 3, 6, 12 and 24 sides.  Esc: quit"
	Flip
Wend
End
```
