Reads four bytes from a file as one number with a fraction.

## Parameters

- `stream`: the handle that `ReadFile` or `OpenFile` gave.

## Returns

The number, which `WriteFloat` wrote as a 32-bit float. Bytes that are not there, at the end of the file, read as 0.

## Things to know

- The read position moves on by four bytes.
- A 32-bit float keeps about seven digits, so a number such as 0.1 comes back as the nearest value it can hold.
- A handle that is not an open file stops the program with `Stream does not exist`.

## See also

- `WriteFloat`
- `ReadInt`
- `PeekFloat`

## Example

```bb
file$ = SystemProperty$("tempdir") + "bolt_readfloat_demo.bin"

out = WriteFile(file$)
WriteFloat out, 3.25
WriteFloat out, -0.5
WriteFloat out, 100.125
CloseFile out

in = ReadFile(file$)
While Not Eof(in)
	Print "Float: " + ReadFloat(in)
Wend
CloseFile in

DeleteFile file$
```

This example has no Run button because it writes a file.
