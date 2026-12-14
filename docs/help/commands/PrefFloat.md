Gives back the value saved under a name as a number with a fraction.

## Parameters

- `key$`: the name of the value.
- `fallback#`: what to give back when there is no value under that name. Leave it out for 0.

## Returns

The value as `Float` converts text: `"0.5"` gives 0.5, and text that does not start with a number gives 0. When the name has no value it gives `fallback#`.

## Things to know

- `fallback#` is only for a missing value. A value that is not a number gives 0, not `fallback#`.
- Save the number with `SetPref`: `SetPref "volume", 0.8`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `SetPref`
- `Pref`
- `PrefInt`
- `PrefExists`

## Example

```bb run
volume# = PrefFloat("volume", 0.8)
Print "Volume: " + volume#
SetPref "volume", 0.5
Print "Volume now: " + PrefFloat("volume")
```
