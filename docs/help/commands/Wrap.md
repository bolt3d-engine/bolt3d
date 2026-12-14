Brings a value back into a range by going round, as an angle past 360 comes back to 0.

## Parameters

- `value#`: the value to bring into the range.
- `low#`: the start of the range.
- `high#`: the end of the range, which the result never reaches.

## Returns

A value from `low#` up to, but not including, `high#`, at the same place in the range as `value#`. `low#` when the range is empty.

## Things to know

- `Wrap(angle, 0, 360)` keeps an angle in 0 to 360; `Wrap(angle, -180, 180)` in -180 to 180.
- It suits anything that goes round: a ship leaving one side of the screen comes back on the other with `Wrap(x, 0, 640)`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `Clamp`
- `AngleDiff`

## Example

```bb run
Print Wrap(370, 0, 360)
Print Wrap(-30, 0, 360)
Print Wrap(650, 0, 640)
```
