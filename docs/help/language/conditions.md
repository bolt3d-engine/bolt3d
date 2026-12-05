# If and Select

A condition chooses what the program does. A condition is turned into a whole number first, rounding a float to the nearest whole number (a half goes to the even one). Then 0 counts as false and any other number as true. So the float 0.4 counts as false and 0.6 as true, but `Not 0.4` is 0, because `Not` compares the float itself with 0. To test a float, compare it: `If x# <> 0`. A comparison such as `a > b` gives 1 when it is true and 0 when it is not.

## If

The block form runs a number of lines, and ends with `EndIf` (or `End If`):

```bb run
temperature = 18

If temperature < 5 Then
	Print "Freezing"
ElseIf temperature < 20 Then
	Print "Mild"
Else
	Print "Warm"
EndIf
```

`Then` is optional. `ElseIf` can also be written `Else If`. Both `ElseIf` and `Else` parts are optional, and you can have as many `ElseIf` parts as you like.

The one-line form has no `EndIf`. Put what to do on the same line, and separate statements with a colon:

```bb
If lives = 0 Then Print "Game over" : End
If key = 1 Then x = x - 1 Else x = x + 1
```

## Select

`Select` compares one value with several cases. The first case that matches runs, and then the program goes on after `End Select`. It does not fall through into the next case.

```bb run
day = 6

Select day
	Case 1, 2, 3, 4, 5
		Print "Work"
	Case 6
		Print "Saturday"
	Default
		Print "Sunday, or no such day"
End Select
```

A case may list several values with commas. `Default` runs when none matched, and is optional. The case values may be any expressions, and need not be constants. The value may be text. It may not be an object.

`Exit` inside a `Select` that is in a loop leaves the loop, not the `Select`.

## See also

- [Operators](operators.md)
- [Loops](loops.md)
