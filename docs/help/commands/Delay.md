Pauses the program for a number of milliseconds and then carries on with the next line.

## Parameters

- `millisecs`: how long to wait, in milliseconds. A second is 1000. A value of 0 or less returns at once.

## Things to know

- The window stays alive while the program waits, and closing it during the pause ends the program straight away (after the `AppTitle` question, if there is one).
- The program does nothing else while it waits. For something to happen at a steady rate, `CreateTimer` and `WaitTimer` keep the rhythm more exactly than a `Delay` of a fixed length in a loop.
- The pause is at least the time asked for; it can be a little longer.

## See also

- `MilliSecs`
- `CreateTimer`
- `WaitTimer`
- `Flip`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

For i = 1 To 5
	Cls
	Color 255,255,255
	Text 10,10,"Step " + i + " of 5"
	Color 255,200,0
	Rect 40,100,i * 100,40,True
	Flip
	Delay 500
Next

Cls
Text 10,10,"Done. Press Esc."
Flip
While Not KeyHit(1)
	Delay 20
Wend
End
```
