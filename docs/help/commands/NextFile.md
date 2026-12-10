Returns the name of the next file or folder in a folder opened with `ReadDir`, or an empty string when there are no more.

## Parameters

- `dir`: the handle that `ReadDir` returned.

## Returns

The name alone, without the folder in front. Each call moves on to the next entry. After the last entry it returns an empty string, and goes on doing so.

## Things to know

- Use `FileType` with the folder's name added in front to tell a file from a folder.
- The first two names of most folders are `.` and `..`. Skip them when you are looking for real files.
- A handle that is 0, was never opened or has been closed stops the program with `Directory does not exist`.
- Names come in the case they have on disk, ignoring capital letters for the order.

## See also

- `ReadDir`
- `CloseDir`
- `FileType`
- `FileSize`

## Example

```bb run
Graphics 640,480,0,2
dir$ = "../media/"
folder = ReadDir(dir$)
If folder = 0 Then RuntimeError "Cannot read the folder."

files = 0
folders = 0
name$ = NextFile(folder)
While name$ <> ""
	If name$ <> "." And name$ <> ".." Then
		If FileType(dir$ + name$) = 2 Then folders = folders + 1 Else files = files + 1
	EndIf
	name$ = NextFile(folder)
Wend
CloseDir folder

Print dir$
Print files + " files, " + folders + " folders"
Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```
