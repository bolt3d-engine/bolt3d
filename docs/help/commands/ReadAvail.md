Tells how many bytes a stream can give at once without waiting.

## Parameters

- `stream`: the handle that `ReadFile`, `OpenFile` or `WriteFile` gave.

## Returns

The number of bytes ready to read. For a file this is always 0.

## Things to know

- Bolt has files as its only streams, and a file always answers 0, even when it has bytes left. Do not use `ReadAvail` to find the end of a file: use `Eof`.
- A handle that is not an open file stops the program with `Stream does not exist`.

## See also

- `Eof`
- `ReadFile`
- `ReadBytes`

## Example

```bb
file$ = SystemProperty$("tempdir") + "bolt_avail_demo.bin"

out = WriteFile(file$)
WriteInt out, 12345
CloseFile out

in = ReadFile(file$)
Print "ReadAvail: " + ReadAvail(in)
Print "Eof: " + Eof(in)
Print "Value: " + ReadInt(in)
Print "Eof now: " + Eof(in)
CloseFile in

DeleteFile file$
```

This example has no Run button because it writes a file.
