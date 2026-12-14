Gives back the value saved under a name as a whole number.

## Parameters

- `key$`: the name of the value.
- `fallback`: what to give back when there is no value under that name. Leave it out for 0.

## Returns

The value as `Int` converts text: `"12"` gives 12, `"12 lives"` gives 12, and text that does not start with a number gives 0. When the name has no value it gives `fallback`.

## Things to know

- `fallback` is only for a missing value. A value that is not a number gives 0, not `fallback`.
- Save the number with `SetPref`: `SetPref "level", 3`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `SetPref`
- `Pref`
- `PrefFloat`
- `PrefExists`

## Example

```bb run
level = PrefInt("level", 1)
Print "Start at level " + level
SetPref "level", level + 1
```
