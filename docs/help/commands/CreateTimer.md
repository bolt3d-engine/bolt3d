Makes a timer that ticks a fixed number of times each second, to be waited on with `WaitTimer`.

## Parameters

- `hertz`: how many ticks each second. It must be above 0. The time between ticks is 1000 divided by `hertz` in whole milliseconds, with a smallest step of 1 millisecond, so 1000 is the fastest rate and 3 gives a tick every 333 milliseconds.

## Returns

A handle for the timer. Pass it to `WaitTimer` and `FreeTimer`.

## Things to know

- A `hertz` of 0 or less stops the program with the error `Timer frequency must be positive`. In Blitz3D that crashes.
- The ticks are counted from the moment the timer is made, so time that passes before the first `WaitTimer` counts as ticks.
- Free a timer with `FreeTimer` when it is no longer needed.

## See also

- `WaitTimer`
- `FreeTimer`
- `MilliSecs`
- `Delay`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

; the box takes four steps each second, whatever the frame rate
timer = CreateTimer(4)
x = 0
While Not KeyHit(1)
	x = (x + 20 * WaitTimer(timer)) Mod 640

	Cls
	Color 255,200,0
	Rect x,220,40,40,True
	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
FreeTimer timer
End
```
