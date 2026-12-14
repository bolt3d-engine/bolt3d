Removes the value saved under a name.

## Parameters

- `key$`: the name of the value.

## Things to know

- A name that has no value is fine: nothing happens.
- The file changes on the next `Flip`, or when the program ends.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `SetPref`
- `PrefExists`
- `ClearPrefs`

## Example

```bb run
SetPref "best score", 500
Print "Saved: " + PrefExists("best score")
DeletePref "best score"
Print "After DeletePref: " + PrefExists("best score")
```
