# Data, Read and Restore

`Data` holds values inside the program. `Read` takes them out one at a time, in order. It is a convenient way to put a small table of numbers or names into the program text.

```bb run
Restore scores
For i = 1 To 3
	Read name$, points
	Print name$ + ": " + points
Next

.scores
Data "Ada", 90
Data "Lin", 75
Data "Eva", 82
```

## The rules

- `Data` lines are written in the main program. Each value is a number or a piece of text written out. It cannot be a variable or a sum of variables, or it is a compile error, `Data expression must be constant`.
- All the `Data` values of the program, in the order they stand in the text, make one long row. Where they are in the program does not matter. Lines of `Data` are not run, so they may be at the end.
- `Read variable` stores the next value in the variable. Several variables in one `Read` take several values.
- The value is changed to the kind of the variable. A float read into a whole-number variable is cut off, so 2.7 gives 2. Text read into a number variable is read from its first digits. A number read into a string variable is written out as text.
- `Restore` starts again from the first value. `Restore name` starts from the first value after the label `.name`, which must be a label of the main program (see [Goto and Gosub](goto.md)).
- Reading past the last value stops the program with `Out of data`.
- A value cannot be read into an object variable.

## See also

- [Arrays](arrays.md)
- [Goto and Gosub](goto.md)
