Reads two bytes from a file as one whole number from 0 to 65535.

## Parameters

- `stream`: the handle that `ReadFile` or `OpenFile` gave.

## Returns

The 16-bit number, from 0 to 65535. Bytes that are not there, at the end of the file, read as 0.

## Things to know

- The low byte comes first, as `WriteShort` writes it. The read position moves on by two bytes.
- The number is never negative: a `WriteShort` of -2 comes back as 65534.
- A file with one byte left gives that byte as the low byte and 0 as the high byte.
- A handle that is not an open file stops the program with `Stream does not exist`.

## See also

- `WriteShort`
- `ReadByte`
- `ReadInt`
- `PeekShort`

## Example

```bb
file$ = SystemProperty$("tempdir") + "bolt_readshort_demo.bin"

out = WriteFile(file$)
WriteShort out, 1000
WriteShort out, 65535
WriteShort out, -2
CloseFile out

in = ReadFile(file$)
While Not Eof(in)
	Print "Short: " + ReadShort(in)
Wend
CloseFile in

DeleteFile file$
```

This example has no Run button because it writes a file.
