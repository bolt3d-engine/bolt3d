Writes bytes from a bank to a file and tells how many were written.

## Parameters

- `bank`: the handle that `CreateBank` gave. The bytes come from it.
- `file`: the handle that `WriteFile` or `OpenFile` gave.
- `offset`: where in the bank the first byte to write is, counted in bytes from its start (0 is the first byte).
- `count`: how many bytes to write. The range from `offset` to `offset + count` must lie inside the bank.

## Returns

The number of bytes written. It is 0 for a file opened with `ReadFile`, which cannot be written.

## Things to know

- The write position of the file moves on by the number of bytes written.
- A range outside the bank stops the program with `Offset out of range`. A bad bank handle stops it with `bbBank does not exist`, and a bad file handle with `Stream does not exist`.
- Close the file with `CloseFile` when you are done, so that all of it is saved.

## See also

- `ReadBytes`
- `CreateBank`
- `PokeByte`
- `WriteFile`
- `CloseFile`

## Example

```bb
file$ = SystemProperty$("tempdir") + "bolt_writebytes_demo.bin"

bank = CreateBank(8)
For i = 0 To 7
	PokeByte bank, i, 100 + i
Next

out = WriteFile(file$)
; Write the 4 bytes from offset 2 of the bank.
Print "Written: " + WriteBytes(bank, out, 2, 4)
CloseFile out

Print "File size: " + FileSize(file$)
in = ReadFile(file$)
While Not Eof(in)
	Print ReadByte(in)
Wend
CloseFile in

FreeBank bank
DeleteFile file$
```

This example has no Run button because it writes a file.
