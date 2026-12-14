Tells you whether a value is saved under a name.

## Parameters

- `key$`: the name of the value.

## Returns

1 when the name has a value, otherwise 0. A value that is an empty string counts.

## Things to know

- Use it for a first run: when the name has no value yet, the game has never saved it.
- Names are case-sensitive: `"Seen"` and `"seen"` are two values.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `SetPref`
- `Pref`
- `DeletePref`

## Example

```bb run
If PrefExists("seen intro") Then
	Print "Welcome back."
Else
	Print "Welcome. This is your first run."
	SetPref "seen intro", 1
EndIf
```
