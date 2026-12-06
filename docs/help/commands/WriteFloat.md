Writes a number with a fraction to a file as four bytes.

## Parameters

- `stream`: the handle that `WriteFile` or `OpenFile` gave.
- `float#`: the number to write. It is stored as a 32-bit float.

## Things to know

- The file grows by four bytes and the write position moves on by four.
- A file opened with `ReadFile` cannot be written: the command does nothing and gives no error.
- Read the number back with `ReadFloat`. A 32-bit float keeps about seven digits.
- A handle that is not an open file stops the program with `Stream does not exist`.

## See also

- `ReadFloat`
- `WriteInt`
- `WriteFile`
- `CloseFile`

## Example

```bb
file$ = SystemProperty$("tempdir") + "bolt_writefloat_demo.bin"

out = WriteFile(file$)
WriteFloat out, 1.5
WriteFloat out, -273.15
CloseFile out

Print "Size: " + FileSize(file$)
in = ReadFile(file$)
Print ReadFloat(in)
Print ReadFloat(in)
CloseFile in

DeleteFile file$
```

This example has no Run button because it writes a file.
