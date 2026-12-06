Sets an environment variable for the current run of the program.

## Parameters

- `env_var$`: the name of the variable. A name that is empty or contains `=` is ignored.
- `value$`: the new value. An empty string removes the variable.

## Things to know

- The change lasts for this run only and reaches only `GetEnv` of this program. The system's own environment is never written, and programs started later do not see it.
- Setting a variable that the system has also hides the system's value for the rest of the run.
- Names match in any capitals: `GetEnv("greeting")` finds what `SetEnv "GREETING"` set.

## See also

- `GetEnv`
- `SystemProperty`
- `CommandLine`

## Example

```bb run
Print "[" + GetEnv("GAME_MODE") + "]"
SetEnv "GAME_MODE","easy"
Print "[" + GetEnv("game_mode") + "]"
SetEnv "GAME_MODE",""
Print "[" + GetEnv("GAME_MODE") + "]"
```
