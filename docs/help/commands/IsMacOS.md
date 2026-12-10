Tells you whether the program is running on macOS.

## Returns

1 when it runs on macOS, otherwise 0. Exactly one of `IsWindows`, `IsLinux` and `IsMacOS` gives 1.

## Things to know

- Use it in the few places where a program must differ by system.
- Blitz3D ran on Windows only, so a program that uses this command does not run on real Blitz3D.

## See also

- `IsWindows`
- `IsLinux`

## Example

```bb run
If IsMacOS() Then
	Print "Running on macOS"
Else
	Print "Not running on macOS"
EndIf
```
