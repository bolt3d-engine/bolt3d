Starts, changes or stops the animation of an entity that has one.

## Parameters

- `entity`: the entity to animate. It must have the animation itself: the root of a model loaded with `LoadAnimMesh`, or the entity `AddAnimSeq` was called on.
- `mode`: 0 stops the animation and shows its first frame (its last frame for a negative speed; a `speed#` of 0 stops it where it is), 1 loops it, 2 plays it forward and back again (ping-pong), 3 plays it once and stops at the end. Leave it out to loop.
- `speed#`: the playing speed, in frames for each 1 of time given to `UpdateWorld`. Negative plays backwards. Leave it out for 1.
- `sequence`: the number of the sequence to play. Leave it out for sequence 0. A number that does not exist is ignored and nothing changes.
- `transition#`: how many frames to blend from the entity's current pose into the first frame of the sequence. Leave it out or use 0 to jump at once.

## Things to know

- The animation moves only when `UpdateWorld` runs. Without it the entity stays as it is.
- Playing starts at the first frame, or at the last frame when the speed is negative. `AnimTime` reads the frame it is at.
- Mode 3 ends on its last frame and `Animating` then gives 0.
- An entity that has no animation stops the program with `Entity has no animation`. A child of an animated model has none of its own, so call `Animate` on the root.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `AddAnimSeq`
- `SetAnimTime`
- `AnimTime`
- `Animating`
- `UpdateWorld`
- `AnimateMD2`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -10
light = CreateLight()
RotateEntity light, 40, 30, 0

box = CreateCube()
EntityColor box, 90, 160, 255
PositionEntity box, -4, 0, 0 : SetAnimKey box, 0
PositionEntity box, 4, 0, 0 : SetAnimKey box, 60
AddAnimSeq box, 60

mode = 1
Animate box, mode
While Not KeyHit(1)
	If KeyHit(2) Then mode = 0 : Animate box, mode
	If KeyHit(3) Then mode = 1 : Animate box, mode
	If KeyHit(4) Then mode = 2 : Animate box, mode, 2
	If KeyHit(5) Then mode = 3 : Animate box, mode
	UpdateWorld
	RenderWorld
	Text 10, 10, "1 stop, 2 loop, 3 ping-pong at double speed, 4 once.  Esc: quit"
	Text 10, 30, "Mode " + mode + ", frame " + AnimTime(box) + ", animating " + Animating(box)
	Flip
Wend
End
```
