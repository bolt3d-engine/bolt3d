Makes a new animation sequence from the keys recorded with `SetAnimKey` and returns its number.

## Parameters

- `entity`: the entity that gets the sequence. The first call gives it an animation that covers it and all its children.
- `length`: how many frames the sequence lasts. It is the length `Animate` plays and `AnimLength` reports.

## Returns

The number of the new sequence. The first sequence of an entity is 0, the next 1, and so on.

## Things to know

- The sequence is made of all the keys recorded so far by the entity and its children. Record the keys with `SetAnimKey` first, one pose for each frame you want.
- Nothing is posed or played. Call `Animate` to play the sequence, or `SetAnimTime` to show one frame of it.
- Only the entity you gave the animation to answers `Animate`, `AnimTime` and the other animation commands. A child of it does not have an animation of its own.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `SetAnimKey`
- `Animate`
- `ExtractAnimSeq`
- `AnimLength`
- `LoadAnimSeq`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -10
light = CreateLight()
RotateEntity light, 40, 30, 0

box = CreateCube()
EntityColor box, 80, 200, 120
; Sequence 0: slide across.
PositionEntity box, -4, 0, 0 : SetAnimKey box, 0
PositionEntity box, 4, 0, 0 : SetAnimKey box, 40
slide = AddAnimSeq(box, 40)
; Sequence 1: spin on the spot.
PositionEntity box, 0, 0, 0
RotateEntity box, 0, 0, 0 : SetAnimKey box, 0
RotateEntity box, 0, 120, 0 : SetAnimKey box, 15
RotateEntity box, 0, 240, 0 : SetAnimKey box, 30
RotateEntity box, 0, 0, 0 : SetAnimKey box, 45
spin = AddAnimSeq(box, 45)

Animate box, 1, 1, slide
While Not KeyHit(1)
	If KeyHit(2) Then Animate box, 1, 1, slide
	If KeyHit(3) Then Animate box, 1, 1, spin
	UpdateWorld
	RenderWorld
	Text 10, 10, "1: slide (" + slide + ")  2: spin (" + spin + ")  Esc: quit"
	Text 10, 30, "Sequence " + AnimSeq(box) + ", frame " + AnimTime(box) + " of " + AnimLength(box)
	Flip
Wend
End
```
