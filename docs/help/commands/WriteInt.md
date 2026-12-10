Writes a whole number to a file as four bytes.

## Parameters

- `stream`: the handle that `WriteFile` or `OpenFile` gave.
- `int`: the number to write, from -2147483648 to 2147483647. A number with a fraction is rounded first, so 1.9 is written as 2.

## Things to know

- The low byte is written first. The file grows by four bytes and the write position moves on by four.
- A file opened with `ReadFile` cannot be written: the command does nothing and gives no error.
- Read the number back with `ReadInt`.
- A handle that is not an open file stops the program with `Stream does not exist`.

## See also

- `ReadInt`
- `WriteShort`
- `WriteFloat`
- `WriteFile`
- `CloseFile`

## Example

```bb
file$ = SystemProperty$("tempdir") + "bolt_writeint_demo.bin"

out = WriteFile(file$)
WriteInt out, 123456
WriteInt out, -1
WriteInt out, 1.9
CloseFile out

Print "Size: " + FileSize(file$)
in = ReadFile(file$)
Print ReadInt(in)
Print ReadInt(in)
Print ReadInt(in)
CloseFile in

DeleteFile file$
```

This example has no Run button because it writes a file.
