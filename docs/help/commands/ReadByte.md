Reads one byte from a file and gives it as a whole number from 0 to 255.

## Parameters

- `stream`: the handle that `ReadFile` or `OpenFile` gave.

## Returns

The byte, from 0 to 255. At the end of the file, or on a file opened with `WriteFile`, it gives 0.

## Things to know

- The read position moves on by one byte. `WriteByte` wrote the byte that comes back here.
- A 0 can be a real byte or the end of the file: test `Eof` before the read to tell them apart.
- A handle that is not an open file stops the program with `Stream does not exist`.

## See also

- `WriteByte`
- `ReadShort`
- `ReadBytes`
- `Eof`
- `PeekByte`

## Example

```bb
file$ = SystemProperty$("tempdir") + "bolt_readbyte_demo.bin"

out = WriteFile(file$)
For i = 1 To 5
	WriteByte out, i * 50
Next
CloseFile out

in = ReadFile(file$)
While Not Eof(in)
	Print "Byte: " + ReadByte(in)
Wend
CloseFile in

DeleteFile file$
```

This example has no Run button because it writes a file.
