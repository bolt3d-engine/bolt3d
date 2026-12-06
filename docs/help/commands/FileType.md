Tells whether a name is a file, a folder, or nothing.

## Parameters

- `file$`: the name to test, as a full path or one counted from the current folder.

## Returns

1 for a file, 2 for a folder and 0 when nothing of that name exists. An empty name gives 0.

## Things to know

- Use it before `ReadFile` to avoid a handle of 0, and after `CreateDir`, `DeleteFile` or `CopyFile`, which do not report failure.
- The name of a folder may end with a separator or not.
- In Blitz3D a name has to be written the Windows way. On Linux and macOS Bolt takes either `\` or `/` and finds a name whatever its case.

## See also

- `FileSize`
- `ReadFile`
- `ReadDir`
- `CreateDir`

## Example

```bb run
Graphics 640,480,0,2
dir$ = SystemProperty$("tempdir")
Print "Temporary folder: " + FileType(dir$)
Print "No such name: " + FileType(dir$ + "no such name 12345")
Print "Empty name: " + FileType("")
Print "(0 = nothing, 1 = file, 2 = folder)"

Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```
