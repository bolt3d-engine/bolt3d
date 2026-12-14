Gives a switch you are still deciding on, such as fog or a debug display, so that it can be turned on or off without editing the code.

## Parameters

- `name$`: the tweak's name, such as `"fx/fog"`.
- `value`: whether it is on in the code: `True` or `False`.

## Returns

1 when the switch is on, 0 when it is off. A file or `--tweak` may say `1`, `0`, `on`, `off`, `true`, `false`, `yes` or `no`.

## Things to know

- Everything said for `Tweak` holds: where the values come from, the warnings, `bolt check --tweaks`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `Tweak`
- `TweakInt`

## Example

```bb run
If TweakOn("debug/grid", False) Then Print "Drawing the grid" Else Print "No grid"
```
