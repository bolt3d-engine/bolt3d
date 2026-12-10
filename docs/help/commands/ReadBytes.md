Reads bytes from a file into a bank and tells how many were read.

## Parameters

- `bank`: the handle that `CreateBank` gave. The bytes go into it.
- `file`: the handle that `ReadFile` or `OpenFile` gave.
- `offset`: where in the bank the first byte goes, counted in bytes from its start (0 is the first byte).
- `count`: how many bytes to read. The range from `offset` to `offset + count` must lie inside the bank.

## Returns

The number of bytes read. It is less than `count` when the file ends first, and 0 for a file opened with `WriteFile`.

## Things to know

- Bytes of the bank that the file did not fill keep the value they had.
- The read position of the file moves on by the number of bytes read.
- A range outside the bank stops the program with `Offset out of range`. A bad bank handle stops it with `bbBank does not exist`, and a bad file handle with `Stream does not exist`.
- To read a whole file, make the bank `FileSize` bytes long first.

## See also

- `WriteBytes`
- `CreateBank`
- `FileSize`
- `PeekByte`
- `ReadFile`

## Example

```bb
file$ = SystemProperty$("tempdir") + "bolt_readbytes_demo.bin"

out = WriteFile(file$)
For i = 1 To 10
	WriteByte out, i * 10
Next
CloseFile out

size = FileSize(file$)
bank = CreateBank(size)
in = ReadFile(file$)
got = ReadBytes(bank, in, 0, size)
CloseFile in
Print "Read " + got + " of " + size + " bytes"
For i = 0 To got - 1
	Print "Byte " + i + " = " + PeekByte(bank, i)
Next

FreeBank bank
DeleteFile file$
```

This example has no Run button because it writes a file.
