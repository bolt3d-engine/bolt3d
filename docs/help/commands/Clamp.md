Holds a value between a low and a high bound.

## Parameters

- `value#`: the value to hold.
- `low#`: the smallest value to give back.
- `high#`: the largest value to give back.

## Returns

`value#` when it is between the bounds, otherwise the bound it went past.

## Things to know

- Bounds given the wrong way round are swapped: `Clamp(x, 10, 0)` is the same as `Clamp(x, 0, 10)`.
- It works for whole numbers too: `lives = Clamp(lives, 0, 5)` with an integer `lives` is exact. `Print Clamp(7, 0, 5)` prints `5.0`, because the result is a float.
- A program that has its own function called `Clamp` uses its own.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `Wrap`
- `Lerp`
- `Approach`

## Example

```bb run
health = 80
health = Clamp(health + 35, 0, 100)
Print "Health: " + health
speed# = Clamp(-4.5, -3, 3)
Print "Speed: " + speed#
```
