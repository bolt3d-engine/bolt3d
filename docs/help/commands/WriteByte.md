Writes one byte to a file.

## Parameters

- `stream`: the handle that `WriteFile` or `OpenFile` gave.
- `byte`: the value to write. Only the low 8 bits are kept, so 300 is written as 44 and -1 as 255.

## Things to know

- The file grows by one byte at the write position, and the position moves on by one.
- A file opened with `ReadFile` cannot be written: the command does nothing and gives no error.
- `ReadByte` reads the byte back.
- A handle that is not an open file stops the program with `Stream does not exist`.
- Close the file with `CloseFile` when you are done, so that all of it is saved.

## See also

- `ReadByte`
- `WriteShort`
- `WriteBytes`
- `WriteFile`
- `CloseFile`

## Example

```bb
file$ = SystemProperty$("tempdir") + "bolt_writebyte_demo.bin"

out = WriteFile(file$)
WriteByte out, 65
WriteByte out, 300
WriteByte out, -1
CloseFile out

Print "Size: " + FileSize(file$)
in = ReadFile(file$)
Print ReadByte(in)
Print ReadByte(in)
Print ReadByte(in)
CloseFile in

DeleteFile file$
```

This example has no Run button because it writes a file.
