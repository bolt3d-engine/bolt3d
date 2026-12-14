# Arrays

An array is a numbered row of variables with one name. `Dim` makes it.

```bb run
Dim score(4)

For i = 0 To 4
	score(i) = i * 10
Next

Print score(3)
```

## Dim

`Dim score(4)` makes five variables, `score(0)` to `score(4)`. The number in the brackets is the highest subscript, not the count. The sign of the name gives the kind of every element: `Dim name$(9)` is ten strings and `Dim speed#(9)` ten floats. An element starts as 0, 0.0, an empty string or `Null`.

For an array of objects, write the type after the name: `Dim enemy.Enemy(20)`. See [Type and objects](types.md).

The size may be any expression, so it can be worked out when the program runs: `Dim cell(width, height)`. In an array of one dimension, a size below -1 stops the program with `Memory access violation`. With several dimensions, the total number of elements must not be negative: it is each size plus one, multiplied together, so `Dim a(-3, -3)` makes four elements.

An array can have more than one dimension:

```bb run
Dim grid(2, 3)
grid(1, 2) = 5
Print grid(1, 2) + grid(0, 0)
```

`Dim grid(2, 3)` has 3 by 4 elements.

## Where an array can be seen

Write `Dim` in the main program. From that line on, the name is an array, in the main program and in every function. Before that line, a name followed by brackets is read as a call of a function.

## Mistakes

A subscript outside the array stops the program with `Array index out of bounds`. This check is always on.

## Fixed arrays with square brackets

A variable declared with square brackets, `Local v[4]` or `Global table$[9]`, is a row with a fixed size. The size is the highest subscript, as for `Dim`, and it must be a constant (`Blitz array sizes must be constant`). It also lives inside a `Type`, as `Field slots[3]`. Its subscript is written in square brackets too: `v[2] = 7`. Going outside it stops the program with `Blitz array index out of bounds`; a constant subscript outside it is a compile error, `Blitz array subscript out of range`. Unlike a `Dim` array it has no `Dim` line. A whole row cannot be assigned to another (`Blitz arrays can not be assigned to`).

## See also

- [Loops](loops.md)
- [Type and objects](types.md)
- [Data, Read and Restore](data.md)
