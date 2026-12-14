Tells how far a value lies from one value to another: the reverse of `Lerp`.

## Parameters

- `a#`: the value that gives 0.
- `b#`: the value that gives 1.
- `value#`: the value to measure.

## Returns

`(value# - a#) / (b# - a#)`: 0 at `a#`, 1 at `b#`, and beyond those outside. 0 when `a#` and `b#` are equal.

## Things to know

- Use it to turn a measurement into a fraction, such as how full a bar should be.
- `Remap` does `InvLerp` and `Lerp` in one go.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `Lerp`
- `Remap`
- `Clamp`

## Example

```bb run
fuel# = 35
Print "Tank: " + Int(InvLerp(0, 50, fuel#) * 100) + "% full"
```
