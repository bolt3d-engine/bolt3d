Returns where an open file will read or write next, as a number of bytes from its start.

## Parameters

- `file_stream`: the handle that `ReadFile`, `WriteFile` or `OpenFile` returned.

## Returns

The position in bytes. A file that has just been opened is at 0. Each read or write moves it on by the bytes it used.

## Things to know

- A handle that is 0, was never opened or has been closed stops the program with `File does not exist`.
- `SeekFile` sets the position. `FilePos` after writing a whole file is the file's size.
- A file opened with `WriteFile` starts at 0, because it is emptied.

## See also

- `SeekFile`
- `FileSize`
- `Eof`
- `ReadFile`

## Example

```bb
Graphics 640,480,0,2
path$ = SystemProperty$("tempdir") + "bolt_pos.txt"

file = WriteFile(path$)
Print "At start: " + FilePos(file)
WriteInt file,1234
Print "After an Int: " + FilePos(file)
WriteLine file,"abc"
Print "After a line: " + FilePos(file)
CloseFile file
DeleteFile path$

Print "Esc: quit"
While Not KeyHit(1)
	Delay 20
Wend
End
```

This example has no Run button because it writes a file.
