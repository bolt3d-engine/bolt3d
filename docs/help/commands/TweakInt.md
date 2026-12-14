Gives a whole number you are still tuning, such as a number of lives or enemies, so that it can be changed without editing the code.

## Parameters

- `name$`: the tweak's name, such as `"level/enemies"`.
- `value`: the value the code gives, used unless something else sets one.
- `low`: the smallest value it should take.
- `high`: the largest value it should take.

## Returns

The tweak's value as a whole number, from the same places as `Tweak`: `--tweak`, a `--tweaks` file, `tweaks.cfg`, else `value`. A value with a fraction is rounded to the nearest whole number, halves to the even one, as Blitz converts.

## Things to know

- Everything said for `Tweak` holds: where the values come from, the warnings, `bolt check --tweaks`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `Tweak`
- `TweakOn`

## Example

```bb run
enemies = TweakInt("level/enemies", 5, 1, 20)
Print "This level has " + enemies + " enemies"
```
