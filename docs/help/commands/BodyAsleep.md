Tells whether a 2D body is asleep: resting, and left out of the simulation until something touches it.

## Parameters

- `body`: the handle of a body.

## Returns

1 when the body is asleep, 0 when it is not.

## Things to know

- A body that stays at rest for a short while falls asleep, which saves time. A touch from another body, `WakeBody`, `BodyVelocity`, `SpinBody`, a change of `BodyGravity`, `BodyFriction` or `BodyBounce` wakes it.
- A static body (mass 0) and a line are never asleep: the answer for them is always 0.
- A sleeping body reports no collisions to `CountBodyCollisions`, even where it rests on the ground.
- A bad handle stops the program with `Body does not exist`.

## See also

- `WakeBody`
- `CountBodyCollisions`
- `BodyVelocity`
- `BodyGravity`
- `UpdateBodies`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

img = CreateImage(40,40)
SetBuffer ImageBuffer(img)
Color 220,150,60 : Rect 0,0,40,40,True
MidHandle img
SetBuffer BackBuffer()

ground = CreateLineBody(0,440,640,440)
crate = CreateBody(img,1)
PositionBody crate,320,100

While Not KeyHit(1)
	If KeyHit(57) Then WakeBody crate
	UpdateBodies
	Cls
	Color 255,255,255
	Line 0,440,640,440
	DrawBody crate
	Text 10,10,"Asleep: " + BodyAsleep(crate)
	Text 10,30,"Space: wake it   Esc: quit"
	Flip
Wend
End
```
