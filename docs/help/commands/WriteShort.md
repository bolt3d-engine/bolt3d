Writes a whole number to a file as two bytes.

## Parameters

- `stream`: the handle that `WriteFile` or `OpenFile` gave.
- `short`: the number to write. Only the low 16 bits are kept, so 70000 is written as 4464.

## Things to know

- The low byte is written first. The file grows by two bytes and the write position moves on by two.
- A file opened with `ReadFile` cannot be written: the command does nothing and gives no error.
- `ReadShort` reads the number back as 0 to 65535, so a negative number comes back as that plus 65536.
- A handle that is not an open file stops the program with `Stream does not exist`.

## See also

- `ReadShort`
- `WriteByte`
- `WriteInt`
- `WriteFile`
- `CloseFile`

## Example

```bb
file$ = SystemProperty$("tempdir") + "bolt_writeshort_demo.bin"

out = WriteFile(file$)
WriteShort out, 500
WriteShort out, -2
WriteShort out, 70000
CloseFile out

Print "Size: " + FileSize(file$)
in = ReadFile(file$)
Print ReadShort(in)
Print ReadShort(in)
Print ReadShort(in)
CloseFile in

DeleteFile file$
```

This example has no Run button because it writes a file.
