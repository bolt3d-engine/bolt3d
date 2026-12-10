Opens an existing file for both reading and writing, with the position at its first byte, and gives back a handle to it.

## Parameters

- `filename$`: the name of the file, with a folder in front if it is not in the current folder (see `CurrentDir`).

## Returns

A file handle, to pass to the read and write commands. It is 0 when the file does not exist, when the name is empty, or when the system will not open it.

## Things to know

- `OpenFile` does not create a file: use `WriteFile` first for a new one. It does not empty a file either.
- Writing replaces the bytes at the current position, so writing 1 byte at the start of a longer file changes only that byte. `SeekFile` moves the position and `FilePos` tells it.
- Close the file with `CloseFile` when the program has finished with it.
- In Blitz3D a name has to be written the Windows way. On Linux and macOS Bolt takes either `\` or `/` and finds a name whatever its case.

## See also

- `ReadFile`
- `WriteFile`
- `SeekFile`
- `FilePos`
- `CloseFile`

## Example

```bb
Graphics 640,480,0,2
path$ = SystemProperty$("tempdir") + "bolt_open.txt"

file = WriteFile(path$)
WriteLine file,"hello"
CloseFile file

; Replace the first letter without touching the rest.
file = OpenFile(path$)
If file = 0 Then RuntimeError "Cannot open the file."
WriteByte file,72
CloseFile file

file = ReadFile(path$)
Print ReadLine(file)
CloseFile file

DeleteFile path$
Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```

This example has no Run button because it writes a file.
