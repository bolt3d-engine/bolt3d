Gives back the value saved under a name.

## Parameters

- `key$`: the name of the value.
- `fallback$`: what to give back when there is no value under that name. Leave it out for an empty string.

## Returns

The value exactly as `SetPref` saved it, spaces and all, or `fallback$` when the name has no value.

## Things to know

- Names are case-sensitive: `"Name"` and `"name"` are two values.
- The values come from the file `.prefs` in the program's start folder, or in the save folder of a game made with `bolt export`. Bolt reads it the first time the program asks for a value.
- A value saved as an empty string is still a value, so `Pref$` gives back the empty string and not `fallback$`. Use `PrefExists` to tell the two apart.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `SetPref`
- `PrefInt`
- `PrefFloat`
- `PrefExists`

## Example

```bb run
name$ = Pref$("name", "nobody")
Print "The saved name was: " + name$
SetPref "name", "Ada"
Print "The saved name is now: " + Pref$("name")
; The next run reads "Ada" back too.
```
