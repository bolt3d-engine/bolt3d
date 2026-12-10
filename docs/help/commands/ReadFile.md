Opens an existing file for reading only, with the position at its first byte, and gives back a handle to it.

## Parameters

- `filename$`: the name of the file, with a folder in front if it is not in the current folder (see `CurrentDir`).

## Returns

A file handle, to pass to `ReadLine`, `ReadInt`, `Eof` and the other read commands. It is 0 when the file does not exist, when the name is empty, or when the system will not open it.

## Things to know

- Test the handle before using it. A program that reads from 0 stops with `Stream does not exist`.
- `ReadFile` never creates a file and never changes one. Writing to the handle does nothing.
- Read until `Eof` gives 1, then stop. `SeekFile` goes back to an earlier position.
- Close the file with `CloseFile` when the program has finished with it.
- In Blitz3D a name has to be written the Windows way. On Linux and macOS Bolt takes either `\` or `/` and finds a name whatever its case.

## See also

- `WriteFile`
- `OpenFile`
- `CloseFile`
- `SeekFile`
- `FileSize`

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
