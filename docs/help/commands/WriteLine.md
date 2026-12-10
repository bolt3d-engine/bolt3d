Writes a line of text to a file and ends it with a line end, so that `ReadLine` or a text editor can read it.

## Parameters

- `stream`: the handle that `WriteFile` or `OpenFile` gave.
- `string$`: the text of the line. Each character takes one byte.

## Things to know

- Two bytes follow the text, a carriage return and a line feed (characters 13 and 10), so a line of 8 characters adds 10 bytes to the file.
- An empty string writes an empty line.
- A file opened with `ReadFile` cannot be written: the command does nothing and gives no error.
- A handle that is not an open file stops the program with `Stream does not exist`.

## See also

- `ReadLine`
- `WriteString`
- `WriteFile`
- `CloseFile`

## Example

```bb
file$ = SystemProperty$("tempdir") + "bolt_writeline_demo.txt"

out = WriteFile(file$)
WriteLine out, "Level 1"
WriteLine out, ""
WriteLine out, "Score 250"
CloseFile out

Print "Size: " + FileSize(file$) + " bytes"
in = ReadFile(file$)
While Not Eof(in)
	Print "[" + ReadLine(in) + "]"
Wend
CloseFile in

DeleteFile file$
```

This example has no Run button because it writes a file.
