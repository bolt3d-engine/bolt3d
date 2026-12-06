Reads a line of text from a file, up to the next line end, and gives it without the line end.

## Parameters

- `stream`: the handle that `ReadFile` or `OpenFile` gave.

## Returns

The line as text. An empty line, and a read at the end of the file, give an empty string.

## Things to know

- A line ends at a line feed (character 10). Every carriage return (character 13) is dropped wherever it stands, so files from Windows, Linux and the Mac old and new all read the same.
- The last line counts even when it has no line end.
- An empty string alone cannot tell an empty line from the end: loop with `While Not Eof(file)`.
- A line of more than 256 million characters stops the program with `Out of memory`.
- A handle that is not an open file stops the program with `Stream does not exist`.

## See also

- `WriteLine`
- `Eof`
- `ReadString`
- `ReadFile`
- `CloseFile`

## Example

```bb
file$ = SystemProperty$("tempdir") + "bolt_readline_demo.txt"

out = WriteFile(file$)
WriteLine out, "Highscores"
WriteLine out, ""
WriteLine out, "Ann 4200"
WriteLine out, "Bo 3100"
CloseFile out

in = ReadFile(file$)
n = 0
While Not Eof(in)
	n = n + 1
	Print n + ": [" + ReadLine(in) + "]"
Wend
CloseFile in

DeleteFile file$
```

This example has no Run button because it writes a file.
