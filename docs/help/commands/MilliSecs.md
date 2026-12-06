Returns how many milliseconds have passed since the program started, for timing and for movement that must not depend on how fast the computer is.

## Returns

The time in milliseconds, counted from the start of the program. A second is 1000.

## Things to know

- Take the value once, take it again later and subtract: the difference is the time between the two moments.
- The value is a 32-bit whole number, so after about 24 days of running it wraps round to a negative number.
- A loop that moves things by a fixed step each pass runs faster on a fast computer. Multiply the step by the milliseconds since the last pass to move at the same speed everywhere.

## See also

- `Delay`
- `CreateTimer`
- `WaitTimer`
- `CurrentTime`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

prev = MilliSecs()
x# = 0
While Not KeyHit(1)
	now = MilliSecs()
	dt = now - prev
	prev = now

	; 200 pixels each second, whatever the frame rate
	x# = x# + 200.0 * dt / 1000.0
	If x# > 640 Then x# = 0

	Cls
	Color 255,200,0
	Rect x#,220,40,40,True
	Color 255,255,255
	Text 10,10,"Esc: quit   frame time: " + dt + " ms"
	Flip
Wend
End
```
