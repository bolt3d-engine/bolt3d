Reads four bytes from a file as one whole number.

## Parameters

- `stream`: the handle that `ReadFile` or `OpenFile` gave.

## Returns

The 32-bit number, from -2147483648 to 2147483647. Bytes that are not there, at the end of the file, read as 0.

## Things to know

- The low byte comes first, as `WriteInt` writes it. The read position moves on by four bytes.
- A file with fewer than four bytes left gives those bytes as the low ones and 0 for the rest.
- A handle that is not an open file stops the program with `Stream does not exist`.

## See also

- `WriteInt`
- `ReadShort`
- `ReadFloat`
- `PeekInt`

## Example

```bb
file$ = SystemProperty$("tempdir") + "bolt_readint_demo.bin"

out = WriteFile(file$)
WriteInt out, 100000
WriteInt out, -5
WriteInt out, 2147483647
CloseFile out

in = ReadFile(file$)
While Not Eof(in)
	Print "Integer: " + ReadInt(in)
Wend
CloseFile in

DeleteFile file$
```

This example has no Run button because it writes a file.
