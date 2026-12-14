Shows a value under a name while the program runs, such as the player's speed, beside the tweaks.

## Parameters

- `name$`: the name to show it under, such as `"player/speed"`.
- `value$`: the value. A number is shown as `Str` writes it.

## Things to know

- Call it every frame for a value that changes; the latest value for each name is kept.
- `bolt run --json` gives the last value of each in `watches`, so a test run can check them.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `Tweak`
- `DebugLog`

## Example

```bb run
For lap = 1 To 3
	Watch "race/lap", lap
Next
Watch "race/state", "finished"
Print "Done"
```
