Waits until a timer has ticked and gives the number of ticks that have come since the last wait.

## Parameters

- `timer`: the handle `CreateTimer` returned.

## Returns

The number of ticks since the previous `WaitTimer` on this timer (for the first call, since the timer was made). It is 1 when the program kept up and more than 1 when the program was late, so a loop can catch up by that many steps.

## Things to know

- If a tick is already waiting, the command returns at once. Otherwise it waits for the next tick; the window stays alive meanwhile.
- A handle that was freed or never was a timer stops the program with the error `Memory access violation`. In Blitz3D that crashes or misbehaves.
- A program that draws a frame between waits runs at the timer's rate, because the loop cannot go round faster than the ticks come.

## See also

- `CreateTimer`
- `FreeTimer`
- `Delay`
- `MilliSecs`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

timer = CreateTimer(10)
steps = 0
While Not KeyHit(1)
	; WaitTimer says how many ticks went by; a slow frame counts more than one
	steps = steps + WaitTimer(timer)

	Cls
	Color 255,200,0
	Rect 20,200,(steps Mod 60) * 10,40,True
	Color 255,255,255
	Text 10,10,"Ticks: " + steps + "   Esc: quit"
	Flip
Wend
FreeTimer timer
End
```
