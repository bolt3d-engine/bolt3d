Reads a piece of text that `WriteString` stored, with its length in front.

## Parameters

- `stream`: the handle that `ReadFile` or `OpenFile` gave.

## Returns

The text. At the end of the file, or when the stored length is 0 or less, it gives an empty string.

## Things to know

- The command reads a four-byte length and then that many characters, one byte for each. It cannot read a plain text file: use `ReadLine` for that.
- If the file has fewer bytes than the length says, the text is still that long and the missing characters are zero bytes.
- A length of more than 64 MB that the file does not hold stops the program with `Out of memory`.
- A handle that is not an open file stops the program with `Stream does not exist`.

## See also

- `WriteString`
- `ReadLine`
- `ReadInt`
- `Eof`

## Example

```bb
file$ = SystemProperty$("tempdir") + "bolt_readstring_demo.bin"

out = WriteFile(file$)
WriteString out, "Hello"
WriteString out, ""
WriteString out, "Blitz BASIC"
CloseFile out

in = ReadFile(file$)
While Not Eof(in)
	text$ = ReadString(in)
	Print "[" + text$ + "] has " + Len(text$) + " characters"
Wend
CloseFile in

DeleteFile file$
```

This example has no Run button because it writes a file.
