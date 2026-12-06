Copies the bytes that are left in one file into another file, starting at the other file's position.

## Parameters

- `src_stream`: the handle of the file to copy from, from `ReadFile` or `OpenFile`.
- `dest_stream`: the handle of the file to copy to, from `OpenFile`.
- `buffer_size`: how many bytes to move at a time, from 1 to 1048576. Leave it out for 16384.

## Things to know

- The copy runs from the read position of the source to its end, and writes over the destination from its write position.
- The destination must still have bytes ahead of its position. Before each chunk the command stops if the destination is at its end, so a file opened with `WriteFile`, or an empty file opened with `OpenFile`, receives nothing. A chunk that is already moving may run past the end, so the destination can grow by up to one chunk.
- To copy a whole file by name, use `CopyFile` instead.
- A `buffer_size` below 1 or above 1048576 stops the program with `Illegal buffer size`.
- A handle that is not an open file stops the program with `Stream does not exist`.
- Both files stay open: close them with `CloseFile`.

## See also

- `CopyFile`
- `OpenFile`
- `ReadFile`
- `ReadBytes`
- `CloseFile`

## Example

```bb
temp$ = SystemProperty$("tempdir")
source$ = temp$ + "bolt_copystream_a.txt"
target$ = temp$ + "bolt_copystream_b.txt"

out = WriteFile(source$)
WriteLine out, "Line one"
WriteLine out, "Line two"
CloseFile out

; The target must already hold bytes for the copy to write over.
out = WriteFile(target$)
WriteString out, "------------------------------------------------"
CloseFile out

in = ReadFile(source$)
dest = OpenFile(target$)
CopyStream in, dest
CloseFile in
CloseFile dest

Print "Target has " + FileSize(target$) + " bytes"
in = ReadFile(target$)
Print "[" + ReadLine(in) + "]"
Print "[" + ReadLine(in) + "]"
CloseFile in

DeleteFile source$
DeleteFile target$
```

This example has no Run button because it writes files.
