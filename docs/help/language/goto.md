# Goto and Gosub

`Goto` jumps to another place in the program. `Gosub` jumps there too, but remembers where it came from, so that a `Return` brings it back. Both go to a label.

A label is a name after a dot, on a line of its own: `.start`.

## Goto

```bb run
count = 0
.again
count = count + 1
Print count
If count < 3 Then Goto again
Print "done"
```

`Goto` can jump forwards or backwards, and into or out of a loop or an `If`. The label must be in the same place as the `Goto`: the main program or the same function. A label that does not exist is a compile error, `Undefined label 'name'`, and two labels with one name are `duplicate label`.

Jumping out of a loop with `Goto` is allowed. For leaving a loop, `Exit` is usually clearer. Most programs need `Goto` only rarely: loops, `If` and functions do the same in a form that is easier to read.

## Gosub and Return

`Gosub name` runs the lines from the label until a `Return`, and then carries on after the `Gosub`.

```bb run
Gosub hello
Gosub hello
Print "finished"
End

.hello
Print "Hello!"
Return
```

Put an `End` before the subroutines, as above, so the program does not run into them when it reaches the bottom of the main part.

## Things to know

- `Gosub` works in the main program only. Inside a function it is a compile error, `'Gosub' may not be used inside a function`. Use a function there.
- If more than a million `Gosub` calls are waiting for their `Return`, the program stops with `Stack overflow!`.

## See also

- [Functions](functions.md)
- [Loops](loops.md)
- [Data, Read and Restore](data.md)
