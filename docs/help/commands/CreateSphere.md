Creates a sphere and returns its handle.

## Parameters

- `segments`: how finely the sphere is cut, from 2 to 100. The sphere has this many bands from pole to pole and twice as many around. More segments look rounder and cost more triangles. Leave it out for 8.
- `parent`: an entity to put the sphere under. Leave it out, or pass 0, for no parent.

## Returns

The handle of the new sphere, an entity of class `Mesh`.

## Things to know

- Open a window with `Graphics3D` first. Before that the command stops the program with `3D Graphics mode not set`.
- The sphere has a radius of 1 and is centred on its own origin. Scale it with `ScaleEntity` to change its size, or on one axis for an ellipsoid.
- It has one surface. A sphere with 8 segments has 151 vertices.
- A `segments` outside 2 to 100 stops the program with `Illegal number of segments: 1 (allowed 2-100)`, naming the number you gave.
- A `parent` that is not 0 and not an entity stops the program with `Parent entity does not exist`. The sphere's position is then measured from the parent.
- `EntityFX` 4 shades each triangle flat, which shows the facets of a sphere with few segments.
- Free the sphere with `FreeEntity` when the program no longer needs it.

## See also

- `CreateCube`
- `CreateCylinder`
- `CreateCone`
- `ScaleEntity`
- `EntityFX`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -11
sun = CreateLight()

Dim ball(3)
segs = 2
For i = 0 To 3
	ball(i) = CreateSphere(segs)
	PositionEntity ball(i), (i - 1.5) * 2.6, 0, 0
	EntityColor ball(i), 230, 90, 90
	EntityFX ball(i), 4
	segs = segs * 2
Next

While Not KeyHit(1)
	For i = 0 To 3
		TurnEntity ball(i), 0.3, 1, 0
	Next
	RenderWorld
	Text 10, 10, "Spheres with 2, 4, 8 and 16 segments.  Esc: quit"
	Flip
Wend
End
```
