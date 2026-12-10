Returns the value of an environment variable, the named settings the system gives every program.

## Parameters

- `env_var$`: the name of the variable, for example `PATH` or `TEMP`.

## Returns

The value as a string. It is an empty string when the variable does not exist, has no value or the name is empty.

## Things to know

- A value set earlier with `SetEnv` in the same run wins over the system's. A variable that `SetEnv` removed reads as empty even if the system has it.
- Names that `SetEnv` set match in any capitals. Names read from the system follow the system's own rule.

## See also

- `SetEnv`
- `SystemProperty`
- `CommandLine`

## Example

```bb run
path$ = GetEnv("PATH")
If path$ = "" Then
	Print "PATH is not set."
Else
	Print "PATH has " + Len(path$) + " characters."
EndIf

SetEnv "GREETING","Hello"
Print GetEnv("GREETING")
```
