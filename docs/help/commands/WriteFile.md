Creates a file for writing, or empties it if it already exists, and gives back a handle to it.

## Parameters

- `filename$`: the name of the file, with a folder in front if it is not in the current folder (see `CurrentDir`).

## Returns

A file handle, to pass to `WriteLine`, `WriteInt`, `CloseFile` and the other file commands. It is 0 when the file cannot be made: an empty name, a folder that does not exist, a file the system will not let the program write, or a name with one of the characters `* ? " < > |`.

## Things to know

- Everything already in the file is lost the moment `WriteFile` runs, even if nothing is written afterwards.
- The handle can only write. `Eof` on it is always 1, and reading from it gives nothing. To read and write one file, use `OpenFile`.
- Close the file with `CloseFile` when the program has finished with it. A file the program still has open cannot be deleted with `DeleteFile`.
- Keep the temporary folder, `SystemProperty$("tempdir")`, for files a program only needs while it runs.
- In Blitz3D a name has to be written the Windows way. On Linux and macOS Bolt takes either `\` or `/` and finds a name whatever its case.

## See also

- `ReadFile`
- `OpenFile`
- `CloseFile`
- `FileType`
- `DeleteFile`

## Example

```bb
Graphics 640,480,0,2
path$ = SystemProperty$("tempdir") + "bolt_demo.txt"

file = WriteFile(path$)
If file = 0 Then RuntimeError "Cannot write the file."
WriteLine file,"first line"
WriteLine file,"second line"
CloseFile file

file = ReadFile(path$)
While Not Eof(file)
	Print ReadLine(file)
Wend
Print "File size: " + FileSize(path$) + " bytes"
CloseFile file

DeleteFile path$
Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```

This example has no Run button because it writes a file.
