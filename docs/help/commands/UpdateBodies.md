Moves the 2D world forward in time: bodies fall, move, collide and come to rest. Call it once in every frame of your loop.

## Parameters

- `elapsed#`: how much time to simulate, in sixtieths of a second. 1 is one frame at 60 frames a second, 2 is a thirtieth of a second. Leave it out to use 1. A value below 0.01, 0 and negative values included, does nothing.

## Things to know

- The world works in steps of at most a sixtieth of a second. One call makes at most 10 steps, so an `elapsed#` above 10 simulates only 10 sixtieths.
- Positions, velocities and contacts read by `BodyX`, `CountBodyCollisions` and the other commands show the world as it was after the last call.
- The contacts read by `CountBodyCollisions` are those of the last call that took a step. A call with 0 changes nothing, so the old contacts stay.
- A force given with `ForceBody` acts during this call only.
- Before the first body is made, or the first `BodyGravity` call, there is no world, and the call does nothing.
- A number that is not finite stops the program with `UpdateBodies: every number must be finite`.

## See also

- `BodyGravity`
- `ForceBody`
- `CountBodyCollisions`
- `CreateBody`
- `PixelsPerUnit`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
BodyGravity 0,600

floor = CreateLineBody(0,440,640,440)
ball = CreateCircleBody(20,1)
PositionBody ball,320,60
BodyBounce ball,0.5
oldTime = MilliSecs()

While Not KeyHit(1)
	now = MilliSecs()
	sixtieths# = (now - oldTime) * 0.06
	UpdateBodies sixtieths
	oldTime = now
	Cls
	Color 120,120,120
	Line 0,440,640,440
	Color 255,200,0
	Oval BodyX(ball)-20,BodyY(ball)-20,40,40,False
	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
