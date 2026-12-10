Returns a piece of information about the computer or the program's folders, chosen by a name.

## Parameters

- `property$`: the name of the property, in any capitals. The names are `cpu`, `os`, `appdir`, `windowsdir`, `systemdir` and `tempdir`. Any other name gives an empty string.

## Returns

A string. `cpu` always gives `Intel`. `os` gives `Windows 2000`, `Windows XP`, `Windows Server 2003`, `Windows Vista` or `Windows 7` on those versions, and an empty string on every other version of Windows. On other systems the answer follows the version number that .NET reports there, which is the kernel's on Linux, so it can be a Windows name that does not fit. `appdir` is the folder of the program's `.bb` file when it is run from Bolt3D or `bolt run`, `windowsdir` and `systemdir` are the Windows folders, and `tempdir` is the folder for temporary files. Each folder name ends with a backslash.

## Things to know

- Folder names use backslashes, as on Windows, on every system.
- `windowsdir` and `systemdir` are empty strings on a system that has no such folders.
- Any other name, such as the names Blitz3D has for DirectX handles, gives an empty string.
- Write temporary files into `tempdir` and not next to the program.

## See also

- `GetEnv`
- `CommandLine`
- `IsWindows`
- `CurrentDir`

## Example

```bb run
Print "Program folder: " + SystemProperty("appdir")
Print "Temporary folder: " + SystemProperty("tempdir")
Print "Processor: " + SystemProperty("cpu")
os$ = SystemProperty("os")
If os$ = "" Then os$ = "(not named)"
Print "System: " + os$
```
