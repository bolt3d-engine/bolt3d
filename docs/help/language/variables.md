# Variables and constants

A variable is a name that holds a value. You make one by using it: `score = 10` makes the variable `score`, and it holds a whole number.

## Names and types

A name starts with a letter and goes on with letters, digits and `_`. Capitals do not matter: `Score` and `score` are the same name.

The sign at the end of a name says what the variable holds:

| Name | Holds | Example |
|---|---|---|
| `count` or `count%` | a whole number | `count = 3` |
| `speed#` | a number with a fraction (a float) | `speed# = 1.5` |
| `name$` | text (a string) | `name$ = "Ada"` |
| `p.Player` | an object of the type `Player` | see [Type and objects](types.md) |

A name with no sign is a whole number. Once you have used a name with a sign, you may leave the sign off after that: `speed# = 1.5` and then `Print speed`. Using one name with two different signs is a compile error.

A new variable starts as 0, 0.0, an empty string or `Null`.

```bb run
age = 41
height# = 1.78
name$ = "Ada"
Print name$ + " is " + age + " and " + height# + " metres tall."
```

Writing a number in code: `12` is a whole number, `1.5` and `.5` are floats, `$FF` is hexadecimal (255) and `%101` is binary (5).

## Local and Global

A variable made in the main program belongs to the main program. A function cannot see it. To share a variable with the functions, declare it `Global` before you use it:

```bb run
Global lives = 3

Function LoseLife()
	lives = lives - 1
End Function

LoseLife
Print "Lives left: " + lives
```

`Local` declares a variable in the place you write it. It matters most inside a function, where every variable you use is local to that call and starts fresh each time the function is called. `Global` and `Const` can only be written in the main program itself, not inside a function and not inside a block such as an `If` or a loop. Otherwise it is a compile error: `'Global' can only appear in main program` or `'Const' can only appear in main program`.

You can give a value in the declaration (`Global lives = 3`) and declare several names in one line (`Local a, b#, c$`).

## Const

A constant is a name for a value that never changes. It must have its value when you declare it:

```bb
Const MaxEnemies = 20
Const Title$ = "Bolt"
```

You can use a constant in the main program and in functions. Giving it a new value is a compile error, `Constants can not be assigned to`.

## True, False and Pi

`True` is 1 and `False` is 0. `Pi` is the float 3.14159. They are fixed words, not variables.

## Changing the kind of a value

- `Int(x)` gives a whole number. A float is rounded to the nearest whole number, and a half goes to the even one, so `Int(2.5)` is 2 and `Int(3.5)` is 4. For a string, it reads the digits at the start of the text and gives 0 if there are none.
- `Float(x)` gives a float.
- `Str(x)` gives text. A float is written with at most six significant digits.

Storing a float in a whole-number variable rounds it in the same way:

```bb run
a = 2.5
b = 3.5
Print a + " " + b            ; 2 4
Print Int("42 apples") + 1   ; 43
Print Str(Pi)
```

## See also

- [Operators](operators.md)
- [Type and objects](types.md)
- [Functions](functions.md)
