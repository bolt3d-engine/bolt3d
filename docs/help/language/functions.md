# Functions

A function is a named piece of program that you can run from many places. You write it once, in the main program, and call it by its name.

```bb run
Function Square(n)
	Return n * n
End Function

Function Greet(name$)
	Print "Hello, " + name$
End Function

Greet "Ada"
Print Square(7)
```

## Writing a function

`Function Name(parameters)` starts it and `End Function` ends it. A function can only be written in the main program, not inside another function or a block. It may be written after the lines that call it.

- Each parameter is a name with an optional sign, `n`, `x#` or `name$`, and a parameter can be an object (`p.Player`).
- A parameter may have a starting value, `Function Add(a, b = 10)`. A call may then leave it out: `Add(1)` is `Add(1, 10)`.
- A function gives back a value with `Return value`. The sign after the function's name says what kind of value it gives: `Function Half#(x#)` gives a float and `Function Label$(n)` gives text. With no sign it gives a whole number.
- `Return` without a value ends the function early.

## Calling a function

To use the value, write the arguments in brackets: `y = Square(5)`. To call it just for what it does, you can write the arguments with or without brackets: `Greet "Ada"` and `Greet("Ada")` are the same.

Calling with too few or too many arguments is a compile error, `Not enough parameters` or `Too many parameters`. A name that is no function and no command is `Function 'name' not found`.

## What a function can see

Each call has its own variables, which start empty and are gone when the function ends. The function cannot see the variables of the main program, unless they are declared `Global` (see [Variables and constants](variables.md)). Constants and arrays made with `Dim` in the main program can be seen.

Arguments are passed by value: changing a parameter does not change the caller's variable. An object is passed as a handle to the same object, so changing its fields changes the original.

A function may call itself. If it never stops, the program ends with `Stack overflow!`.

```bb run
Function Factorial(n)
	If n <= 1 Then Return 1
	Return n * Factorial(n - 1)
End Function

Print Factorial(5)
```

## Things to know

- `Gosub` cannot be used inside a function (a compile error, `'Gosub' may not be used inside a function`).
- `Return value` in the main program is a compile error, `Main program cannot return a value`.

## See also

- [Variables and constants](variables.md)
- [Goto and Gosub](goto.md)
- [Type and objects](types.md)
