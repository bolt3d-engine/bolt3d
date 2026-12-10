Gives the x part of the result of the latest `TFormPoint`, `TFormVector` or `TFormNormal`.

## Returns

The x part of the answer of the last transform, in the space of its destination entity. It is 0 until the first transform of the program.

## Things to know

- Each of the three transform commands replaces the answer, so read all three of `TFormedX`, `TFormedY` and `TFormedZ` before you call the next transform.
- The answer stays until the next transform. Reading it twice gives the same number.
- After `TFormPoint` the answer is a position, after `TFormVector` it is a direction that carries the scales, and after `TFormNormal` it is a direction of length 1.
- It does not stop with an error, because it reads only a stored number.

## See also

- `TFormPoint`
- `TFormVector`
- `TFormNormal`
- `TFormedY`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 4, -12
RotateEntity cam, 15, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

ship = CreateCube()
ScaleEntity ship, 0.5, 0.3, 1
PositionEntity ship, 2, 0, 0
EntityColor ship, 220, 120, 40
nose = CreateSphere(8)
ScaleEntity nose, 0.3, 0.3, 0.3
EntityColor nose, 250, 230, 80

While Not KeyHit(1)
	TurnEntity ship, 0.5, 2, 0
	TFormPoint 0, 0, 3, ship, 0
	PositionEntity nose, TFormedX(), TFormedY(), TFormedZ()
	RenderWorld
	Text 10, 10, "The ball sits 3 units in front of the ship"
	Text 10, 30, "World position: " + TFormedX() + ", " + TFormedY() + ", " + TFormedZ()
	Flip
Wend
End
```
