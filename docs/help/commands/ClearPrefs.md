Removes every saved value.

## Things to know

- With no values left, the next save deletes the file `.prefs`. That happens on the next `Flip`, or when the program ends.
- Use it for a "reset settings" choice in a menu.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `SetPref`
- `DeletePref`
- `PrefExists`

## Example

```bb run
SetPref "volume", 0.5
SetPref "language", "English"
ClearPrefs
Print "Volume saved: " + PrefExists("volume")
Print "Language saved: " + PrefExists("language")
```
