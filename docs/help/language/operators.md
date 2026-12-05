# Operators

An operator combines values into a new value. This page lists them from the strongest binding to the weakest. When two operators are equally strong, the left one is done first.

| Operators | What they do |
|---|---|
| `^` | power (the result is always a float) |
| `*` `/` `Mod` | multiply, divide, remainder |
| `Shl` `Shr` `Sar` | shift the bits of a whole number |
| `+` `-` | add, subtract |
| `=` `<>` `<` `>` `<=` `>=` | compare: the result is 1 for true, 0 for false |
| `And` `Or` `Xor` | combine whole numbers bit by bit |

`-x` and `+x` are written in front of a value. `Not` is explained below. Use brackets to say what goes first.

## Arithmetic

When both sides are whole numbers, the result is a whole number: `7 / 2` is 3, because the whole-number division drops the fraction. When either side is a float, the result is a float: `7 / 2.0` is 3.5.

`Mod` gives the remainder. For whole numbers, the result has the sign of the left side, so `-7 Mod 3` is -1. For floats it is the floating-point remainder.

A division by a constant zero is a compile error, `Division by zero`. A whole-number division by a variable that turns out to be zero stops the program with `Integer divide by zero`.

```bb run
Print 7 / 2
Print 7 / 2.0
Print 7 Mod 3
Print 2 ^ 10
Print 2 + 3 * 4
Print (2 + 3) * 4
```

## Text

With `+`, text is joined. If one side is text and the other a number, the number is turned into text first, so `"Score: " + 5` is `Score: 5`. No other operator works on text except the comparisons. Any other one is a compile error, `Operator cannot be applied to strings`.

Text is compared character by character, by character code. `"apple" < "banana"` is 1, and capitals come before small letters.

## And, Or, Xor, Not

`And`, `Or` and `Xor` work on whole numbers, bit by bit. As a comparison gives 1 or 0, they join conditions well:

```bb
If lives > 0 And time# > 0 Then Print "still playing"
```

But they are not the "and" of everyday speech on other numbers: `6 And 3` is 2, the bits both have.

`Not x` is 1 when `x` is 0, and 0 otherwise. It takes everything after it up to the end of the expression, so `Not a = b` means `Not (a = b)`. For that reason it can only start an expression. `a And Not b` is a compile error (`Expecting expression`). Put brackets round it: `a And (Not b)`.

## Shifts

`Shl` moves the bits to the left, which doubles the number for each place. `Shr` moves them right and fills with zeros. `Sar` moves them right and keeps the sign, so `-16 Sar 2` is -4. The count is used modulo 32.

## Abs and Sgn

`Abs(x)` drops the minus sign and `Sgn(x)` gives -1, 0 or 1 by the sign of `x`. Both give a whole number for a whole number and a float for a float. They are written like commands but they are part of the language.

## Things to know

- Dividing a whole number that is not a constant by a constant power of two (`n / 2`, `n / 8`) rounds towards minus infinity, as Blitz3D's compiler does. With `n = -7`, `n / 2` is -4. Two constants, `-7 / 2`, are worked out when the program is compiled and round towards zero, giving -3, and so does dividing by a variable that holds 2.

## See also

- [Variables and constants](variables.md)
- [If and Select](conditions.md)
