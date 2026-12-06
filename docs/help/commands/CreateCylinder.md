Creates an upright cylinder and returns its handle.

## Parameters

- `segments`: how many flat sides make up the round of the cylinder, from 3 to 100. More sides look smoother and cost more triangles. Leave it out for 8.
- `solid`: 1 closes both ends with a disc and 0 leaves the ends missing, which makes a tube. Leave it out for 1.
- `parent`: an entity to put the cylinder under. Leave it out, or pass 0, for no parent.

## Returns

The handle of the new cylinder, an entity of class `Mesh`.

## Things to know

- Open a window with `Graphics3D` first. Before that the command stops the program with `3D Graphics mode not set`.
- The cylinder has a radius of 1 and is 2 units tall, centred on its own origin: it reaches from y = -1 to y = 1. Scale it with `ScaleEntity` to make it larger, thinner or taller.
- The side is one surface. A solid cylinder has a second surface that holds the two end discs.
- Faces are drawn from the outside only. To see the inside of a tube made with `solid` 0, give it `EntityFX` 16, which draws both sides of every face.
- A `segments` outside 3 to 100 stops the program with `Illegal number of segments: 2 (allowed 3-100)`, naming the number you gave.
- A `parent` that is not 0 and not an entity stops the program with `Parent entity does not exist`. The cylinder's position is then measured from the parent.
- Free the cylinder with `FreeEntity` when the program no longer needs it.

## See also

- `CreateCone`
- `CreateSphere`
- `CreateCube`
- `ScaleEntity`
- `EntityFX`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 3, -9
RotateEntity cam, 18, 0, 0
sun = CreateLight()

closed = CreateCylinder(24, 1)
PositionEntity closed, -2.2, 0, 0
EntityColor closed, 90, 190, 120
tube = CreateCylinder(24, 0)
PositionEntity tube, 2.2, 0, 0
EntityColor tube, 220, 120, 90
EntityFX tube, 16

While Not KeyHit(1)
	TurnEntity closed, 0, 1, 0
	TurnEntity tube, 0, 1, 0
	RenderWorld
	Text 10, 10, "Left: solid 1, with end discs.  Right: solid 0, a tube.  Esc: quit"
	Flip
Wend
End
```
