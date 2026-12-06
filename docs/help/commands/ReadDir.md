Opens a folder so that the names inside it can be read one at a time with `NextFile`, and gives back a handle to it.

## Parameters

- `dirname$`: the folder to list, as a full path or one counted from the current folder (see `CurrentDir`). An empty name lists the top of the current drive, which is `/` on Linux and macOS.

## Returns

A folder handle, to pass to `NextFile` and `CloseDir`. It is 0 when the folder does not exist, or when the name is a file and not a folder.

## Things to know

- The list is fixed when `ReadDir` runs. Files made or deleted afterwards do not change it.
- The entries come in order, ignoring capital letters, and hold both files and folders. `.` and `..` come first, except when the folder is the top of a drive.
- Call `CloseDir` when the program has finished with the list.
- In Blitz3D a name has to be written the Windows way. On Linux and macOS Bolt takes either `\` or `/` and finds a name whatever its case.

## See also

- `NextFile`
- `CloseDir`
- `FileType`
- `CurrentDir`

## Example

```bb run
Graphics 640,480,0,2
dir$ = SystemProperty$("tempdir")
Print "First entries of " + dir$

folder = ReadDir(dir$)
If folder = 0 Then RuntimeError "Cannot read the folder."
For i = 1 To 12
	name$ = NextFile(folder)
	If name$ = "" Then Exit
	If FileType(dir$ + name$) = 2 Then name$ = name$ + "  (folder)"
	Print name$
Next
CloseDir folder

Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```
