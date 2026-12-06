Wakes a 2D body that has fallen asleep, so the world simulates it again.

## Parameters

- `body`: the handle of the body.

## Things to know

- A body that rests for a short while falls asleep, which saves time. Most changes wake it by themselves: a touch from another body, `BodyVelocity`, `SpinBody`, a change of `BodyGravity`, `BodyFriction` or `BodyBounce`. Call `WakeBody` when you want it awake without any of those.
- `BodyAsleep` tells whether a body is asleep.
- Nothing happens for a static body (mass 0) or a line.
- A bad handle stops the program with `Body does not exist`.

## See also

- `BodyAsleep`
- `BodyVelocity`
- `PushBody`
- `UpdateBodies`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

floor = CreateLineBody(0,440,640,440)
crate = CreateBoxBody(40,40,1)
PositionBody crate,320,419

While Not KeyHit(1)
	If KeyHit(57) Then WakeBody crate
	UpdateBodies
	Cls
	Color 120,120,120
	Line 0,440,640,440
	Color 255,200,0
	Rect BodyX(crate)-20,BodyY(crate)-20,40,40,False
	Color 255,255,255
	Text 10,10,"Asleep: " + BodyAsleep(crate)
	Text 10,30,"Space: wake it   Esc: quit"
	Flip
Wend
End
```
