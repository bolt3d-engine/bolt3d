Stops an entity's animation and shows it at one chosen moment of a sequence.

## Parameters

- `entity`: the entity that has the animation.
- `time#`: the moment to show, in frames. A time past the end of the sequence wraps round, and so does a negative one: in a sequence 10 frames long, 25 shows frame 5 and -3 shows frame 7.
- `anim_seq`: the number of the sequence to show. Leave it out for sequence 0.

## Things to know

- The animation stops. `Animating` gives 0, `AnimTime` gives the time (after wrapping) and `AnimSeq` gives the sequence. Call `Animate` to play again.
- Blending between two keys works as in playback, so a time between two frames gives a pose between them.
- An `anim_seq` below 0, or above the number of sequences, changes nothing. A number equal to the number of sequences (one past the last) stops the program with `Animation sequence does not exist`. In Blitz3D that call crashes the program.
- An entity that has no animation stops the program with `Entity has not animation` (that is the message's spelling). A bad handle stops it with `Entity does not exist`.

## See also

- `Animate`
- `AnimTime`
- `AnimSeq`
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
EntityColor box, 255, 200, 60
PositionEntity box, -4, 0, 0 : SetAnimKey box, 0
PositionEntity box, 4, 0, 0 : SetAnimKey box, 100
AddAnimSeq box, 100

t# = 50
While Not KeyHit(1)
	If KeyDown(205) Then t = t + 1
	If KeyDown(203) Then t = t - 1
	SetAnimTime box, t
	RenderWorld
	Text 10, 10, "Left and right: scrub.  Esc: quit"
	Text 10, 30, "Time " + AnimTime(box) + ", x " + EntityX(box)
	Flip
Wend
End
```
