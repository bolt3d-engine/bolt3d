Gives the length in frames of the animation sequence an entity played or showed last.

## Parameters

- `entity`: the entity to ask about.

## Returns

The length in frames, as given to `AddAnimSeq` (or as `ExtractAnimSeq` made it). It is -1 for an entity that has no animation. Before `Animate` or `SetAnimTime` has picked a sequence it gives 0 for an entity made with `AddAnimSeq`, and the length of sequence 0 for a model from `LoadAnimMesh`.

## Things to know

- It follows the sequence `AnimSeq` names, so it changes when you switch sequences.
- Only the entity that owns the animation answers. The children of an animated model, and MD2 models, give -1. `MD2AnimLength` is the one for MD2 models.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `AnimSeq`
- `AnimTime`
- `AddAnimSeq`
- `ExtractAnimSeq`
- `MD2AnimLength`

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
PositionEntity box, 4, 0, 0 : SetAnimKey box, 80
whole = AddAnimSeq(box, 80)
half = ExtractAnimSeq(box, 0, 40, whole)

Animate box, 1, 1, whole
While Not KeyHit(1)
	If KeyHit(2) Then Animate box, 1, 1, whole
	If KeyHit(3) Then Animate box, 1, 1, half
	UpdateWorld
	RenderWorld
	Text 10, 10, "1: whole  2: first half  Esc: quit"
	Text 10, 30, "Sequence " + AnimSeq(box) + " is " + AnimLength(box) + " frames long"
	Flip
Wend
End
```
