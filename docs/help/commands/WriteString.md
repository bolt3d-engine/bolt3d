Writes a piece of text to a file with its length in front, so that `ReadString` can read it back.

## Parameters

- `stream`: the handle that `WriteFile` or `OpenFile` gave.
- `string$`: the text to write. Each character takes one byte.

## Things to know

- The file grows by four bytes for the length plus one byte for each character, and the write position moves on by that much. An empty string writes the length 0 alone.
- No line end is added. To write a line of text that an editor can open, use `WriteLine`.
- A file opened with `ReadFile` cannot be written: the command does nothing and gives no error.
- A handle that is not an open file stops the program with `Stream does not exist`.

## See also

- `ReadString`
- `WriteLine`
- `WriteInt`
- `WriteFile`

## Example

```bb
file$ = SystemProperty$("tempdir") + "bolt_writestring_demo.bin"

out = WriteFile(file$)
WriteString out, "Hello"
WriteString out, "Bolt"
CloseFile out

Print "Size: " + FileSize(file$) + " (2 lengths of 4 bytes and 9 characters)"
in = ReadFile(file$)
Print ReadString(in)
Print ReadString(in)
CloseFile in

DeleteFile file$
```

This example has no Run button because it writes a file.
