Gives the number of the animation sequence an entity played or showed last.

## Parameters

- `entity`: the entity to ask about.

## Returns

The sequence number. It is 0 for an entity that has an animation but has not played one yet. It is -1 for an entity that has no animation.

## Things to know

- `Animate` and `SetAnimTime` set it. A call with a sequence number that does not exist is ignored and leaves it as it was.
- Only the entity that owns the animation has one. The children of an animated model, and MD2 models, give -1.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `Animate`
- `SetAnimTime`
- `AnimLength`
- `AddAnimSeq`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -10
light = CreateLight()
RotateEntity light, 40, 30, 0

box = CreateCube()
PositionEntity box, -4, 0, 0 : SetAnimKey box, 0
PositionEntity box, 4, 0, 0 : SetAnimKey box, 30
fast = AddAnimSeq(box, 30)
PositionEntity box, 0, -3, 0 : SetAnimKey box, 0
PositionEntity box, 0, 3, 0 : SetAnimKey box, 60
slow = AddAnimSeq(box, 60)

Animate box, 1, 1, fast
While Not KeyHit(1)
	If KeyHit(2) Then Animate box, 1, 1, fast
	If KeyHit(3) Then Animate box, 1, 1, slow
	UpdateWorld
	RenderWorld
	Text 10, 10, "1: sequence " + fast + "  2: sequence " + slow + "  Esc: quit"
	Text 10, 30, "AnimSeq says " + AnimSeq(box)
	Flip
Wend
End
```
