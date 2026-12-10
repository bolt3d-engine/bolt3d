Returns the size of a file in bytes.

## Parameters

- `file$`: the name of the file, as a full path or one counted from the current folder.

## Returns

The size in bytes. It is 0 for a file that does not exist, for a folder, and for an empty name or an empty file, so use `FileType` to tell these apart.

## Things to know

- The last part of the name may hold `*` or `?`. Then the size of the first matching file, in order ignoring capital letters, comes back: `FileSize("data\*.txt")`.
- In Blitz3D a name has to be written the Windows way. On Linux and macOS Bolt takes either `\` or `/` and finds a name whatever its case.

## See also

- `FileType`
- `FilePos`
- `ReadFile`
- `CopyFile`

## Example

```bb
Graphics 640,480,0,2
path$ = SystemProperty$("tempdir") + "bolt_size.txt"

file = WriteFile(path$)
WriteInt file,1
WriteInt file,2
CloseFile file

Print "Two Ints: " + FileSize(path$) + " bytes"
Print "A folder: " + FileSize(SystemProperty$("tempdir"))
Print "Missing: " + FileSize(path$ + ".none")
DeleteFile path$

Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```

This example has no Run button because it writes a file.
