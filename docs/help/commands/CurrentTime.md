Returns the time of day from the computer's clock as text.

## Returns

The time in the form `09:05:02`: hours on the 24-hour clock, minutes and seconds, each with two digits.

## Things to know

- It is read when the command is called, so calling it again gives a later time.
- It is the local time of the computer, not a count of how long the program has run. Use `MilliSecs` to time something.
- `CurrentDate` gives the date.

## See also

- `CurrentDate`
- `MilliSecs`
- `Left`
- `Mid`

## Example

```bb run
Graphics 640,480,0,2
While Not KeyHit(1)
	Cls
	t$ = CurrentTime()
	Text 10, 10, "Time: " + t$
	Text 10, 30, "Hours: " + Left(t$, 2)
	Text 10, 50, "Minutes: " + Mid(t$, 4, 2)
	Text 10, 70, "Seconds: " + Right(t$, 2)
	Text 10, 100, "Esc: quit"
	Delay 50
Wend
End
```
