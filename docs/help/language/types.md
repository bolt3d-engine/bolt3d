# Type and objects

A `Type` is a recipe for a kind of thing that has several values, such as a bullet with a place and a speed. Each thing made from the recipe is an object. Bolt keeps the objects of a type in one list, so you can walk through all of them.

```bb run
Type Bullet
	Field x#, y#
	Field speed#
End Type

For i = 1 To 3
	b.Bullet = New Bullet
	b\x# = i * 10
	b\speed# = 2.5
Next

For b.Bullet = Each Bullet
	Print "bullet at " + b\x#
Next

Print "There are " + 3 + " bullets"
Delete Each Bullet
```

## Making a type

`Type Name` starts it. Each `Field` line adds fields, one or several names with their signs (`Field x#, y#`). `End Type` ends it. A type is written in the main program. The fields of a new object start as 0, 0.0, an empty string and `Null`.

## Objects

- `New Bullet` makes an object and gives it back. Keep it in a variable that carries the type: `b.Bullet = New Bullet`. The `.Bullet` is written the first time you use the variable.
- `b\x#` reads or sets a field. The backslash goes between the object and the field.
- `Null` means no object. A variable that holds nothing is `Null`.
- `Delete b` frees one object. The variable still holds the old object, which no longer exists. Using a deleted object stops the program with `Object does not exist`. `Delete Each Bullet` frees them all.
- Comparing two objects with `=` or `<>` asks whether they are the same object. No other operator works on objects.

## Walking through the list

`For b.Bullet = Each Bullet` runs the lines once for each object, in the order of the list. It is safe to delete the object you are on.

- `First Bullet` is the first object and `Last Bullet` the last, or `Null` when there are none.
- `After b` is the next object and `Before b` the one before.
- `Insert b Before c` or `Insert b After c` moves the object `b` to a new place in the list. Both must be of the same type, or it is a compile error, `Objects types are differnt`.

## Handles

`Handle(b)` gives a whole number that stands for the object. You can store it, or write it to a file. `Object.Bullet(n)` turns the number back into the object. Use it with numbers you got from `Handle`, because any other number does not stand for an object.

```bb run
Type Thing
	Field name$
End Type

a.Thing = New Thing
a\name$ = "first"
id = Handle(a)
b.Thing = Object.Thing(id)
Print b\name$
Print (a = b)
```

## See also

- [Loops](loops.md)
- [Arrays](arrays.md)
- [Variables and constants](variables.md)
