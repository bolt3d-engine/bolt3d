# Frame time

Most programs move things by a fixed amount each frame: `x = x + 3`. That is fine while every frame takes the same time, which `Flip` makes likely: it waits for a 60 Hz clock. When speed must not depend on the frame rate, such as in a game that may slow down on an old computer, measure how long each frame took and move by speed times time.

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
x# = 0
lastTime = MilliSecs()
While Not KeyHit(1)
	now = MilliSecs()
	dt# = (now - lastTime) / 1000.0     ; seconds since the last frame
	lastTime = now
	dt# = Clamp(dt#, 0, 0.1)        ; after a pause or a slow load, take one short step, not a jump
	x# = Wrap(x# + 200 * dt#, 0, 640)   ; 200 pixels a second, whatever the frame rate
	Cls
	Oval x#, 220, 40, 40
	Text 10, 10, "200 pixels a second. Esc ends."
	Flip
Wend
```

## How it works

- `MilliSecs` counts milliseconds, so the difference between two frames divided by 1000 is the frame's time in seconds, about 0.0167 at 60 frames a second.
- Every speed is then "per second": 200 pixels a second, 90 degrees a second, a timer that loses `dt#` each frame.
- `Clamp` keeps a long pause from becoming one giant step that sends a player through a wall.

## Things to know

- `Damp` takes the frame's time as its last argument, so smooth movement made with it is also the same at any frame rate. See [Smooth follow](smooth-follow.md).
- Under `bolt run --fixed-time`, `MilliSecs` moves on by exactly one 60th of a second each frame, so `dt#` is the same in every run and tests repeat exactly.
- Physics does not need this: `UpdateWorld` steps by 1/60 second each call.
