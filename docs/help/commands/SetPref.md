Saves a value under a name, so that the game still has it the next time it runs.

## Parameters

- `key$`: the name of the value, such as `"volume"` or `"best score"`.
- `value$`: the value. A number is saved as its text.

## Things to know

- The values are kept in a file called `.prefs` in the program's start folder. In a game made with `bolt export` it is in the game's save folder instead (see the [export guide](../guides/export.md)). `ChangeDir` does not move it.
- The game needs no file code. Bolt writes the file on `Flip` when a value has changed, and once more when the program ends.
- Names are case-sensitive: `"Volume"` and `"volume"` are two values. A name cannot be empty and cannot contain `=` or a line break. Such a name stops the program with `A preference name cannot be empty or contain "=" or a line break: "<name>"`. A value with a line break stops it with `A preference value cannot contain a line break`.
- Spaces at either end of a value and `=` inside it are kept.
- If the file cannot be written, the game goes on. The values stay, Bolt tries again after the next change and when the program ends, and one line goes to the debug log.
- `bolt export` never packs `.prefs` into the app, so the values you set while you make the game do not reach the players.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `Pref`
- `PrefInt`
- `PrefFloat`
- `DeletePref`
- `ClearPrefs`

## Example

```bb run
; Counts how many times this program has run.
runs = PrefInt("runs") + 1
SetPref "runs", runs
Print "This program has run " + PrefInt("runs") + " times."
; The value is saved when the program ends. Run it again: the next run reads it too.
```
