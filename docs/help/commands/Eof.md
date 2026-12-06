Tells whether a file has no more bytes to read, so that a loop can stop at the end of a file.

## Parameters

- `stream`: the handle that `ReadFile`, `OpenFile` or `WriteFile` gave.

## Returns

1 when the read position is at the end of the file, otherwise 0.

## Things to know

- The answer is 1 as soon as the last byte has been read, not one read later. A loop `While Not Eof(file)` therefore reads every byte and then stops.
- A file opened with `WriteFile` always answers 1, because nothing can be read from it. A file that is empty answers 1 at once.
- A handle that is not an open file stops the program with `Stream does not exist`. A file that `CloseFile` closed counts as not open.

## See also

- `ReadFile`
- `ReadLine`
- `ReadByte`
- `ReadAvail`
- `CloseFile`

## Example

```bb
file$ = SystemProperty$("tempdir") + "bolt_eof_demo.txt"

out = WriteFile(file$)
WriteLine out, "first"
WriteLine out, "second"
WriteLine out, "third"
CloseFile out

in = ReadFile(file$)
While Not Eof(in)
	Print "Line: " + ReadLine(in)
Wend
CloseFile in

DeleteFile file$
```

This example has no Run button because it writes a file.
