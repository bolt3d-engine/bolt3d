Tells you whether the program is running on Windows.

## Returns

1 when it runs on Windows, otherwise 0. Exactly one of `IsWindows`, `IsLinux` and `IsMacOS` gives 1.

## Things to know

- Use it in the few places where a program must differ by system, such as a folder for saved games, or a key one keyboard lacks.
- Blitz3D ran on Windows only, so a program that uses this command does not run on real Blitz3D.

## See also

- `IsLinux`
- `IsMacOS`

## Example

```bb run
If IsWindows() Then
	saves$ = "saves\"
Else
	saves$ = "saves/"
EndIf
Print "Saved games go in " + saves$
```
