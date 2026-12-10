Cuts a range of frames out of an animation sequence and makes it a new sequence, so one long animation can be split into named parts such as walk and run.

## Parameters

- `entity`: the entity that has the animation.
- `first_frame`: the first frame of the range, counted in the source sequence.
- `last_frame`: the last frame of the range. Both `first_frame` and `last_frame` belong to the new sequence, which is `last_frame - first_frame` frames long: it runs from frame 0 to that length, so the first and the last pose are both in it. Cutting 240 to 264 gives a length of 24, and the next range can then start at 265 without sharing a pose.
- `anim_seq`: the number of the sequence to cut from. Leave it out to cut from sequence 0.

## Returns

The number of the new sequence. It is -1 when the entity has no animation, and nothing is added.

## Things to know

- The new sequence takes the keys that lie between the two frames and counts them from 0, so `first_frame` becomes frame 0.
- The source sequence is not changed.
- A `last_frame` below `first_frame` makes a sequence with a negative length. Blitz3D does the same.
- An `anim_seq` that does not exist, on an entity that has an animation, stops the program with `Animation sequence does not exist`. In Blitz3D that call crashes the program.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `AddAnimSeq`
- `LoadAnimSeq`
- `Animate`
- `AnimLength`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -10
light = CreateLight()
RotateEntity light, 40, 30, 0

box = CreateCube()
EntityColor box, 255, 120, 80
; One long animation: right, then up, then back.
PositionEntity box, -4, -2, 0 : SetAnimKey box, 0
PositionEntity box, 4, -2, 0 : SetAnimKey box, 30
PositionEntity box, 4, 2, 0 : SetAnimKey box, 60
PositionEntity box, -4, 2, 0 : SetAnimKey box, 90
whole = AddAnimSeq(box, 90)
; Cut the middle part out as a sequence of its own.
rise = ExtractAnimSeq(box, 30, 60, whole)

Animate box, 1, 1, rise
While Not KeyHit(1)
	If KeyHit(2) Then Animate box, 1, 1, whole
	If KeyHit(3) Then Animate box, 1, 1, rise
	UpdateWorld
	RenderWorld
	Text 10, 10, "1: whole (" + whole + ")  2: extracted part (" + rise + ")  Esc: quit"
	Text 10, 30, "Sequence " + AnimSeq(box) + " is " + AnimLength(box) + " frames long"
	Flip
Wend
End
```
