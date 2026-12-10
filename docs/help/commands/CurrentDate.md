Returns today's date from the computer's clock as text.

## Returns

The date in the form `07 Mar 2026`: a two-digit day, a three-letter English month name and the year.

## Things to know

- The month name is always English, whatever the language of the computer.
- The day is padded with a zero, so the 7th gives `07`.
- It is read when the command is called, so a program that runs past midnight sees the date change.
- `CurrentTime` gives the time of day.

## See also

- `CurrentTime`
- `Left`
- `Mid`
- `MilliSecs`

## Example

```bb run
Graphics 640,480,0,2
d$ = CurrentDate()
Print "Today is " + d$
Print "Day: " + Left(d$, 2)
Print "Month: " + Mid(d$, 4, 3)
Print "Year: " + Right(d$, 4)
Print "Esc: quit"

While Not KeyHit(1)
	Delay 20
Wend
End
```
