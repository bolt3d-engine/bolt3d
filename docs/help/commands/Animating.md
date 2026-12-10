Tells whether an entity's animation is playing now.

## Parameters

- `entity`: the entity to ask about.

## Returns

1 while a sequence is playing or a transition blend is running, otherwise 0. It is 0 for an entity that has no animation.

## Things to know

- A sequence played in mode 3 (once) gives 0 after its last frame. A looping or ping-pong sequence goes on until `Animate` stops it with mode 0.
- `SetAnimTime` stops the animation, so `Animating` gives 0 after it.
- An MD2 model has its own clock: ask it with `MD2Animating`.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `Animate`
- `AnimTime`
- `SetAnimTime`
- `MD2Animating`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -10
light = CreateLight()
RotateEntity light, 40, 30, 0

box = CreateCube()
EntityColor box, 255, 90, 90
PositionEntity box, -4, 0, 0 : SetAnimKey box, 0
PositionEntity box, 4, 0, 0 : SetAnimKey box, 90
AddAnimSeq box, 90

While Not KeyHit(1)
	If KeyHit(57) Then Animate box, 3
	UpdateWorld
	RenderWorld
	Text 10, 10, "Space: play once.  Esc: quit"
	If Animating(box) Then Text 10, 30, "Playing" Else Text 10, 30, "Stopped"
	Flip
Wend
End
```
