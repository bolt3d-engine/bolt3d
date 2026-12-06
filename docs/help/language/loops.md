# Loops

A loop repeats lines of the program. `Exit` leaves the nearest loop at once. Outside a loop it is a compile error, `break must appear inside a loop`.

## For

`For` counts. The counter starts at the first value, the lines run, then the counter goes up by the step, until it passes the end value:

```bb run
For i = 1 To 5
	Print i
Next

For j = 10 To 0 Step -5
	Print j
Next
```

- The step is 1 unless you write `Step`. A negative step counts down, and the loop then ends when the counter goes below the end value.
- The step must be a constant. `Step n` with a variable is a compile error, `Step value must be constant`.
- The end value is looked at again each time round, so a loop can change how long it runs.
- The counter may be a whole number or a float (`For x# = 0 To 1 Step 0.25`). It may not be a constant.
- After a loop that ran to its end, the counter is one step past the end value.
- If the start is already past the end, the lines do not run at all.

`For ... Each` goes through all the objects of a type. It is explained in [Type and objects](types.md).

## While

`While` tests first. It runs the lines for as long as the condition is true:

```bb run
n = 100
While n > 1
	n = n / 2
	Print n
Wend
```

If the condition is false at the start, the lines never run.

## Repeat

`Repeat` tests last, so the lines run at least once. Close it with `Until` and a condition, which ends the loop when it becomes true, or with `Forever`, which never ends it by itself:

```bb run
tries = 0
Repeat
	tries = tries + 1
	Print "try " + tries
Until tries = 3

Repeat
	tries = tries + 1
	If tries > 5 Then Exit
Forever
Print "stopped at " + tries
```

A common shape for a program with a window is `While Not KeyHit(1)` ... `Wend`, which runs until Esc is pressed.

## See also

- [If and Select](conditions.md)
- [Type and objects](types.md)
