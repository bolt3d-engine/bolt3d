Moves the read and write position of an open file to a byte position and returns it.

## Parameters

- `file_stream`: the handle that `ReadFile`, `WriteFile` or `OpenFile` returned.
- `pos`: the new position in bytes from the start of the file. 0 is the first byte.

## Returns

The new position. It is -1, and the position stays where it was, when `pos` is negative.

## Things to know

- A `pos` past the end of the file is accepted. The next read finds nothing and `Eof` gives 1.
- A handle that is 0, was never opened or has been closed stops the program with `File does not exist`.
- Use `SeekFile file,0` to read a file again from the start without closing it.
- `FilePos` tells the current position without changing it.

## See also

- `FilePos`
- `Eof`
- `FileSize`
- `OpenFile`

## Example

```bb
Graphics 640,480,0,2
path$ = SystemProperty$("tempdir") + "bolt_seek.txt"

file = WriteFile(path$)
WriteInt file,10
WriteInt file,20
WriteInt file,30
CloseFile file

file = ReadFile(path$)
SeekFile file,8
Print "Third number: " + ReadInt(file)
SeekFile file,0
Print "First number: " + ReadInt(file)
Print "Bad seek gives " + SeekFile(file,-5) + ", position still " + FilePos(file)
CloseFile file
DeleteFile path$

Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```

This example has no Run button because it writes a file.
